using DrugsPlus.Content;
using UnityEngine;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// Station models. Uses DP_CuringTable / DP_Refinery / DP_PillPress from drugsplus.bundle when present,
    /// otherwise builds a primitive placeholder. Both carry the same Anchor_* children (see docs/DrugsPlus-models.md),
    /// which the station code uses for camera framing and props. Origin = bottom centre, front faces -Z.
    /// </summary>
    internal static class StationModels
    {
        private static readonly Color Wood = new(0.46f, 0.31f, 0.17f);
        private static readonly Color Steel = new(0.62f, 0.64f, 0.66f);
        private static readonly Color DarkSteel = new(0.22f, 0.23f, 0.25f);
        private static readonly Color Burner = new(0.12f, 0.12f, 0.13f);
        private static readonly Color Accent = new(0.75f, 0.2f, 0.15f);

        public static GameObject Build(StationKind kind)
        {
            var modelName = kind switch
            {
                StationKind.CuringTable => "DP_CuringTable",
                StationKind.Refinery => "DP_Refinery",
                _ => "DP_PillPress",
            };

            var root = Persistent(modelName + "_Source");
            var custom = ModAssets.Prefab(modelName);
            if (custom != null)
            {
                var model = Object.Instantiate(custom, root.transform, false);
                Schedule1Mods.Shared.AssetBundleLoader.FixShaders(model);
                return root;
            }

            switch (kind)
            {
                case StationKind.CuringTable: CuringTable(root.transform); break;
                case StationKind.Refinery: Refinery(root.transform); break;
                default: PillPress(root.transform); break;
            }
            return root;
        }

        /// <summary>Finds a descendant by name (anchors can sit anywhere in the hierarchy).</summary>
        public static Transform Find(Transform root, string name)
        {
            if (root == null)
                return null;
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null)
                    return found;
            }
            return null;
        }

        private static void CuringTable(Transform t)
        {
            Box(t, "Top", new Vector3(0f, 0.87f, 0f), new Vector3(1.6f, 0.06f, 0.8f), Wood);
            foreach (var (x, z) in new[] { (-0.74f, -0.34f), (0.74f, -0.34f), (-0.74f, 0.34f), (0.74f, 0.34f) })
                Box(t, "Leg", new Vector3(x, 0.42f, z), new Vector3(0.06f, 0.84f, 0.06f), DarkSteel);
            Box(t, "Shelf", new Vector3(0f, 0.25f, 0f), new Vector3(1.5f, 0.03f, 0.7f), Wood);

            // Slatted curing tray with 10 pod positions
            Box(t, "TrayFrame", new Vector3(0.1f, 0.915f, 0f), new Vector3(1.15f, 0.03f, 0.62f), DarkSteel);
            for (var i = 0; i < 7; i++)
                Box(t, "Slat", new Vector3(-0.42f + i * 0.17f, 0.935f, 0f), new Vector3(0.05f, 0.012f, 0.58f), Wood);
            for (var row = 0; row < 2; row++)
                for (var col = 0; col < 5; col++)
                    Anchor(t, $"Anchor_PodSlot_{row * 5 + col + 1:00}", new Vector3(-0.35f + col * 0.22f, 0.96f, -0.13f + row * 0.26f));

            // Built-in tools
            var lancer = Anchor(t, "Anchor_LancingTool", new Vector3(-0.68f, 0.91f, -0.22f));
            Box(lancer, "LancingHandle", new Vector3(0f, 0f, 0f), new Vector3(0.12f, 0.025f, 0.03f), Wood);
            Box(lancer, "LancingBlades", new Vector3(0.08f, 0f, 0f), new Vector3(0.04f, 0.012f, 0.03f), Steel);
            var scraper = Anchor(t, "Anchor_Scraper", new Vector3(-0.68f, 0.905f, 0.12f));
            Box(scraper, "ScraperHandle", new Vector3(0f, 0f, 0f), new Vector3(0.1f, 0.025f, 0.03f), Wood);
            Box(scraper, "ScraperBlade", new Vector3(0.07f, -0.005f, 0f), new Vector3(0.05f, 0.006f, 0.07f), Steel);

            Anchor(t, "Anchor_Input", new Vector3(-0.55f, 0.95f, 0f));
            Anchor(t, "Anchor_Output", new Vector3(0.7f, 0.95f, 0f));
            Anchor(t, "Anchor_UI", new Vector3(0f, 1.3f, 0f));
            Camera(t, new Vector3(0f, 1.72f, -0.95f), new Vector3(0.05f, 0.92f, 0.02f));
        }

        private static void Refinery(Transform t)
        {
            Box(t, "Base", new Vector3(0f, 0.05f, 0f), new Vector3(1.1f, 0.1f, 0.9f), DarkSteel);
            foreach (var (x, z) in new[] { (-0.45f, -0.35f), (0.45f, -0.35f), (-0.45f, 0.35f), (0.45f, 0.35f) })
                Box(t, "Post", new Vector3(x, 0.55f, z), new Vector3(0.06f, 0.9f, 0.06f), DarkSteel);
            var burner = Anchor(t, "Anchor_Burner", new Vector3(0f, 0.25f, 0f));
            Box(burner, "BurnerBox", Vector3.zero, new Vector3(0.5f, 0.25f, 0.5f), Burner);
            Box(burner, "Flame", new Vector3(0f, 0.15f, 0f), new Vector3(0.3f, 0.04f, 0.3f), Accent);
            Cylinder(t, "Vat", new Vector3(0f, 0.8f, 0f), new Vector3(0.72f, 0.38f, 0.72f), Steel);
            Cylinder(t, "Lid", new Vector3(0f, 1.2f, 0f), new Vector3(0.6f, 0.03f, 0.6f), DarkSteel);
            Cylinder(t, "Chimney", new Vector3(0.18f, 1.32f, 0.12f), new Vector3(0.08f, 0.12f, 0.08f), DarkSteel);
            var inlet = Anchor(t, "Anchor_FuelInlet", new Vector3(0.5f, 0.35f, -0.1f));
            Cylinder(inlet, "Inlet", Vector3.zero, new Vector3(0.1f, 0.08f, 0.1f), Accent);
            var gauge = Anchor(t, "Anchor_Gauge", new Vector3(0f, 0.85f, -0.4f));
            Box(gauge, "GaugeFace", Vector3.zero, new Vector3(0.18f, 0.18f, 0.03f), Color.white);
            Box(t, "OutputTray", new Vector3(-0.35f, 0.5f, -0.48f), new Vector3(0.3f, 0.04f, 0.22f), Steel);

            Anchor(t, "Anchor_Input", new Vector3(0f, 1.25f, 0f));
            Anchor(t, "Anchor_Output", new Vector3(-0.35f, 0.53f, -0.48f));
            Anchor(t, "Anchor_UI", new Vector3(0f, 1.5f, 0f));
            Camera(t, new Vector3(0f, 1.55f, -1.25f), new Vector3(0f, 0.8f, 0f));
        }

        private static void PillPress(Transform t)
        {
            Box(t, "Stand", new Vector3(0f, 0.375f, 0f), new Vector3(0.9f, 0.75f, 0.7f), DarkSteel);
            Box(t, "Benchtop", new Vector3(0f, 0.765f, 0f), new Vector3(0.95f, 0.03f, 0.75f), Wood);
            Box(t, "Column", new Vector3(0f, 1.12f, 0.18f), new Vector3(0.22f, 0.68f, 0.22f), Steel);
            Box(t, "Head", new Vector3(0f, 1.38f, 0.08f), new Vector3(0.38f, 0.24f, 0.36f), Steel);
            var hopper = Anchor(t, "Anchor_Hopper", new Vector3(0f, 1.6f, 0.1f));
            Cylinder(hopper, "HopperCone", Vector3.zero, new Vector3(0.22f, 0.1f, 0.22f), DarkSteel);
            var die = Anchor(t, "Anchor_DiePlate", new Vector3(0f, 0.8f, 0f));
            Box(die, "DiePlate", Vector3.zero, new Vector3(0.3f, 0.03f, 0.3f), DarkSteel);

            // Lever: pivot at the hinge so code can rotate it
            var lever = Anchor(t, "Anchor_Lever", new Vector3(0.2f, 1.38f, 0.08f));
            Box(lever, "LeverArm", new Vector3(0.26f, 0f, 0f), new Vector3(0.52f, 0.05f, 0.05f), Steel);
            Box(lever, "LeverGrip", new Vector3(0.54f, 0f, 0f), new Vector3(0.1f, 0.07f, 0.07f), Accent);

            Box(t, "OutputTray", new Vector3(-0.28f, 0.8f, -0.18f), new Vector3(0.28f, 0.04f, 0.22f), Steel);
            Anchor(t, "Anchor_Input", new Vector3(0f, 1.65f, 0.1f));
            Anchor(t, "Anchor_Output", new Vector3(-0.28f, 0.83f, -0.18f));
            Anchor(t, "Anchor_UI", new Vector3(0f, 1.8f, 0f));
            Camera(t, new Vector3(0.05f, 1.55f, -1.05f), new Vector3(0.05f, 1.05f, 0.05f));
        }

        private static GameObject Persistent(string name)
        {
            var root = new GameObject(name);
            Object.DontDestroyOnLoad(root);
            root.transform.position = new Vector3(0f, -1000f, 0f); // kept alive, out of the playable area
            return root;
        }

        private static Transform Anchor(Transform parent, string name, Vector3 localPosition)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(parent, false);
            anchor.localPosition = localPosition;
            return anchor;
        }

        private static void Camera(Transform parent, Vector3 position, Vector3 lookAt)
        {
            var anchor = Anchor(parent, "Anchor_Camera", position);
            anchor.localRotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
        }

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Color color) =>
            Primitive(PrimitiveType.Cube, parent, name, position, size, color);

        private static void Cylinder(Transform parent, string name, Vector3 position, Vector3 scale, Color color) =>
            Primitive(PrimitiveType.Cylinder, parent, name, position, scale, color);

        private static void Primitive(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
