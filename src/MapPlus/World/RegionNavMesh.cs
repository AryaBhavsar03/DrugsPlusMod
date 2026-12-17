using System.Collections.Generic;
using MapPlus.Region;
using MelonLoader;
using UnityEngine;
using UnityEngine.AI;

namespace MapPlus.World
{
    /// <summary>
    /// The navmesh NPCs walk on in Sunset Shores. The game bakes its navmesh in the editor (4 agent types, volume
    /// ending at z 188), so the new land has none; this builds one at load for every agent type and links it to
    /// the game's at Sunset Drive (across the Downtown wharf) and at the grass ramp down to Northtown.
    ///
    /// Terrain sources build empty at runtime, so the ground is a mesh made from the terrain heights; the buildings,
    /// roads and props are collected from their colliders.
    /// </summary>
    internal static class RegionNavMesh
    {
        private static readonly Bounds Area = new(new Vector3(101f, 4f, 159.5f), new Vector3(226f, 28f, 109f)); // x -12..214, z 105..214
        private static readonly List<NavMeshDataInstance> Instances = new();
        private static readonly List<NavMeshLinkInstance> Links = new();

        /// <summary>Where the region's navmesh meets the game's: (game side, region side, width).</summary>
        public static readonly (Vector3 From, Vector3 To, float Width)[] Connections =
        {
            (new Vector3(SunsetShores.SunsetDriveX, 0.05f, 93.5f), new Vector3(SunsetShores.SunsetDriveX, 0.05f, 108f), 6f),
            (new Vector3(86f, 0.05f, 108f), new Vector3(93f, 0.05f, 119f), 4f),
            (new Vector3(-6f, -4f, 126f), new Vector3(4f, -1.2f, 126f), 6f),
            (new Vector3(-8f, -4f, 140f), new Vector3(2f, -1.6f, 140f), 6f),
        };

        public static int AgentTypes => Instances.Count;

        public static bool Build(MelonLogger.Instance log)
        {
            Clear();
            var started = Time.realtimeSinceStartup;
            var ground = GroundMesh();
            var sources = new Il2CppSystem.Collections.Generic.List<NavMeshBuildSource>();
            var markups = new Il2CppSystem.Collections.Generic.List<NavMeshBuildMarkup>();
            // Everything solid except the terrain (it builds empty; the ground mesh stands in for it) and water
            var mask = ~(1 << LayerMask.NameToLayer("Terrain")) & ~(1 << LayerMask.NameToLayer("Water")) & ~(1 << LayerMask.NameToLayer("NPC")) & ~(1 << LayerMask.NameToLayer("Player"));
            // Only MapPlus's own objects: the game's geometry already has its baked navmesh, and duplicates of it would
            // be islands NPCs could get stuck on.
            NavMeshBuilder.CollectSources(SunsetShores.Root.transform, mask, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            var groundSource = new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Mesh,
                sourceObject = ground,
                transform = Matrix4x4.identity,
                area = 0,
            };
            sources.Add(groundSource);

            for (var i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                var settings = NavMesh.GetSettingsByIndex(i);
                var data = NavMeshBuilder.BuildNavMeshData(settings, sources, Area, Vector3.zero, Quaternion.identity);
                if (data == null)
                {
                    log.Warning($"Navmesh for agent type {settings.agentTypeID} could not be built.");
                    continue;
                }
                Instances.Add(NavMesh.AddNavMeshData(data));
                foreach (var (from, to, width) in Connections)
                {
                    var link = new NavMeshLinkData
                    {
                        startPosition = from,
                        endPosition = to,
                        width = width,
                        bidirectional = true,
                        agentTypeID = settings.agentTypeID,
                        area = 0,
                        costModifier = -1f,
                    };
                    var instance = NavMesh.AddLink(link);
                    if (instance.valid)
                        Links.Add(instance);
                }
            }
            log.Msg($"Sunset Shores navmesh: {Instances.Count} agent types, {Links.Count} links, {sources.Count} sources, {(Time.realtimeSinceStartup - started) * 1000f:0} ms.");
            return Instances.Count > 0;
        }

        public static void Clear()
        {
            foreach (var link in Links)
                NavMesh.RemoveLink(link);
            foreach (var instance in Instances)
                NavMesh.RemoveNavMeshData(instance);
            Links.Clear();
            Instances.Clear();
        }

        /// <summary>The new ground as a mesh: terrain heights on a 1 m grid wherever the land is above the water.</summary>
        private static Mesh GroundMesh()
        {
            var terrain = TerrainEditor.FindMain().Terrain;
            var ty = terrain.transform.position.y;
            const float step = 1f;
            var min = Area.min;
            var nx = (int)(Area.size.x / step) + 1;
            var nz = (int)(Area.size.z / step) + 1;
            var vertices = new Vector3[nx * nz];
            var walkable = new bool[nx * nz];
            for (var j = 0; j < nz; j++)
            {
                for (var i = 0; i < nx; i++)
                {
                    var x = min.x + i * step;
                    var z = min.z + j * step;
                    var target = Layout.TargetY(x, z);
                    var y = terrain.SampleHeight(new Vector3(x, 0f, z)) + ty;
                    vertices[j * nx + i] = new Vector3(x, y, z);
                    // The new low ground only (not the Uptown plateau or cliffs the area also covers)
                    walkable[j * nx + i] = target.HasValue && y > Layout.WaterY - 0.2f && y < Layout.GroundY + 0.5f;
                }
            }
            var triangles = new List<int>();
            for (var j = 0; j < nz - 1; j++)
            {
                for (var i = 0; i < nx - 1; i++)
                {
                    var a = j * nx + i;
                    var b = a + 1;
                    var c = a + nx;
                    var d = c + 1;
                    if (!(walkable[a] && walkable[b] && walkable[c] && walkable[d]))
                        continue;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            }
            var mesh = new Mesh { name = "Sunset Shores navmesh ground", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
