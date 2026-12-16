using MelonLoader;
using S1API.Items;
using S1API.Items.Buildable;
using UnityEngine;

namespace DrugsPlus.Content
{
    /// <summary>
    /// Phase 0 spike: a placeable workbench built from primitives through S1API's FurnitureCreator,
    /// to prove a custom model becomes a native buildable. Replaced by the real stations in Phase 3.
    /// </summary>
    internal static class TestBench
    {
        public static S1API.Items.Buildable.BuildableItemDefinition Definition { get; private set; }

        public static void Register()
        {
            if (Definition != null)
                return;

            Definition = FurnitureCreator.CreateBuilder()
                .WithBasicInfo(Ids.TestBench, "DrugsPlus Test Bench", "Phase 0 placement test for DrugsPlus stations.")
                .WithModel(BuildModel())
                .WithPlacement(FurniturePlacementMode.Grid)
                .WithFootprint(3, 2) // 1.5 m x 1.0 m in 0.5 m grid cells
                .WithBuildSound(S1API.Items.Buildable.BuildSoundType.Wood)
                .WithPricing(10f)
                .WithGeneratedIcon()
                .Build();

            MelonLogger.Msg($"Registered {Ids.TestBench}.");
        }

        /// <summary>A simple 1.4 x 0.8 x 0.9 m bench: top plus four legs, origin at the bottom centre.</summary>
        private static GameObject BuildModel()
        {
            var root = new GameObject("DP_TestBench_Source");
            Object.DontDestroyOnLoad(root);
            root.transform.position = new Vector3(0f, -1000f, 0f); // kept alive, out of the playable area

            var wood = MakeMaterial(new Color(0.45f, 0.3f, 0.16f));
            var metal = MakeMaterial(new Color(0.25f, 0.25f, 0.27f));

            AddBox(root.transform, "Top", new Vector3(0f, 0.87f, 0f), new Vector3(1.4f, 0.06f, 0.8f), wood);
            foreach (var (x, z) in new[] { (-0.62f, -0.32f), (0.62f, -0.32f), (-0.62f, 0.32f), (0.62f, 0.32f) })
                AddBox(root.transform, "Leg", new Vector3(x, 0.42f, z), new Vector3(0.06f, 0.84f, 0.06f), metal);

            return root;
        }

        private static void AddBox(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Primitives default to a built-in material that renders pink under URP; use the game's URP/Lit.</summary>
        internal static Material MakeMaterial(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            return material;
        }
    }
}
