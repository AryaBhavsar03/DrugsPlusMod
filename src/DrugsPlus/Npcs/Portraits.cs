using System.IO;
using UnityEngine;

namespace DrugsPlus.Npcs
{
    /// <summary>
    /// Phone portraits shipped inside the DLL (src/DrugsPlus/Assets/Portraits/*.png).
    /// S1API's generated portrait misses clothing on this game version, so custom NPCs get an explicit icon,
    /// which takes precedence over the generated one.
    /// </summary>
    internal static class Portraits
    {
        public static Sprite Load(string fileName)
        {
            using var stream = typeof(Portraits).Assembly.GetManifestResourceStream("Portraits." + fileName);
            if (stream == null)
                return null;

            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);

            var texture = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            if (!Il2CppImageConversionManager.LoadImage(texture, buffer.ToArray()))
                return null;
            texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }
    }
}
