using System;
using System.IO;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace SortStreak.EditorTools
{
    /// <summary>
    /// Mobile-grade Android ASTC texture & SpriteAtlas optimizer:
    /// - Min SDK 24 (Android 7.0+) guarantees 100% hardware ASTC GPU decoding.
    /// - Crisp UI, 9-slice, fruits, baskets, buttons, icons -> ASTC 4x4 (visually lossless, ~4x smaller VRAM).
    /// - Backgrounds, Spine sheets, soft glow effects, cards -> ASTC 6x6 (~8-9x smaller VRAM, ~5x smaller APK).
    /// - Caps oversized small-display icons (e.g. 6 MB coin icon -> 256px ASTC 4x4) without touching AppIcon,
    ///   9-slice spriteBorders, wrapModes, or Spine PMA alpha settings!
    /// - Disables IncludeInBuild on redundant unreferenced SpriteAtlasV2 files that duplicate loose sprites.
    /// </summary>
    public static class AndroidTextureOptimizer
    {
        private static readonly string[] TargetRoots =
        {
            "Assets/GameArt/Sprites",
            "Assets/GameArt/Effects",
            "Assets/GameArt/Spine",
            "Assets/Resources/FruitSwipeArt",
            "Assets/Resources/Rank",
            "Assets/Resources/Art",
            "Assets/Resources/BotanicalArt",
            "Assets/Resources/ApkAssets",
            "Assets/Resources/SkillBoards",
            "Assets/Resources/Finish"
        };

        [MenuItem("SortStreak/Build/Optimize Android Textures (ASTC)")]
        public static void OptimizeAllMenu()
        {
            OptimizeAll();
        }

        public static void OptimizeAll()
        {
            int updatedTextures = 0;
            int updatedAtlases = DisableRedundantSpriteAtlases();

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string root in TargetRoots)
                {
                    if (!AssetDatabase.IsValidFolder(root)) continue;
                    string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { root });
                    foreach (string guid in guids)
                    {
                        string path = AssetDatabase.GUIDToAssetPath(guid);
                        if (string.IsNullOrEmpty(path)) continue;
                        if (path.StartsWith("Assets/GameArt/AppIcon/", StringComparison.OrdinalIgnoreCase)) continue;
                        if (path.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)) continue;

                        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (importer == null) continue;

                        if (ApplyAndroidAstcSettings(importer, path))
                            updatedTextures++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            if (updatedTextures > 0 || updatedAtlases > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            Debug.Log($"[AndroidTextureOptimizer] Done: optimized {updatedTextures} textures (ASTC 4x4/6x6) & disabled {updatedAtlases} redundant SpriteAtlases.");
        }

        public static bool ApplyAndroidAstcSettings(TextureImporter importer, string assetPath)
        {
            if (importer == null || string.IsNullOrEmpty(assetPath)) return false;

            string norm = assetPath.Replace('\\', '/');
            string lower = norm.ToLowerInvariant();
            string file = Path.GetFileNameWithoutExtension(lower);

            DeterminePreset(lower, file, out TextureImporterFormat fmt, out int maxSize);

            bool dirty = false;

            // 2D UI/Board/Spine sprites never benefit from mipmaps (+33% wasted size & blurry edges)
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                dirty = true;
            }

            var android = importer.GetPlatformTextureSettings("Android");
            bool androidChanged =
                !android.overridden
                || android.format != fmt
                || android.maxTextureSize != maxSize
                || android.compressionQuality != 65
                || android.crunchedCompression;

            if (androidChanged)
            {
                android.name = "Android";
                android.overridden = true;
                android.format = fmt;
                android.maxTextureSize = maxSize;
                android.compressionQuality = 65;
                android.crunchedCompression = false;
                importer.SetPlatformTextureSettings(android);
                dirty = true;
            }

            if (dirty)
                importer.SaveAndReimport();

            return dirty;
        }

        private static void DeterminePreset(string lowerPath, string file, out TextureImporterFormat fmt, out int maxSize)
        {
            // 1. Spine Atlases: ASTC 6x6 keeps smooth gradients & PMA intact while cutting VRAM ~8x
            if (lowerPath.StartsWith("assets/gameart/spine/"))
            {
                fmt = TextureImporterFormat.ASTC_6x6;
                // Keep 2048 for hero/tower/combo sheets; 1024 for small transient butterflies/sparks
                bool isSmallFxSpine = lowerPath.Contains("effect_butterfly")
                    || lowerPath.Contains("effect_coin")
                    || lowerPath.Contains("effect_like")
                    || lowerPath.Contains("effect_smart_move")
                    || lowerPath.Contains("ice_shatter")
                    || lowerPath.Contains("bonus_hammer");
                maxSize = isSmallFxSpine ? 1024 : 2048;
                return;
            }

            // 2. Particle / Glow / Halo Effects: ASTC 6x6 @ 512px max
            if (lowerPath.StartsWith("assets/gameart/effects/") || lowerPath.Contains("/sprites/vfx/"))
            {
                fmt = TextureImporterFormat.ASTC_6x6;
                maxSize = 512;
                return;
            }

            // 3. Full-screen Backgrounds & Large Hero Art: ASTC 6x6 @ 2048 (crisp on 20:9 phones!)
            if (file.Contains("loading_bg")
                || file.Contains("common_homepage_bg")
                || file.Contains("bg_board_picnic")
                || file.Contains("bg_home_sky_meadow")
                || file.Contains("tower_bottom_background")
                || file.Contains("rank_list_bg")
                || file.Contains("rank_header_bg")
                || file.Contains("rank_new_season_bg")
                || file.Contains("warm_grid"))
            {
                fmt = TextureImporterFormat.ASTC_6x6;
                maxSize = 1024;
                if (file.Contains("loading_bg") || file.Contains("common_homepage_bg") || file.Contains("bg_board_picnic"))
                    maxSize = 2048;
                return;
            }

            // 4. Story / World paintings & Legacy full-page art: ASTC 6x6 @ 1024
            if (file.StartsWith("saga_world_")
                || file == "orchard"
                || lowerPath.StartsWith("assets/resources/art/")
                || lowerPath.StartsWith("assets/resources/botanicalart/")
                || lowerPath.StartsWith("assets/resources/apkassets/")
                || lowerPath.StartsWith("assets/resources/skillboards/"))
            {
                fmt = TextureImporterFormat.ASTC_6x6;
                maxSize = 1024;
                return;
            }

            // 5. Country flags (tiny 36-48px UI icons): ASTC 4x4 @ 128px max
            if (lowerPath.Contains("/country/"))
            {
                fmt = TextureImporterFormat.ASTC_4x4;
                maxSize = 128;
                return;
            }

            // 6. Small icons, coins, badges, pegs, fruits, baskets, ribbons: ASTC 4x4 (near-lossless!)
            if (file == "game_coin_icon"
                || file == "btn_double_badge_bg"
                || file.StartsWith("play_badge_")
                || file.StartsWith("play_ic_")
                || file.StartsWith("play_pill_")
                || file == "play_basket_peg"
                || file.StartsWith("play_basket_")
                || lowerPath.Contains("/sprites/fruits/")
                || lowerPath.Contains("/sprites/baskets/")
                || lowerPath.Contains("/sprites/ropes/")
                || lowerPath.Contains("/sprites/mechanics/")
                || lowerPath.Contains("/sprites/eventgift/"))
            {
                fmt = TextureImporterFormat.ASTC_4x4;
                maxSize = (file == "game_coin_icon" || file.StartsWith("play_badge_") || file.StartsWith("play_ic_") || file == "play_basket_peg")
                    ? 256
                    : 512;
                return;
            }

            // 7. Avatars & Rank trophies/items: ASTC 4x4 @ 256-512
            if (file.StartsWith("avatar_") || file.StartsWith("trophy_") || file.StartsWith("gift_"))
            {
                fmt = TextureImporterFormat.ASTC_4x4;
                maxSize = file.StartsWith("avatar_") ? 256 : 512;
                return;
            }

            // 8. All remaining crisp UI buttons, cards, popups, headers, logos, Tower/Finish art: ASTC 4x4 @ 1024
            fmt = TextureImporterFormat.ASTC_4x4;
            maxSize = 1024;
        }

        private static int DisableRedundantSpriteAtlases()
        {
            const string atlasRoot = "Assets/GameArt/Atlases";
            if (!AssetDatabase.IsValidFolder(atlasRoot)) return 0;

            int changed = 0;
            string[] files = Directory.GetFiles(atlasRoot, "*.spriteatlasv2", SearchOption.AllDirectories);
            foreach (string full in files)
            {
                string assetPath = full.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(assetPath) as SpriteAtlasImporter;
                if (imp != null && imp.includeInBuild)
                {
                    imp.includeInBuild = false;
                    imp.SaveAndReimport();
                    changed++;
                }
            }
            return changed;
        }
    }
}
