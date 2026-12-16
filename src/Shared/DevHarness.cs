using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using HarmonyLib;
using Il2CppScheduleOne.Persistence;
using MelonLoader;
using UnityEngine;

namespace Schedule1Mods.Shared
{
    /// <summary>
    /// Automated in-game test runs. tools/Run-SelfTest.ps1 writes &lt;game&gt;\UserData\S1SelfTest.json naming a
    /// mod and a save slot, then starts the game. The named mod loads that slot from the main menu, runs its
    /// tests, writes result.json (plus screenshots and dumps) to the requested folder and quits.
    /// While a run is active every game save is blocked, so the save slot is never written.
    /// </summary>
    /// <remarks>Compiled into every mod; only the mod named in the trigger file reacts to it.</remarks>
    internal static class DevHarness
    {
        public const string TriggerFileName = "S1SelfTest.json";

        private static string _modName;
        private static MelonLogger.Instance _log;
        private static Func<HarnessContext, IEnumerator> _tests;
        private static HarnessSettings _settings;
        private static bool _loadRequested;
        private static bool _testsStarted;

        /// <summary>True while this mod is running a self-test. Game saves are blocked.</summary>
        public static bool Active { get; private set; }

        /// <summary>Call from OnInitializeMelon. Does nothing unless the trigger file names this mod.</summary>
        public static void Initialize(string modName, MelonLogger.Instance log, Func<HarnessContext, IEnumerator> tests)
        {
            _modName = modName;
            _log = log;
            _tests = tests;

            var trigger = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, TriggerFileName);
            if (!File.Exists(trigger))
                return;

            try
            {
                _settings = JsonSerializer.Deserialize<HarnessSettings>(File.ReadAllText(trigger),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (Exception e)
            {
                log.Error($"[SelfTest] Could not read {trigger}: {e.Message}");
                return;
            }

            if (_settings == null || !string.Equals(_settings.Mod, modName, StringComparison.OrdinalIgnoreCase))
                return;

            Directory.CreateDirectory(_settings.OutDir);
            Active = true;
            log.Warning($"[SelfTest] Active: will load {(string.IsNullOrEmpty(_settings.SavePath) ? "slot " + _settings.Slot : _settings.SavePath)}, saving is disabled. Output: {_settings.OutDir}");
            MelonCoroutines.Start(Watchdog());
        }

        /// <summary>Call from OnSceneWasInitialized.</summary>
        public static void OnSceneInitialized(string sceneName)
        {
            if (!Active)
                return;

            if (sceneName == "Menu" && !_loadRequested)
            {
                _loadRequested = true;
                MelonCoroutines.Start(LoadSlot());
            }
            else if (sceneName == "Main" && !_testsStarted)
            {
                _testsStarted = true;
                MelonCoroutines.Start(RunTests());
            }
        }

        private static IEnumerator LoadSlot()
        {
            yield return new WaitForSeconds(4f);

            SaveInfo target = null;
            if (!string.IsNullOrEmpty(_settings.SavePath))
            {
                // A save folder outside the game's five slots (e.g. a test copy); load it by path.
                if (!LoadManager.TryLoadSaveInfo(_settings.SavePath, _settings.Slot, out target, true))
                    target = null;
            }
            else
            {
                foreach (var save in LoadManager.SaveGames)
                {
                    if (save != null && save.SaveSlotNumber == _settings.Slot)
                        target = save;
                }
            }

            if (target == null)
            {
                Finish(new HarnessContext(_settings.OutDir, _log, _settings.Stage, false, _settings.Suite),
                    $"Save not found (slot {_settings.Slot}, path '{_settings.SavePath}').");
                yield break;
            }

            _log.Msg($"[SelfTest] Loading slot {target.SaveSlotNumber} ('{target.OrganisationName}').");
            LoadManager.Instance.StartGame(target, false, false);
        }

        private static IEnumerator RunTests()
        {
            while (LoadManager.Instance == null || !LoadManager.Instance.IsGameLoaded)
                yield return new WaitForSeconds(0.5f);
            yield return new WaitForSeconds(_settings.SettleSeconds);

            var context = new HarnessContext(_settings.OutDir, _log, _settings.Stage, _settings.AllowSave, _settings.Suite);
            _log.Msg($"[SelfTest] Game loaded; running tests (stage {_settings.Stage}).");

            // Run nested test steps (yield return SomeStep()) inline, so an exception anywhere is recorded as a FAIL
            // instead of silently ending a separate coroutine.
            var stack = new Stack<IEnumerator>();
            stack.Push(_tests(context));
            string failure = null;
            while (stack.Count > 0)
            {
                object current;
                try
                {
                    if (!stack.Peek().MoveNext())
                    {
                        stack.Pop();
                        continue;
                    }
                    current = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    failure = $"Test threw: {e.GetType().Name}: {e.Message}";
                    _log.Error($"[SelfTest] {e}");
                    break;
                }

                if (current is IEnumerator nested)
                {
                    stack.Push(nested);
                    continue;
                }

                yield return current;
            }

            Finish(context, failure);
        }

        private static IEnumerator Watchdog()
        {
            yield return new WaitForSeconds(_settings.MaxSeconds);
            if (Active)
                Finish(new HarnessContext(_settings.OutDir, _log, _settings.Stage, false, _settings.Suite), $"Timed out after {_settings.MaxSeconds}s.");
        }

        private static void Finish(HarnessContext context, string failure)
        {
            if (!Active)
                return;

            if (failure != null)
                context.Check("harness", false, failure);

            var result = new
            {
                mod = _modName,
                slot = _settings.Slot,
                stage = _settings.Stage,
                finishedUtc = DateTime.UtcNow,
                passed = context.Results.All(r => r.Passed),
                results = context.Results
            };
            File.WriteAllText(Path.Combine(_settings.OutDir, "result.json"),
                JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
            _log.Msg($"[SelfTest] Done: {context.Results.Count(r => r.Passed)}/{context.Results.Count} checks passed.");

            // Saving stays blocked (Active stays true) so a save-on-quit can't touch the slot either.
            if (_settings.ExitToMenuFirst)
                MelonCoroutines.Start(ExitToMenuThenQuit());
            else if (_settings.QuitWhenDone)
                Application.Quit();
        }

        /// <summary>Leave the save through the main menu (as players do) before quitting, to catch teardown errors.</summary>
        private static IEnumerator ExitToMenuThenQuit()
        {
            _log.Msg("[SelfTest] Exiting to the main menu.");
            LoadManager.Instance.ExitToMenu(null, null, false);
            var waited = 0f;
            while (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Menu" && waited < 60f)
            {
                yield return new WaitForSeconds(0.5f);
                waited += 0.5f;
            }
            yield return new WaitForSeconds(3f);
            _log.Msg($"[SelfTest] Reached the main menu ({waited:0}s); quitting.");
            if (_settings.QuitWhenDone)
                Application.Quit();
        }

        private sealed class HarnessSettings
        {
            public string Mod { get; set; }
            public int Slot { get; set; }
            public string SavePath { get; set; }
            public string OutDir { get; set; }
            public int Stage { get; set; } = 1;
            /// <summary>Which tests to run: "full" (default) or a mod-defined suite such as "probe".</summary>
            public string Suite { get; set; } = "full";
            /// <summary>Only ever set by the runner for disposable test copies (multi-stage save/load tests).</summary>
            public bool AllowSave { get; set; }
            public bool QuitWhenDone { get; set; } = true;
            public bool ExitToMenuFirst { get; set; }
            public float SettleSeconds { get; set; } = 8f;
            public float MaxSeconds { get; set; } = 300f;
        }

        // Block every save while a self-test runs, so the test never writes to the player's save slot.
        [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.Save), new Type[0])]
        private static class BlockSave
        {
            private static bool Prefix() => AllowSaveNow();
        }

        [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.Save), typeof(string))]
        private static class BlockSaveToFolder
        {
            private static bool Prefix() => AllowSaveNow();
        }

        // Saving an older-version save makes the game zip a backup into the player's real Saves\<id>\Backups
        // folder. Test copies are restored by the runner anyway, so never let a test run create one.
        [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.CreateSaveBackup))]
        private static class SkipSaveBackup
        {
            private static bool Prefix()
            {
                if (!Active)
                    return true;
                _log?.Msg("[SelfTest] Skipped the game's save backup (test run).");
                return false;
            }
        }

        private static bool AllowSaveNow()
        {
            if (!Active || _settings.AllowSave)
                return true;
            _log?.Warning("[SelfTest] Blocked a game save.");
            return false;
        }
    }

    /// <summary>What a self-test can do: record checks, write files and take screenshots.</summary>
    internal sealed class HarnessContext
    {
        private readonly MelonLogger.Instance _log;

        public HarnessContext(string outDir, MelonLogger.Instance log, int stage, bool allowSave, string suite = "full")
        {
            Suite = string.IsNullOrEmpty(suite) ? "full" : suite;
            OutDir = outDir;
            _log = log;
            Stage = stage;
            AllowSave = allowSave;
        }

        public string OutDir { get; }

        /// <summary>1 for the first launch; multi-stage runs (save in stage 1, verify in stage 2) count up.</summary>
        public int Stage { get; }

        /// <summary>The suite the runner asked for (Run-SelfTest.ps1 -Suite): "full" unless the mod defines others.</summary>
        public string Suite { get; }

        /// <summary>True only in multi-stage runs on a disposable test copy.</summary>
        public bool AllowSave { get; }
        public List<HarnessResult> Results { get; } = new();

        public bool Check(string name, bool passed, string detail = "")
        {
            Results.Add(new HarnessResult { Name = name, Passed = passed, Detail = detail ?? "" });
            if (passed)
                _log.Msg($"[SelfTest] PASS {name} {detail}");
            else
                _log.Error($"[SelfTest] FAIL {name} {detail}");
            return passed;
        }

        /// <summary>Records an informational line (always counts as passed).</summary>
        public void Info(string name, string detail)
        {
            Results.Add(new HarnessResult { Name = name, Passed = true, Detail = "INFO " + detail });
            _log.Msg($"[SelfTest] INFO {name} {detail}");
        }

        public void WriteFile(string fileName, string contents) => File.WriteAllText(Path.Combine(OutDir, fileName), contents);

        /// <summary>Saves the game (only allowed in multi-stage runs on a test copy). Yield it from the test.</summary>
        public IEnumerator SaveGame()
        {
            if (!AllowSave)
            {
                Check("harness.save", false, "Saving is not allowed in this run.");
                yield break;
            }

            SaveManager.Instance.Save();
            yield return new WaitForSeconds(0.5f);
            while (SaveManager.Instance.IsSaving)
                yield return new WaitForSeconds(0.25f);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Screenshot from a temporary camera placed at <paramref name="position"/> looking at <paramref name="target"/>,
        /// drawn over the player's view. The player and their camera are not moved. Yield it from the test.
        /// </summary>
        public IEnumerator ScreenshotFrom(Vector3 position, Vector3 target, string name)
        {
            var cameraObject = new GameObject("SelfTest_Camera");
            var camera = cameraObject.AddComponent<Camera>();
            var main = Camera.main;
            camera.depth = (main != null ? main.depth : 0f) + 50f;
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.05f;
            cameraObject.transform.position = position;
            cameraObject.transform.LookAt(target);
            yield return Screenshot(name);
            UnityEngine.Object.Destroy(cameraObject);
        }

        /// <summary>Saves a sprite (e.g. an NPC mugshot or item icon) to &lt;OutDir&gt;/&lt;name&gt;.png. Returns false if it can't.</summary>
        public bool SaveSprite(Sprite sprite, string name)
        {
            if (sprite == null || sprite.texture == null)
                return false;

            var rect = sprite.textureRect;
            var source = sprite.texture;
            var renderTexture = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, renderTexture);
                RenderTexture.active = renderTexture;
                var copy = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.ARGB32, false);
                copy.ReadPixels(new Rect(rect.x, rect.y, rect.width, rect.height), 0, 0);
                copy.Apply();
                byte[] png = UnityEngine.Il2CppImageConversionManager.EncodeToPNG(copy);
                File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), png);
                UnityEngine.Object.Destroy(copy);
                return png.Length > 0;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(renderTexture);
            }
        }

        /// <summary>Captures the screen to &lt;OutDir&gt;/&lt;name&gt;.png. Yield it from the test.</summary>
        public IEnumerator Screenshot(string name)
        {
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, name + ".png"));
            yield return new WaitForSeconds(1f);
        }
    }

    internal sealed class HarnessResult
    {
        public string Name { get; set; }
        public bool Passed { get; set; }
        public string Detail { get; set; }
    }
}
