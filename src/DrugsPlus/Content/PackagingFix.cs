using System.Collections;
using HarmonyLib;
using Il2CppScheduleOne.Packaging;
using Il2CppScheduleOne.Product;
using MelonLoader;
using UnityEngine;

namespace DrugsPlus.Content
{
    /// <summary>
    /// Percocet dropped by the Packaging Station Mk II is packed into the baggie or jar it lands in, like the game's own
    /// products. A packaging packs a product while it passes through the trigger in the packaging's middle slowly
    /// enough (a baggie: under 1 m/s for 0.05 s). The game's rocks and buds always do; a light, thin tablet often
    /// dropped straight through and came to rest flat on the bag's bottom, below that trigger, never packed
    /// (measured with "-Suite probe-pack"). So a dropped tablet that comes to rest inside a packaging that isn't full
    /// is packed there, through the packaging's own PackProduct.
    /// </summary>
    internal static class PackagingFix
    {
        private const float WatchSeconds = 4f;
        private const float RestSpeed = 0.05f; // m/s

        [HarmonyPatch(typeof(PackagingTool), nameof(PackagingTool.DropProduct))]
        private static class PackDroppedTablets
        {
            private static void Prefix(PackagingTool __instance, out int __state) =>
                __state = __instance?.ProductInstances?.Count ?? 0;

            private static void Postfix(PackagingTool __instance, int __state)
            {
                if (__instance == null || __instance.ProductItem == null || __instance.ProductItem.ID != Ids.Percocet)
                    return;
                var products = __instance.ProductInstances;
                for (var i = __state; products != null && i < products.Count; i++)
                {
                    if (products[i] != null)
                        MelonCoroutines.Start(Watch(__instance, products[i]));
                }
            }
        }

        private static IEnumerator Watch(PackagingTool tool, FunctionalProduct product)
        {
            for (var t = 0f; t < WatchSeconds; t += Time.deltaTime)
            {
                yield return null;
                if (tool == null || product == null)
                    yield break;
                var body = product.GetComponent<Rigidbody>();
                if (body == null)
                    yield break; // packed: the packaging takes its rigidbody away
                if (t < 0.2f || (!body.IsSleeping() && body.velocity.magnitude > RestSpeed))
                    continue;
                var packaging = PackagingAround(tool, product.transform.position);
                if (packaging != null && !packaging.PackedProducts.Contains(product))
                    packaging.PackProduct(product);
                yield break;
            }
        }

        /// <summary>The packaging on the station whose walls enclose <paramref name="point"/>, if it can take more.</summary>
        private static FunctionalPackaging PackagingAround(PackagingTool tool, Vector3 point)
        {
            var instances = tool.PackagingInstances;
            for (var i = 0; instances != null && i < instances.Count; i++)
            {
                var packaging = instances[i]?.Packaging;
                if (packaging == null || packaging.IsFull || packaging.IsSealed)
                    continue;
                if (Inside(packaging.transform, point))
                    return packaging;
            }
            return null;
        }

        /// <summary>Whether a point is within the packaging's solid colliders (its walls and floor), with a little margin.</summary>
        private static bool Inside(Transform packaging, Vector3 point)
        {
            var any = false;
            var bounds = default(Bounds);
            foreach (var c in packaging.GetComponentsInChildren<Collider>(false))
            {
                if (c == null || !c.enabled || c.isTrigger)
                    continue;
                if (!any)
                    bounds = c.bounds;
                else
                    bounds.Encapsulate(c.bounds);
                any = true;
            }
            if (!any)
                return false;
            bounds.Expand(0.01f);
            return bounds.Contains(point);
        }
    }
}
