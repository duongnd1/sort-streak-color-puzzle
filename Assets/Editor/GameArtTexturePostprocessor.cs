using System.IO;
using UnityEditor;
using UnityEngine;

namespace SortStreak.EditorTools
{
    /// <summary>
    /// Ensures every imported PNG under Assets/GameArt/ receives clean 2D Sprite or Spine Atlas settings
    /// without touching legacy Assets/assets/ or Assets/Resources/.
    /// </summary>
    public sealed class GameArtTexturePostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/GameArt/"))
                return;

            var importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.sRGBTexture = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;

            if (assetPath.StartsWith("Assets/GameArt/Spine/"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                bool isPma = HasPmaAtlasInFolder(Path.GetDirectoryName(assetPath));
                importer.alphaIsTransparency = !isPma;
                return;
            }

            if (assetPath.StartsWith("Assets/GameArt/Sprites/") || assetPath.StartsWith("Assets/GameArt/Effects/"))
            {
                importer.textureType = TextureImporterType.Sprite;
                if (importer.spriteImportMode == SpriteImportMode.None)
                    importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.spritePixelsPerUnit = 100f;
                importer.textureCompression = TextureImporterCompression.Uncompressed;

                // Effects & rope mid textures with tiling shaders use Repeat wrap
                string lower = assetPath.ToLowerInvariant();
                if (lower.Contains("noise") || lower.Contains("stream") || lower.Contains("trail") || lower.Contains("band") || lower.Contains("_mid.png"))
                    importer.wrapMode = TextureWrapMode.Repeat;
            }
        }

        private static bool HasPmaAtlasInFolder(string assetFolder)
        {
            if (string.IsNullOrEmpty(assetFolder) || !Directory.Exists(assetFolder))
                return false;

            foreach (string atlasPath in Directory.GetFiles(assetFolder, "*.atlas.txt"))
            {
                try
                {
                    string head = File.ReadAllText(atlasPath);
                    if (head.Length > 512) head = head.Substring(0, 512);
                    if (head.Contains("pma:true") || head.Contains("pma: true"))
                        return true;
                }
                catch
                {
                    // Ignore IO errors during import
                }
            }
            return false;
        }
    }
}
