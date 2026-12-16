using System;
using System.Linq;
using DrugsPlus.Content;
using Il2CppScheduleOne.Equipping;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.Storage;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrugsPlus.Growing
{
    /// <summary>
    /// The Poppy Seed's own seed vial, in the game's style. The coca seed's three vial prefabs (held, on shelves, and
    /// the one you pop open and pour into the pot) are copied and given a POPPY label and poppy-coloured seed, keeping
    /// the game's own components and planting interaction.
    ///
    /// The held vial must be a copy in any case: the game's held seed (Equippable_Seed) stores which seed it is, and
    /// the borrowed coca one made planting a Poppy Seed use up a coca seed instead (so nothing was consumed).
    /// </summary>
    internal static class PoppySeedVisuals
    {
        // Poppy seeds are tiny and slate blue-grey to black.
        private static readonly Color SeedColour = new(0.33f, 0.36f, 0.42f);
        private static readonly Color SeedInner = new(0.24f, 0.26f, 0.31f);

        private static GameObject _holder;
        private static Material _label, _seed, _seedInner;

        public static void Apply(SeedDefinition poppy, SeedDefinition coca)
        {
            _holder = new GameObject("DP_PoppySeedVials");
            _holder.SetActive(false);
            Object.DontDestroyOnLoad(_holder);

            try
            {
                if (coca.Equippable != null)
                {
                    var held = Copy(coca.Equippable.gameObject, "PoppySeed_Equippable");
                    var seedEquippable = held.GetComponent<Equippable_Seed>();
                    if (seedEquippable != null)
                        seedEquippable.Seed = poppy;
                    poppy.Equippable = held.GetComponent<Equippable>();
                }
                if (coca.StoredItem != null)
                    poppy.StoredItem = Copy(coca.StoredItem.gameObject, "PoppySeed_Stored").GetComponent<StoredItem>();
                if (coca.FunctionSeedPrefab != null)
                    poppy.FunctionSeedPrefab = Copy(coca.FunctionSeedPrefab.gameObject, "PoppySeed_Functional").GetComponent<FunctionalSeed>();
            }
            catch (Exception e)
            {
                MelonLogger.Warning($"Could not build the Poppy Seed vials: {e.Message}");
                return;
            }

            // Its inventory icon: the vial itself, like the game's seed icons (else ModVisuals uses the packet icon).
            try
            {
                if (poppy.StoredItem != null)
                {
                    var texture = RenderVialIcon(poppy.StoredItem.transform, IconYaw(poppy.StoredItem.transform), out _);
                    texture.name = "PoppySeed_Icon";
                    texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    // The whole square, margins included, like the game's seed icons: item slots stretch a sprite to
                    // fill them, so one cut to just the vial came out as a fat jar.
                    Icon = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    Icon.name = "PoppySeed_Icon";
                    Icon.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    poppy.Icon = Icon;
                }
            }
            catch (Exception e)
            {
                Icon = null;
                MelonLogger.Warning($"Could not render the Poppy Seed icon: {e.Message}");
            }
        }

        /// <summary>The rendered vial icon (null if rendering failed; then the bundle's packet icon is used).</summary>
        public static Sprite Icon { get; private set; }

        // Which way the vial's lettering faces, as a yaw around the vial (degrees from its forward). The label mesh is
        // the game's; the probe ("-Suite probe-seed") measures this. Used when the mesh can't be read at runtime.
        private const float LettersYaw = 350f;

        /// <summary>How much narrower than true proportions the game's seed icons draw their vial.</summary>
        internal const float IconWidthScale = 0.85f;

        /// <summary>Yaw that shows the lettering: measured from the label mesh's UVs if readable, else LettersYaw.</summary>
        internal static float IconYaw(Transform storedRoot) => LabelYawFromMesh(Visuals(storedRoot)) ?? LettersYaw;

        /// <summary>
        /// Renders a seed vial (a StoredItem prefab) upright, a little from above, with the label's lettering to the
        /// camera, onto a 256 px transparent square: the vial fills 88% of the height, like the game's seed icons.
        /// </summary>
        internal static Texture2D RenderVialIcon(Transform storedRoot, float yaw, out Rect visible, int renderSize = 768, float key = 0.9f, float fill = 0.3f, float ambient = 0.35f, float reflections = 0.25f)
        {
            const float fov = 14f;
            const float elevation = 10f;
            var copy = Object.Instantiate(Visuals(storedRoot).gameObject);
            copy.transform.SetPositionAndRotation(new Vector3(0f, -1000f, 0f), Quaternion.identity);
            copy.SetActive(true);
            var iconMaterials = new System.Collections.Generic.List<Material>();
            try
            {
                var renderers = copy.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray();
                if (renderers.Length == 0)
                    throw new InvalidOperationException("the vial has no visible renderers");

                // The game's seed icons show the glass darker and clearer than it draws in the world (measured on
                // the coca icon: alpha ~0.27, grey ~107): half the glass colour and opacity, on this copy only.
                foreach (var r in renderers)
                {
                    var materials = r.sharedMaterials;
                    var changed = false;
                    for (var i = 0; i < materials.Length; i++)
                    {
                        var m = materials[i];
                        if (m == null || !m.name.ToLowerInvariant().Contains("glass") || !m.HasProperty("_BaseColor"))
                            continue;
                        var dim = new Material(m);
                        var c = m.GetColor("_BaseColor");
                        dim.SetColor("_BaseColor", new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, c.a * 0.5f));
                        materials[i] = dim;
                        iconMaterials.Add(dim);
                        changed = true;
                    }
                    if (changed)
                        r.sharedMaterials = materials;
                }
                var bounds = renderers[0].bounds;
                foreach (var r in renderers)
                    bounds.Encapsulate(r.bounds);
                var direction = Quaternion.Euler(-elevation, yaw, 0f) * Vector3.forward;
                var distance = bounds.extents.magnitude / Mathf.Sin(fov * 0.5f * Mathf.Deg2Rad);
                var shot = IsolatedRender.Shot(new[] { copy.transform }, bounds.center + direction * distance, bounds.center, renderSize, fov, key, fill, ambient, reflections);
                // The game's seed icons draw the vial narrower than it really is (coca: glass 55 px wide at 225 px tall, a
                // true-proportion render gives 65): squeeze it the same.
                var icon = IsolatedRender.Fit(shot, 256, 0.88f, out visible, IconWidthScale);
                Object.Destroy(shot);
                return icon;
            }
            finally
            {
                copy.SetActive(false);
                Object.Destroy(copy);
                foreach (var m in iconMaterials)
                    Object.Destroy(m);
            }
        }

        /// <summary>The vial and seed under a seed prefab ("WeedSeed" in the game's prefabs), without the shelf parts.</summary>
        internal static Transform Visuals(Transform root)
        {
            for (var i = 0; i < root.childCount; i++)
            {
                if (root.GetChild(i).name == "WeedSeed")
                    return root.GetChild(i);
            }
            return root;
        }

        /// <summary>Where the label's lettering is (u 0.72-0.90 on the game's seed labels), as a yaw; null if the mesh can't be read.</summary>
        internal static float? LabelYawFromMesh(Transform visuals)
        {
            var label = visuals.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "Label");
            var mesh = label != null ? label.sharedMesh : null;
            if (mesh == null || !mesh.isReadable)
                return null;
            Vector2[] uv = mesh.uv;
            Vector3[] vertices = mesh.vertices;
            var sum = Vector3.zero;
            var n = 0;
            for (var i = 0; i < uv.Length && i < vertices.Length; i++)
            {
                if (uv[i].x > 0.72f && uv[i].x < 0.9f)
                {
                    sum += vertices[i];
                    n++;
                }
            }
            if (n == 0)
                return null;
            var world = label.transform.TransformDirection(sum / n - mesh.bounds.center);
            var local = visuals.InverseTransformDirection(world);
            return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        }

        private static GameObject Copy(GameObject source, string name)
        {
            var copy = Object.Instantiate(source, _holder.transform);
            copy.name = name;
            Restyle(copy.transform);
            return copy;
        }

        /// <summary>Swaps the label for the POPPY label and tints the seed (by material: "label"/"seed" in its name).</summary>
        private static void Restyle(Transform root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    if (m == null)
                        continue;
                    var name = m.name.ToLowerInvariant();
                    var texture = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap")?.name.ToLowerInvariant() ?? "" : "";
                    if (name.Contains("label") || texture.Contains("label"))
                    {
                        var label = LabelMaterial(m);
                        if (label != null)
                        {
                            materials[i] = label;
                            changed = true;
                        }
                    }
                    else if (name.Contains("seed") && !name.Contains("vial") && !name.Contains("glass"))
                    {
                        materials[i] = SeedMaterial(m);
                        changed = true;
                    }
                }
                if (changed)
                    renderer.sharedMaterials = materials;
            }
        }

        private static Material SeedMaterial(Material template)
        {
            // The coca seed has an outer and a darker inner material; poppy seed gets slate blue-grey for both.
            var inner = template.name.ToLowerInvariant().Contains("inner");
            if (inner && _seedInner != null) return _seedInner;
            if (!inner && _seed != null) return _seed;
            var m = new Material(template) { name = inner ? "poppy seed inner mat" : "poppy seed mat" };
            m.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            if (m.HasProperty("_BaseMap"))
                m.SetTexture("_BaseMap", null);
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", inner ? SeedInner : SeedColour);
            if (m.HasProperty("_Smoothness"))
                m.SetFloat("_Smoothness", 0.3f);
            return inner ? _seedInner = m : _seed = m;
        }

        /// <summary>The POPPY label: the coca label's material with a label built from the coca label (PoppySeedLabel).</summary>
        private static Material LabelMaterial(Material template)
        {
            if (_label != null)
                return _label;
            var coca = template.HasProperty("_BaseMap") ? template.GetTexture("_BaseMap") : null;
            if (coca == null)
                return null;
            var texture = PoppySeedLabel.Build(coca, ModAssets.Texture("DP_PoppySeedLabelOverlay"));
            _label = new Material(template) { name = "poppy seed label mat" };
            _label.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            _label.SetTexture("_BaseMap", texture);
            return _label;
        }

        /// <summary>Self-tests: the label in use (null until a vial was built).</summary>
        internal static Texture LabelTexture => _label != null ? _label.GetTexture("_BaseMap") : null;
    }
}