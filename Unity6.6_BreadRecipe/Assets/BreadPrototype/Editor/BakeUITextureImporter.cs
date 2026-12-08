using System.IO;
using UnityEditor;
using UnityEngine;

namespace BreadPrototype.Editor
{
    // Keeps the baking UI art (exported from Figma at 2x) crisp: clamped edges, uncompressed by default.
    // Windows builds use high-quality BC7 instead (a quarter of the size, hardly different on screen).
    // BC7 only takes sizes that are multiples of 4, and on non-power-of-two art only without mipmaps, so
    // non-power-of-two art has no mipmaps (the UI is drawn at or near its own size anyway). PNGs whose size
    // isn't a multiple of 4 stay uncompressed (RGBA32, 4x the memory): pad them with
    // UI_Editor/tools/pad_bakeui_to_4.py, which repeats the last column/row (no seam when stretched).
    internal sealed class BakeUITextureImporter : AssetPostprocessor
    {
        private static bool IsBakeUI(string path) => path.Contains("/Resources/BakeUI/");

        private void OnPreprocessTexture()
        {
            if (!IsBakeUI(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            bool tiny = false;
            if (PngSize(assetPath) is Vector2Int size)
            {
                importer.mipmapEnabled = Mathf.IsPowerOfTwo(size.x) && Mathf.IsPowerOfTwo(size.y);
                // Crumbs and other small bits lose the most to BC7 and save almost nothing, so they stay uncompressed.
                tiny = size.x <= 128 && size.y <= 128;
            }
            TextureImporterPlatformSettings windows = importer.GetPlatformTextureSettings("Standalone");
            windows.overridden = !tiny;
            windows.maxTextureSize = 2048;
            windows.format = TextureImporterFormat.BC7;
            windows.compressionQuality = 100; // best BC7 search: same size, closest to the PNG (only importing is slower)
            importer.SetPlatformTextureSettings(windows);
        }

        // Width and height from the PNG header (the importer's own size is only known after importing).
        private static Vector2Int? PngSize(string path)
        {
            if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
            var header = new byte[24];
            using (FileStream file = File.OpenRead(path))
                if (file.Read(header, 0, 24) < 24) return null;
            int Read(int at) => header[at] << 24 | header[at + 1] << 16 | header[at + 2] << 8 | header[at + 3];
            return new Vector2Int(Read(16), Read(20));
        }
    }
}
