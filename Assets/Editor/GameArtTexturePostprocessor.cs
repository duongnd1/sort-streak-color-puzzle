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
            if (string.IsNullOrEmpty(assetPath))
                return;

            // Auto-configure newly generated Market-Stall Shop & Candy UI Kit sprites cleanly on first import
            if (assetPath.StartsWith("Assets/Resources/FruitSwipeArt/Sprites/UI/Shop/") ||
                assetPath.StartsWith("Assets/Resources/FruitSwipeArt/Sprites/UI/Kit/"))
            {
                var shopImp = (TextureImporter)assetImporter;
                shopImp.textureType = TextureImporterType.Sprite;
                if (shopImp.spriteImportMode == SpriteImportMode.None)
                    shopImp.spriteImportMode = SpriteImportMode.Single;
                shopImp.mipmapEnabled = false;
                shopImp.npotScale = TextureImporterNPOTScale.None;
                shopImp.sRGBTexture = true;
                shopImp.alphaIsTransparency = true;
                shopImp.spritePixelsPerUnit = 100f;
                shopImp.filterMode = FilterMode.Bilinear;
                shopImp.wrapMode = assetPath.EndsWith("shop_wall_stripes.png") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                shopImp.textureCompression = TextureImporterCompression.Compressed;
                ApplyAndroidOverride(shopImp, TextureImporterFormat.ASTC_4x4, 1024);
                return;
            }

            if (!assetPath.StartsWith("Assets/GameArt/"))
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
                importer.textureCompression = TextureImporterCompression.Compressed;
                bool isPma = HasPmaAtlasInFolder(Path.GetDirectoryName(assetPath));
                importer.alphaIsTransparency = !isPma;
                ApplyAndroidOverride(importer, TextureImporterFormat.ASTC_6x6, 2048);
                return;
            }

            if (assetPath.StartsWith("Assets/GameArt/Sprites/") || assetPath.StartsWith("Assets/GameArt/Effects/"))
            {
                importer.textureType = TextureImporterType.Sprite;
                if (importer.spriteImportMode == SpriteImportMode.None)
                    importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.spritePixelsPerUnit = 100f;
                importer.textureCompression = TextureImporterCompression.Compressed;

                // Effects & rope mid textures with tiling shaders use Repeat wrap
                string lower = assetPath.ToLowerInvariant();
                if (lower.Contains("noise") || lower.Contains("stream") || lower.Contains("trail") || lower.Contains("band") || lower.Contains("_mid.png"))
                    importer.wrapMode = TextureWrapMode.Repeat;

                bool isEffect = assetPath.StartsWith("Assets/GameArt/Effects/");
                ApplyAndroidOverride(importer, isEffect ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4, isEffect ? 512 : 1024);
            }
        }

        private static void ApplyAndroidOverride(TextureImporter importer, TextureImporterFormat fmt, int maxSize)
        {
            var android = importer.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.format = fmt;
            android.maxTextureSize = maxSize;
            android.compressionQuality = 65;
            android.crunchedCompression = false;
            importer.SetPlatformTextureSettings(android);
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
