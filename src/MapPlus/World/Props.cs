using MapPlus.Region;
using UnityEngine;

namespace MapPlus.World
{
    /// <summary>Beach and street furniture built from the game's materials: the lifeguard tower and the beach steps.</summary>
    internal static class Props
    {
        public static void Build(Transform parent)
        {
            var root = new GameObject("Props").transform;
            root.SetParent(parent, false);
            LifeguardTower(root, new Vector3(62f, 0f, 181f));
            BeachSteps(root);
        }

        /// <summary>A lifeguard tower on the sand: posts, a deck with a hut and a ramp down to the beach.</summary>
        private static void LifeguardTower(Transform parent, Vector3 at)
        {
            var b = new BoxBuilder();
            var ground = Layout.TargetY(at.x, at.z) ?? -3f;
            var deckY = 2.4f;
            foreach (var (x, z) in new[] { (-1.3f, -1.3f), (1.3f, -1.3f), (-1.3f, 1.3f), (1.3f, 1.3f) })
                b.Block(new Vector3(x - 0.12f, -1f, z - 0.12f), new Vector3(x + 0.12f, deckY, z + 0.12f), Materials.White);
            b.Block(new Vector3(-1.8f, deckY, -1.8f), new Vector3(1.8f, deckY + 0.2f, 1.8f), Materials.Deck);
            // Hut with a window band facing the water
            b.Block(new Vector3(-1.2f, deckY + 0.2f, -1.2f), new Vector3(1.2f, deckY + 1.2f, 0.9f), Materials.White);
            b.Block(new Vector3(-1.2f, deckY + 1.2f, -1.2f), new Vector3(-1f, deckY + 2.1f, 0.9f), Materials.White);
            b.Block(new Vector3(1f, deckY + 1.2f, -1.2f), new Vector3(1.2f, deckY + 2.1f, 0.9f), Materials.White);
            b.Block(new Vector3(-1.2f, deckY + 1.2f, -1.2f), new Vector3(1.2f, deckY + 2.1f, -1f), Materials.White);
            b.Block(new Vector3(-1f, deckY + 1.2f, 0.85f), new Vector3(1f, deckY + 2.1f, 0.9f), Materials.Glass, false);
            b.Block(new Vector3(-1.5f, deckY + 2.1f, -1.5f), new Vector3(1.5f, deckY + 2.35f, 1.4f), Materials.Trim);
            // Railing round the front of the deck
            b.Block(new Vector3(-1.8f, deckY + 0.2f, 1.72f), new Vector3(1.8f, deckY + 1.1f, 1.8f), Materials.White, true);
            var go = b.Build("Lifeguard tower", parent, new Vector3(at.x, ground, at.z), 0f);
            // A ramp down the back, tilted (a separate piece: BoxBuilder boxes only turn about y)
            var ramp = new BoxBuilder();
            ramp.Box(Vector3.zero, new Vector3(1.2f, 0.15f, 4.1f), Materials.Deck);
            var r = ramp.Build("Ramp", go.transform, Vector3.zero, 0f);
            r.transform.localPosition = new Vector3(0f, deckY / 2f, -3.3f);
            r.transform.localRotation = Quaternion.Euler(-34f, 0f, 0f);
        }

        /// <summary>A public path from the end of Shore Drive past 1 Shore Drive, with steps down the bank to the sand.</summary>
        private static void BeachSteps(Transform parent)
        {
            var b = new BoxBuilder();
            const float x0 = 6.5f, x1 = 10.5f;
            var dune = Layout.CurveZ(Layout.DuneLine, 8.5f);
            b.Block(new Vector3(x0, -0.25f, SunsetShores.LotFrontZ), new Vector3(x1, 0.04f, dune), Materials.Concrete, false);
            // Steps down the 3 m bank: 8 treads
            var top = Layout.TargetY(8.5f, dune) ?? 0f;
            var foot = Layout.TargetY(8.5f, dune + 3.5f) ?? -2f;
            for (var i = 0; i < 8; i++)
            {
                var y = top - (top - foot) * (i + 1) / 8f;
                var z = dune + i * 0.45f;
                b.Block(new Vector3(x0, y - 0.6f, z), new Vector3(x1, y + 0.05f, z + 0.45f), Materials.Deck);
            }
            b.Build("Beach steps", parent, Vector3.zero, 0f);
        }
    }
}
