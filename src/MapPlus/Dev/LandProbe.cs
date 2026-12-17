using System.Collections;
using System.Linq;
using System.Text;
using MapPlus.World;
using Schedule1Mods.Shared;
using UnityEngine;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-land": builds the land for real and copies the Westville Gas-Mart onto it (testing the batch-root
    /// relocation), then photographs the region from all sides.
    /// </summary>
    internal static class LandProbe
    {
        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var started = Time.realtimeSinceStartup;
            var ok = LandBuilder.Build(Core.Log);
            sb.AppendLine($"land built in {(Time.realtimeSinceStartup - started) * 1000f:0} ms, ok {ok}");
            ctx.Check("land.build", ok);
            yield return new WaitForSeconds(1f);

            foreach (var p in new[] { new Vector3(60f, 0f, 140f), new Vector3(20f, 0f, 130f), new Vector3(150f, 0f, 160f), new Vector3(80f, 0f, 185f) })
            {
                var hit = Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out var rh, 100f, ~0, QueryTriggerInteraction.Ignore);
                sb.AppendLine($"ground at ({p.x},{p.z}): {(hit ? $"{rh.point.y:0.00} on {rh.collider.name}" : "miss")}");
            }

            var gas = GameObject.Find("Map/Hyland Point/Region_Westville/Slums Gas Station");
            var building = gas.transform.Find("slums gas station");
            var b = building.GetComponentsInChildren<Renderer>(true).Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            sb.AppendLine($"Westville Gas-Mart root {gas.transform.position} rot {gas.transform.eulerAngles.y}; building bounds {b.center} size {b.size}; children: {string.Join(", ", Enumerable.Range(0, gas.transform.childCount).Select(i => gas.transform.GetChild(i).name))}");

            var parent = new GameObject("MapPlus_Test").transform;
            var copy = ObjectCloner.Clone(gas, new Vector3(70f, -0.15f, 118f), Quaternion.Euler(0f, 0f, 0f), parent);
            var batched = copy.GetComponentsInChildren<Renderer>(true).Count(r => r.isPartOfStaticBatch);
            var rooted = copy.GetComponentsInChildren<Renderer>(true).Count(r => r.isPartOfStaticBatch && r.staticBatchRootTransform != null);
            sb.AppendLine($"copy: {batched} batched renderers, {rooted} with a batch root");
            ctx.Check("land.clone_roots", batched > 0 && rooted == batched, $"{rooted}/{batched}");
            yield return new WaitForSeconds(1f);

            var shots = new (Vector3 From, Vector3 To, string Name)[]
            {
                (new Vector3(70f, 45f, 60f), new Vector3(80f, -1f, 160f), "land_from_south"),
                (new Vector3(-30f, 25f, 150f), new Vector3(80f, -2f, 160f), "land_from_west"),
                (new Vector3(100f, 30f, 240f), new Vector3(90f, -2f, 160f), "land_from_north"),
                (new Vector3(200f, 35f, 120f), new Vector3(100f, -2f, 165f), "land_from_east"),
                (new Vector3(90f, 6f, 160f), new Vector3(90f, -5f, 200f), "beach_ground"),
                (new Vector3(52f, 6f, 100f), new Vector3(70f, 2f, 118f), "gasmart_copy"),
                (new Vector3(-118f, 8f, 85f), new Vector3(-112.8f, -2f, 65f), "gasmart_original"),
            };
            foreach (var shot in shots)
                yield return BayProbe.Shot(ctx, shot.From, shot.To, shot.Name);
            ctx.WriteFile("land.txt", sb.ToString());
        }
    }
}
