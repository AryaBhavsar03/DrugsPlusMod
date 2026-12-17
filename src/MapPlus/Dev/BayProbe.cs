using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.PlayerScripts;
using Schedule1Mods.Shared;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace MapPlus.Dev
{
    /// <summary>
    /// "-Suite probe-bay": the bay north of Downtown/Uptown where Sunset Shores goes. Heights, terrain layers, the
    /// baked navmesh, road pieces and street furniture to copy, runtime navmesh building on the terrain, and clear
    /// screenshots (fog off, the player's camera settings).
    /// </summary>
    internal static class BayProbe
    {
        // The bay, with a margin onto the surrounding shores.
        private const float MinX = -40f, MaxX = 220f, MinZ = 70f, MaxZ = 260f;

        public static IEnumerator Run(HarnessContext ctx)
        {
            var sb = new StringBuilder();
            var terrain = Terrain.activeTerrains.First(t => t.name == "Main Terrain");
            var data = terrain.terrainData;
            sb.AppendLine($"Main Terrain: pos {terrain.transform.position} size {data.size} heightRes {data.heightmapResolution} alphaRes {data.alphamapResolution} layers {data.alphamapLayers} holesRes {data.holesResolution} detailRes {data.detailResolution} tree instances {data.treeInstanceCount} drawInstanced {terrain.drawInstanced} pixelError {terrain.heightmapPixelError} basemapDist {terrain.basemapDistance} layer {LayerMask.LayerToName(terrain.gameObject.layer)}");
            sb.AppendLine($"  material {terrain.materialTemplate?.name} shader {terrain.materialTemplate?.shader?.name} collider {terrain.GetComponent<TerrainCollider>() != null}");
            foreach (var layer in data.terrainLayers)
                sb.AppendLine($"  layer {layer.name}: diffuse {layer.diffuseTexture?.name} {layer.diffuseTexture?.width}x{layer.diffuseTexture?.height} readable {layer.diffuseTexture?.isReadable} tile {layer.tileSize} offset {layer.tileOffset} remapMin {layer.diffuseRemapMin} remapMax {layer.diffuseRemapMax} smoothness {layer.smoothness} metallic {layer.metallic}");
            foreach (var layer in data.terrainLayers)
                if (layer.diffuseTexture != null)
                    SaveTexture(ctx, layer.diffuseTexture, $"terrainlayer_{layer.name}");

            // Height grid over the bay: terrain height, the top collider and the baked navmesh, 2 m apart.
            var csv = new StringBuilder("x,z,terrain,top,collider,layer,nav,navArea,splat\n");
            const float step = 2f;
            var w = (int)((MaxX - MinX) / step);
            var h = (int)((MaxZ - MinZ) / step);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Texture2D splat0 = null;
            try
            {
                splat0 = data.GetAlphamapTexture(0);
                sb.AppendLine($"  alphamap texture 0: {splat0?.name} {splat0?.width}x{splat0?.height} {splat0?.format} readable {splat0?.isReadable}; textures {data.alphamapTextureCount}");
            }
            catch (Exception e)
            {
                sb.AppendLine($"  GetAlphamapTexture failed: {e.Message}");
            }
            TerrainApiTests(ctx, sb, terrain);
            for (var j = 0; j < h; j++)
            {
                for (var i = 0; i < w; i++)
                {
                    var x = MinX + (i + 0.5f) * step;
                    var z = MinZ + (j + 0.5f) * step;
                    var th = terrain.SampleHeight(new Vector3(x, 0, z)) + terrain.transform.position.y;
                    var top = float.NaN;
                    var colName = "";
                    var layerName = "";
                    var origin = new Vector3(x, 200f, z);
                    if (Physics.Raycast(origin, Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        top = hit.point.y;
                        colName = hit.collider.name.Replace(',', ' ');
                        layerName = LayerMask.LayerToName(hit.collider.gameObject.layer);
                    }
                    var navY = float.NaN;
                    var navArea = -1;
                    if (NavMesh.SamplePosition(new Vector3(x, float.IsNaN(top) ? th : top, z), out var navHit, 1.5f, NavMesh.AllAreas))
                    {
                        navY = navHit.position.y;
                        navArea = AreaIndex(navHit.mask);
                    }
                    var dominant = -1;
                    if (splat0 != null && splat0.isReadable)
                    {
                        var s = splat0.GetPixelBilinear((x - terrain.transform.position.x) / data.size.x, (z - terrain.transform.position.z) / data.size.z);
                        var weights = new[] { s.r, s.g, s.b, s.a };
                        dominant = Array.IndexOf(weights, weights.Max());
                    }
                    csv.AppendLine($"{x:0},{z:0},{th:0.00},{top:0.00},{colName},{layerName},{navY:0.00},{navArea},{dominant}");

                    // Image: blue below the water line (-6.5), green/brown above by height; red = top collider not
                    // terrain (buildings, roads); white dots = baked navmesh.
                    Color c;
                    var y = float.IsNaN(top) ? th : top;
                    if (y < -6.5f)
                        c = Color.Lerp(new Color(0f, 0f, 0.25f), new Color(0.2f, 0.4f, 0.8f), Mathf.InverseLerp(-14f, -6.5f, y));
                    else if (layerName != "Terrain" && layerName != "")
                        c = Color.Lerp(new Color(0.5f, 0.1f, 0.1f), new Color(1f, 0.5f, 0.5f), Mathf.InverseLerp(-6.5f, 15f, y));
                    else
                        c = Color.Lerp(new Color(0.1f, 0.35f, 0.1f), new Color(0.8f, 0.8f, 0.5f), Mathf.InverseLerp(-6.5f, 15f, y));
                    if (!float.IsNaN(navY) && (i + j) % 2 == 0)
                        c = Color.Lerp(c, Color.white, 0.6f);
                    tex.SetPixel(i, j, c);
                }
                if (j % 10 == 0)
                    yield return null;
            }
            tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(ctx.OutDir, "bay_heights.png"), UnityEngine.Il2CppImageConversionManager.EncodeToPNG(tex));
            ctx.WriteFile("bay_grid.csv", csv.ToString());
            sb.AppendLine($"bay_heights.png: x {MinX}..{MaxX}, z {MinZ}..{MaxZ}, {step} m/px, {w}x{h}, bottom-left = min x, min z (north = up)");

            // Objects in or around the bay
            sb.AppendLine().AppendLine("Map objects with a renderer or collider whose bounds reach into the bay (x 0..170, z 95..230):");
            var mapRoot = GameObject.Find("Map");
            var seen = new HashSet<string>();
            foreach (var t in mapRoot.GetComponentsInChildren<Transform>(true))
            {
                if (Depth(t) != 3 && Depth(t) != 4)
                    continue;
                var b = Bounds(t);
                if (b == null || b.Value.max.x < 0 || b.Value.min.x > 170 || b.Value.max.z < 95 || b.Value.min.z > 230)
                    continue;
                var key = Path(t);
                if (!seen.Add(key))
                    continue;
                sb.AppendLine($"  {key} pos {V(t.position)} rot {t.eulerAngles.y:0} bounds {V(b.Value.center)} size {V(b.Value.size)} active {t.gameObject.activeInHierarchy}");
            }

            // Road pieces: one of each kind, with its parts
            sb.AppendLine().AppendLine("Road piece kinds (Map/Hyland Point/Roads):");
            var roads = GameObject.Find("Map/Hyland Point/Roads").transform;
            foreach (var group in Enumerable.Range(0, roads.childCount).Select(roads.GetChild).GroupBy(c => BaseName(c.name)))
            {
                var first = group.First();
                var b = Bounds(first);
                sb.AppendLine($"  {group.Key} x{group.Count()}: e.g. '{first.name}' pos {V(first.position)} rot {V(first.eulerAngles)} scale {V(first.localScale)} bounds size {(b != null ? V(b.Value.size) : "-")} comps [{Comps(first.gameObject)}]");
                foreach (var part in first.GetComponentsInChildren<Transform>(true).Where(p => p != first).Take(14))
                {
                    var mf = part.GetComponent<MeshFilter>();
                    var col = part.GetComponent<Collider>();
                    sb.AppendLine($"      {part.name} local {V(first.InverseTransformPoint(part.position))} mesh {(mf != null && mf.sharedMesh != null ? mf.sharedMesh.name + " " + V(mf.sharedMesh.bounds.size) : "-")} collider {col?.GetIl2CppType().Name} layer {LayerMask.LayerToName(part.gameObject.layer)} mat {part.GetComponent<Renderer>()?.sharedMaterial?.name} comps [{Comps(part.gameObject)}]");
                }
            }

            // Street furniture kinds (first of each) under Map/Hyland Point
            sb.AppendLine().AppendLine("Street furniture (first of each group):");
            foreach (var groupName in new[] { "Street Lights", "Utility Poles", "ATMs", "VendingMachines", "Fire Hydrants", "Bus stops", "Bushes", "Rocks", "Payphones", "Recyclers", "Traffic Lights" })
            {
                var g = GameObject.Find("Map/Hyland Point/" + groupName);
                if (g == null)
                    continue;
                foreach (var kind in Enumerable.Range(0, g.transform.childCount).Select(g.transform.GetChild).GroupBy(c => BaseName(c.name)))
                {
                    var first = kind.First();
                    var b = Bounds(first);
                    sb.AppendLine($"  {groupName}/{kind.Key} x{kind.Count()}: e.g. pos {V(first.position)} rot {first.eulerAngles.y:0} size {(b != null ? V(b.Value.size) : "-")} comps [{Comps(first.gameObject)}]");
                }
            }

            // Instanced trees: what the inactive markers are
            var trees = GameObject.Find("InstancedMapTrees");
            if (trees == null)
                trees = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.name == "InstancedMapTrees" && g.transform.parent == null);
            if (trees != null)
            {
                sb.AppendLine().AppendLine($"InstancedMapTrees: {trees.transform.childCount} children, active {trees.activeSelf}, comps [{Comps(trees)}]");
                foreach (var kind in Enumerable.Range(0, trees.transform.childCount).Select(trees.transform.GetChild).GroupBy(c => BaseName(c.name)).Take(20))
                {
                    var first = kind.First();
                    sb.AppendLine($"  {kind.Key} x{kind.Count()}: e.g. pos {V(first.position)} scale {V(first.localScale)} comps [{Comps(first.gameObject)}] children {first.childCount}");
                }
            }

            ctx.WriteFile("bay.txt", sb.ToString());

            // Screenshots: the bay from the Downtown shore, from Northtown, from the air; the Modern mansion; Suburbia
            // houses; the central Gas-Mart.
            var shots = new (Vector3 From, Vector3 To, string Name)[]
            {
                (new Vector3(70f, 40f, 60f), new Vector3(80f, -6f, 170f), "bay_from_south_high"),
                (new Vector3(50f, 4f, 104f), new Vector3(90f, -3f, 170f), "bay_from_wharf"),
                (new Vector3(-30f, 25f, 150f), new Vector3(80f, -6f, 150f), "bay_from_west"),
                (new Vector3(200f, 35f, 160f), new Vector3(60f, -6f, 150f), "bay_from_east"),
                (new Vector3(80f, 160f, 60f), new Vector3(80f, -6f, 150f), "bay_overhead"),
                (new Vector3(105f, 14f, 95f), new Vector3(128f, 7f, 114f), "modern_mansion"),
                (new Vector3(95f, 14f, -95f), new Vector3(110f, 4f, -125f), "suburbia_houses"),
                (new Vector3(35f, 12f, 10f), new Vector3(16f, 2f, -7f), "gas_station_central"),
                (new Vector3(-95f, 8f, 75f), new Vector3(-112f, -2f, 65f), "gas_station_west"),
            };
            foreach (var shot in shots)
                yield return Shot(ctx, shot.From, shot.To, shot.Name);
        }

        /// <summary>
        /// Which terrain APIs survive in the IL2CPP build (unused ones lose their native calls): reading heights,
        /// the heightmap render texture, writing heights back through it, alphamap textures, terrain layers.
        /// A real edit raises a 6x6 m patch of seabed by 4 m and puts it back.
        /// </summary>
        private static void TerrainApiTests(HarnessContext ctx, StringBuilder sb, Terrain terrain)
        {
            var data = terrain.terrainData;
            var res = data.heightmapResolution;
            var size = data.size;
            // Heightmap sample index for world (70, 150): in the bay.
            var hx = Mathf.RoundToInt((70f - terrain.transform.position.x) / size.x * (res - 1));
            var hz = Mathf.RoundToInt((150f - terrain.transform.position.z) / size.z * (res - 1));
            sb.AppendLine($"Terrain API tests at heightmap ({hx},{hz}): GetHeight {data.GetHeight(hx, hz):0.000} m, SampleHeight {terrain.SampleHeight(new Vector3(70f, 0f, 150f)):0.000}");

            void Try(string name, Action action)
            {
                try
                {
                    action();
                    ctx.Check($"terrainapi.{name}", true);
                }
                catch (Exception e)
                {
                    sb.AppendLine($"  {name} FAILED: {e.GetType().Name}: {e.Message}");
                    ctx.Check($"terrainapi.{name}", false, e.Message);
                }
            }

            Try("GetHeights", () =>
            {
                var raw = data.GetHeights(hx, hz, 2, 2);
                var arr = raw.Cast<Il2CppSystem.Array>();
                sb.AppendLine($"  GetHeights -> rank {arr.Rank} length {arr.Length} [0,0] {arr.GetValue(0, 0).Unbox<float>():0.00000}");
            });

            RenderTexture hm = null;
            Try("heightmapTexture", () =>
            {
                hm = data.heightmapTexture;
                sb.AppendLine($"  heightmapTexture {hm.width}x{hm.height} format {hm.format} graphicsFormat {hm.graphicsFormat}");
            });
            if (hm == null)
                return;

            const int patch = 24; // 6 m at 0.25 m per sample
            float[] before = null;
            Try("readHeightmap", () =>
            {
                before = ReadHeights(hm, hx, hz, patch);
                sb.AppendLine($"  read patch: texture value {before[0]:0.000000} vs GetHeight/size.y {data.GetHeight(hx, hz) / size.y:0.000000} (ratio {(before[0] / (data.GetHeight(hx, hz) / size.y)):0.000})");
            });
            if (before == null)
                return;

            Try("writeHeightmap", () =>
            {
                var ratio = before[0] / Mathf.Max(1e-6f, data.GetHeight(hx, hz) / size.y);
                var raised = before.Select(v => v + 4f / size.y * ratio).ToArray();
                WriteHeights(data, hm, hx, hz, patch, raised);
                var after = terrain.SampleHeight(new Vector3(70f, 0f, 150f));
                var rayHit = Physics.Raycast(new Vector3(70.5f, 100f, 150.5f), Vector3.down, out var hit, 300f, 1 << terrain.gameObject.layer, QueryTriggerInteraction.Ignore);
                sb.AppendLine($"  after +4 m: SampleHeight {after:0.000}, GetHeight {data.GetHeight(hx + 2, hz + 2):0.000}, collider raycast {(rayHit ? hit.point.y.ToString("0.000") : "miss")}");
                WriteHeights(data, hm, hx, hz, patch, before);
                sb.AppendLine($"  restored: SampleHeight {terrain.SampleHeight(new Vector3(70f, 0f, 150f)):0.000}");
            });

            Try("alphamapTextureWrite", () =>
            {
                var splat = data.GetAlphamapTexture(0);
                var ax = (int)((70f - terrain.transform.position.x) / size.x * splat.width);
                var az = (int)((150f - terrain.transform.position.z) / size.z * splat.height);
                var original = splat.GetPixel(ax, az);
                splat.SetPixel(ax, az, new Color(0f, 0f, 1f, 0f));
                splat.Apply();
                var changed = splat.GetPixel(ax, az);
                splat.SetPixel(ax, az, original);
                splat.Apply();
                data.SetBaseMapDirty();
                sb.AppendLine($"  alphamap pixel {original} -> {changed} -> restored");
            });

            Try("terrainLayersSet", () =>
            {
                var layers = data.terrainLayers;
                data.terrainLayers = layers;
                sb.AppendLine($"  terrainLayers re-assigned ({layers.Length})");
            });
        }

        /// <summary>Reads a square of the heightmap render texture as floats (the texture's own encoding).</summary>
        internal static float[] ReadHeights(RenderTexture hm, int x, int z, int n)
        {
            var rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
            Graphics.CopyTexture(hm, 0, 0, x, z, n, n, rt, 0, 0, 0, 0);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(n, n, TextureFormat.RFloat, false, true);
            tex.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            var values = new float[n * n];
            for (var j = 0; j < n; j++)
                for (var i = 0; i < n; i++)
                    values[j * n + i] = tex.GetPixel(i, j).r;
            Object.Destroy(tex);
            return values;
        }

        /// <summary>Writes a square of heights (the texture's own encoding) into the terrain and syncs the collider.</summary>
        internal static void WriteHeights(TerrainData data, RenderTexture hm, int x, int z, int n, float[] values)
        {
            var tex = new Texture2D(n, n, TextureFormat.RFloat, false, true);
            for (var j = 0; j < n; j++)
                for (var i = 0; i < n; i++)
                    tex.SetPixel(i, j, new Color(values[j * n + i], 0f, 0f, 1f));
            tex.Apply();
            var rt = RenderTexture.GetTemporary(n, n, 0, hm.format, RenderTextureReadWrite.Linear);
            Graphics.Blit(tex, rt);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            data.CopyActiveRenderTextureToHeightmap(new RectInt(0, 0, n, n), new Vector2Int(x, z), TerrainHeightmapSyncControl.HeightAndLod);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            data.SyncHeightmap();
            Object.Destroy(tex);
        }

        /// <summary>Screenshot from a temporary camera with the player camera's settings, fog off.</summary>
        public static IEnumerator Shot(HarnessContext ctx, Vector3 from, Vector3 to, string name)
        {
            var main = Camera.main;
            var go = new GameObject("MapPlus_ProbeCamera");
            var cam = go.AddComponent<Camera>();
            if (main != null)
                cam.CopyFrom(main);
            cam.depth = (main != null ? main.depth : 0f) + 50f;
            cam.farClipPlane = 1500f;
            cam.fieldOfView = 60f;
            go.transform.position = from;
            var dir = (to - from).normalized;
            go.transform.LookAt(to, Mathf.Abs(dir.y) > 0.95f ? Vector3.forward : Vector3.up);
            var fog = RenderSettings.fog;
            RenderSettings.fog = false;
            MapPlus.World.CopyDrawer.View = go.transform;
            yield return ctx.Screenshot(name);
            MapPlus.World.CopyDrawer.View = null;
            RenderSettings.fog = fog;
            Object.Destroy(go);
        }

        private static int AreaIndex(int mask)
        {
            for (var i = 0; i < 32; i++)
                if ((mask & (1 << i)) != 0)
                    return i;
            return -1;
        }

        private static void SaveTexture(HarnessContext ctx, Texture2D source, string name)
        {
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(source.width, source.height, TextureFormat.ARGB32, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(ctx.OutDir, name + ".png"), UnityEngine.Il2CppImageConversionManager.EncodeToPNG(copy));
            Object.Destroy(copy);
        }

        private static Bounds? Bounds(Transform t)
        {
            Bounds? b = null;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (b == null)
                    b = r.bounds;
                else
                {
                    var bb = b.Value;
                    bb.Encapsulate(r.bounds);
                    b = bb;
                }
            }
            return b;
        }

        private static string BaseName(string name)
        {
            var i = name.IndexOf(" (", StringComparison.Ordinal);
            return (i > 0 ? name.Substring(0, i) : name).Trim();
        }

        private static int Depth(Transform t)
        {
            var d = 0;
            for (var p = t.parent; p != null; p = p.parent)
                d++;
            return d;
        }

        private static string Path(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent)
                parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string Comps(GameObject go) =>
            string.Join(",", go.GetComponents<Component>().Select(c => c.GetIl2CppType().Name).Where(n => n != "Transform"));

        private static string V(Vector3 v) => $"({v.x:0.##}, {v.y:0.##}, {v.z:0.##})";
    }
}
