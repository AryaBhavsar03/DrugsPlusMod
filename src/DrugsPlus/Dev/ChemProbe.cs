using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using DrugsPlus.Content;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.StationFramework;
using Schedule1Mods.Shared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrugsPlus.Dev
{
    /// <summary>
    /// "-Suite probe-chem": how the chemistry station's heat step works (its Bunsen burner dial, the boiling flask's
    /// temperature and its canvas), measured live on copies; and "-Suite probe-plantmodel": the coca and weed plants'
    /// growth stages (parts, materials, renders), to build the poppy from.
    /// </summary>
    internal static class ChemProbe
    {
        public static IEnumerator Chem(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"UseChemistryStationTask: TEMPERATURE_TIME {Il2CppScheduleOne.PlayerTasks.UseChemistryStationTask.TEMPERATURE_TIME}, STIR_TIME {Il2CppScheduleOne.PlayerTasks.UseChemistryStationTask.STIR_TIME}");
            sb.AppendLine($"BoilingFlask: TEMPERATURE_MAX {BoilingFlask.TEMPERATURE_MAX}, OVERHEAT_TIME {BoilingFlask.OVERHEAT_TIME}");
            foreach (var recipe in Resources.FindObjectsOfTypeAll<StationRecipe>())
                sb.AppendLine($"recipe {recipe.RecipeTitle}: temp {recipe.CookTemperature} ± {recipe.CookTemperatureTolerance} [{recipe.CookTemperatureLowerBound}-{recipe.CookTemperatureUpperBound}], {recipe.CookTime_Mins} min");

            var station = Registry.GetItem("chemistrystation")?.TryCast<BuildableItemDefinition>()?.BuiltItem;
            sb.AppendLine($"station prefab: {station?.name}");
            var burner = station != null ? station.GetComponentInChildren<BunsenBurner>(true) : null;
            var flask = station != null ? station.GetComponentInChildren<BoilingFlask>(true) : null;
            if (burner != null)
            {
                sb.AppendLine($"burner '{burner.name}' path {Path(burner.transform, station.transform)}: rotation speed {burner.HandleRotationSpeed}, lock {burner.LockDial}");
                sb.AppendLine($"  handle {burner.Handle?.name} rot {burner.Handle?.localEulerAngles}, min {burner.Handle_Min?.localEulerAngles}, max {burner.Handle_Max?.localEulerAngles}");
                sb.AppendLine($"  flame colour 0/0.5/1: {burner.FlameColor?.Evaluate(0f)} {burner.FlameColor?.Evaluate(0.5f)} {burner.FlameColor?.Evaluate(1f)}");
                sb.AppendLine($"  light curve: {Curve(burner.LightIntensity)}; pitch curve: {Curve(burner.FlamePitch)}; light {burner.Light?.intensity} range {burner.Light?.range}");
                sb.AppendLine($"  flame particles {burner.Flame?.name}, sound {burner.FlameSound?.name}");
                Dump(sb, burner.transform, 1);
            }
            if (flask != null)
            {
                sb.AppendLine($"flask '{flask.name}' path {Path(flask.transform, station.transform)}: max velocity {flask.TEMPERATURE_MAX_VELOCITY}, acceleration {flask.TEMPERATURE_ACCELERATION}, jitter {flask.LabelJitterScale}");
                sb.AppendLine($"  slider {flask.TemperatureSlider?.minValue}-{flask.TemperatureSlider?.maxValue}; boil pitch {Curve(flask.BoilSoundPitchCurve)}");
                if (flask.TemperatureCanvas != null)
                    DumpUi(sb, flask.TemperatureCanvas.transform, 1);
            }

            // Live: copies of the burner and the flask in front of the camera, the dial held then let go.
            var main = Camera.main;
            if (burner != null && flask != null && main != null)
            {
                var common = CommonParent(burner.transform, flask.transform);
                var copy = Object.Instantiate(common.gameObject);
                copy.transform.position = main.transform.position + main.transform.forward * 0.9f - Vector3.up * 0.45f;
                copy.transform.rotation = Quaternion.LookRotation(-Vector3.ProjectOnPlane(main.transform.forward, Vector3.up), Vector3.up);
                foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true))
                    rb.isKinematic = true;
                var b = copy.GetComponentInChildren<BunsenBurner>(true);
                var f = copy.GetComponentInChildren<BoilingFlask>(true);
                var recipe = Resources.FindObjectsOfTypeAll<StationRecipe>().FirstOrDefault();
                try
                {
                    b.SetInteractable(true);
                    if (recipe != null)
                        f.SetRecipe(recipe);
                    f.SetCanvasVisible(true);
                }
                catch (Exception e)
                {
                    sb.AppendLine("live setup: " + e.Message);
                }
                yield return new WaitForSeconds(0.5f);
                for (var t = 0f; t < 10f; t += 0.25f)
                {
                    var hold = t < 3.5f || (t >= 6f && t < 7f);
                    try
                    {
                        b.IsDialHeld = hold;
                    }
                    catch (Exception e)
                    {
                        sb.AppendLine("hold: " + e.Message);
                    }
                    sb.AppendLine($"  t {t:0.00} held {hold}: dial {b.CurrentDialValue:0.000} heat {b.CurrentHeat:0.000} temp {f.CurrentTemperature:0.0} vel {f.CurrentTemperatureVelocity:0.00} inRange {f.IsTemperatureInRange} overheat {f.OverheatScale:0.00} handle {b.Handle?.localEulerAngles}");
                    if (Math.Abs(t - 3f) < 0.01f)
                        yield return ctx.Screenshot("60_chem_burner_hot");
                    yield return new WaitForSeconds(0.25f);
                }
                Object.Destroy(copy);
            }
            ctx.WriteFile("probe_chem.txt", sb.ToString());
        }

        public static IEnumerator Plants(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            foreach (var id in new[] { "cocaseed", "ogkushseed", Ids.PoppySeed })
            {
                var plant = Registry.GetItem(id)?.TryCast<SeedDefinition>()?.PlantPrefab;
                if (plant == null)
                    continue;
                var name = id.Replace("seed", "");
                sb.AppendLine($"===== {name}: {plant.name}, {plant.GrowthStages.Length} stages, yield {plant.BaseYieldQuantity}");
                for (var i = 0; i < plant.GrowthStages.Length; i++)
                {
                    var stage = plant.GrowthStages[i];
                    sb.AppendLine($"  stage {i} '{stage.name}' sites {stage.GrowthSites?.Length} scale {stage.transform.localScale}");
                    foreach (var r in stage.GetComponentsInChildren<Renderer>(true))
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        sb.AppendLine($"    {r.name} ({r.GetIl2CppType().Name}) mesh '{mf?.sharedMesh?.name}' {mf?.sharedMesh?.vertexCount}v pos {stage.transform.InverseTransformPoint(r.transform.position)} " +
                                      $"bounds {r.bounds.size} mats [{string.Join(", ", r.sharedMaterials.Select(m => m == null ? "null" : $"{m.name} ({m.shader?.name}, #{ColorUtility.ToHtmlStringRGB(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white)}, tex {(m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap")?.name : "-")})"))}]");
                    }
                    if (i == plant.GrowthStages.Length - 1 || i % 3 == 0 || (id == Ids.PoppySeed && i >= 3))
                        Render(ctx, stage.gameObject, $"70_{name}_stage{i:00}");
                    yield return null;
                }
                var harvestable = plant.TryCast<CocaPlant>()?.Harvestable ?? plant.TryCast<WeedPlant>()?.BranchPrefab;
                if (harvestable != null)
                {
                    sb.AppendLine($"  harvestable {harvestable.name}");
                    foreach (var r in harvestable.GetComponentsInChildren<Renderer>(true))
                        sb.AppendLine($"    {r.name} mesh '{r.GetComponent<MeshFilter>()?.sharedMesh?.name}' bounds {r.bounds.size} mats [{string.Join(", ", r.sharedMaterials.Select(m => m?.name))}]");
                    Render(ctx, harvestable.gameObject, $"71_{name}_harvestable");
                }
                // The textures of its leaves, for repainting.
                foreach (var m in plant.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).GroupBy(m => m.name).Select(g => g.First()))
                {
                    var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    if (tex != null)
                        SaveTexture(ctx, tex, $"72_{name}_tex_{tex.name}");
                }
            }
            ctx.WriteFile("probe_plantmodel.txt", sb.ToString());
        }

        private static void Render(HarnessContext ctx, GameObject source, string file)
        {
            var copy = Object.Instantiate(source);
            copy.transform.SetPositionAndRotation(new Vector3(0f, -1000f, 0f), Quaternion.identity);
            copy.SetActive(true);
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
                r.enabled = true;
            var renderers = copy.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray();
            if (renderers.Length == 0)
            {
                Object.Destroy(copy);
                return;
            }
            var bounds = renderers[0].bounds;
            foreach (var r in renderers)
                bounds.Encapsulate(r.bounds);
            const float fov = 20f;
            var direction = Quaternion.Euler(-20f, 30f, 0f) * Vector3.forward;
            var distance = bounds.extents.magnitude / Mathf.Sin(fov * 0.5f * Mathf.Deg2Rad);
            var shot = IsolatedRender.Shot(new[] { copy.transform }, bounds.center + direction * distance, bounds.center, 768, fov, 1.1f, 0.45f, 0.55f);
            var icon = IsolatedRender.Fit(shot, 384, 0.9f, out _);
            File.WriteAllBytes(System.IO.Path.Combine(ctx.OutDir, file + ".png"), Il2CppImageConversionManager.EncodeToPNG(icon));
            Object.Destroy(shot);
            copy.SetActive(false);
            Object.Destroy(copy);
        }

        private static void SaveTexture(HarnessContext ctx, Texture texture, string name)
        {
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(texture, rt);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(System.IO.Path.Combine(ctx.OutDir, name + ".png"), Il2CppImageConversionManager.EncodeToPNG(copy));
        }

        private static string Curve(AnimationCurve c)
        {
            if (c == null)
                return "-";
            return string.Join(" ", Enumerable.Range(0, 5).Select(i => $"{i / 4f:0.00}:{c.Evaluate(i / 4f):0.00}"));
        }

        private static Transform CommonParent(Transform a, Transform b)
        {
            for (var p = a; p != null; p = p.parent)
            {
                if (b.IsChildOf(p))
                    return p;
            }
            return a.root;
        }

        private static string Path(Transform t, Transform root)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (var p = t; p != null && p != root; p = p.parent)
                parts.Insert(0, p.name);
            return string.Join("/", parts);
        }

        private static void Dump(StringBuilder sb, Transform t, int level)
        {
            if (level > 6)
                return;
            var comps = t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetIl2CppType().Name).Where(n => n != "Transform");
            sb.AppendLine($"  {new string(' ', level * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} [{string.Join(",", comps)}] pos {t.localPosition} rot {t.localEulerAngles} scale {t.localScale}");
            for (var i = 0; i < t.childCount; i++)
                Dump(sb, t.GetChild(i), level + 1);
        }

        private static void DumpUi(StringBuilder sb, Transform t, int level)
        {
            if (level > 6)
                return;
            var rt = t.TryCast<RectTransform>();
            var comps = t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetIl2CppType().Name).Where(n => n != "RectTransform" && n != "Transform");
            var text = t.GetComponent<Il2CppTMPro.TextMeshProUGUI>();
            var image = t.GetComponent<UnityEngine.UI.Image>();
            sb.AppendLine($"  {new string(' ', level * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} [{string.Join(",", comps)}] " +
                          (rt != null ? $"anchor {rt.anchorMin}-{rt.anchorMax} pos {rt.anchoredPosition} size {rt.sizeDelta} scale {rt.localScale} " : $"pos {t.localPosition} ") +
                          (text != null ? $"text '{text.text}' size {text.fontSize} colour {text.color} " : "") +
                          (image != null ? $"image {image.sprite?.name} colour {image.color} " : ""));
            for (var i = 0; i < t.childCount; i++)
                DumpUi(sb, t.GetChild(i), level + 1);
        }
    }
}
