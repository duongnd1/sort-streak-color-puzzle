using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spine.Unity;
using TMPro;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.U2D;

namespace SortStreak.EditorTools
{
    public static class Phase0ProjectSetup
    {
        private const string TmpEssentialPackagePath =
            "Packages/com.unity.textmeshpro/Package Resources/TMP Essential Resources.unitypackage";

        [MenuItem("SortStreak/Migration/Run Phase 0 Setup")]
        public static void RunSetup()
        {
            Debug.Log("[Phase0] Starting Phase 0 Project Setup...");

            // 1. Configure EditorSettings (SpriteAtlas V2 + 2D Default Mode)
            if (EditorSettings.spritePackerMode != SpritePackerMode.SpriteAtlasV2)
            {
                EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
                Debug.Log("[Phase0] Enabled EditorSettings.spritePackerMode = SpriteAtlasV2");
            }

            if (EditorSettings.defaultBehaviorMode != EditorBehaviorMode.Mode2D)
            {
                EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
                Debug.Log("[Phase0] Set EditorSettings.defaultBehaviorMode = Mode2D");
            }

            // 2. Import TMP Essential Resources if missing
            if (!File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
            {
                string fullPkg = Path.GetFullPath(TmpEssentialPackagePath);
                if (File.Exists(fullPkg))
                {
                    AssetDatabase.ImportPackage(fullPkg, false);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    Debug.Log("[Phase0] Imported TMP Essential Resources.");
                }
                else
                {
                    Debug.LogWarning("[Phase0] TMP Essential Resources package not found at: " + fullPkg);
                }
            }

            // 3. Create Dynamic SDF TMP Font Assets & Fallback Chain
            SetupTmpFonts();

            // 4. Create SpriteAtlas assets for GameArt
            SetupSpriteAtlases();

            // 5. Fix Spine Straight-Alpha vs PMA material mismatch (eliminates all SpineEditorUtilities warnings & fringes)
            FixSpineMaterialsPmaVsStraightAlpha();

            // 6. Audit Spine 4.2 imports & verify PMA/Straight Alpha
            AuditSpineAssets();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase0] Phase 0 Project Setup COMPLETE.");
        }

        private static void SetupTmpFonts()
        {
            const string outDir = "Assets/GameArt/Fonts/TMP";
            Directory.CreateDirectory(outDir);

            string[] fontFiles =
            {
                "Assets/GameArt/Fonts/BaggageGo-Bold.ttf",
                "Assets/GameArt/Fonts/NotoSans-Bold.ttf",
                "Assets/GameArt/Fonts/NotoSansSC-Bold-subset.ttf",
                "Assets/GameArt/Fonts/NotoSansThai-Bold.ttf",
                "Assets/GameArt/Fonts/NotoSansArabic-Bold.ttf",
                "Assets/GameArt/Fonts/NotoSansBengali-Bold.ttf",
                "Assets/GameArt/Fonts/NotoSansTamil-Bold.ttf"
            };

            var created = new List<TMP_FontAsset>();
            foreach (string path in fontFiles)
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>(path);
                if (font == null)
                {
                    Debug.LogWarning("[Phase0] Font not found: " + path);
                    continue;
                }

                string assetName = Path.GetFileNameWithoutExtension(path) + " SDF.asset";
                string assetPath = outDir + "/" + assetName;
                var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
                if (existing != null)
                {
                    created.Add(existing);
                    continue;
                }

                var tmpFont = TMP_FontAsset.CreateFontAsset(
                    font,
                    64,
                    6,
                    GlyphRenderMode.SDFAA,
                    1024,
                    1024,
                    AtlasPopulationMode.Dynamic,
                    true);

                if (tmpFont == null)
                {
                    Debug.LogWarning("[Phase0] Failed to create TMP_FontAsset for: " + path);
                    continue;
                }

                tmpFont.name = Path.GetFileNameWithoutExtension(path) + " SDF";
                AssetDatabase.CreateAsset(tmpFont, assetPath);

                if (tmpFont.atlasTexture != null)
                {
                    tmpFont.atlasTexture.name = tmpFont.name + " Atlas";
                    AssetDatabase.AddObjectToAsset(tmpFont.atlasTexture, tmpFont);
                }

                if (tmpFont.material != null)
                {
                    tmpFont.material.name = tmpFont.name + " Material";
                    AssetDatabase.AddObjectToAsset(tmpFont.material, tmpFont);
                }

                EditorUtility.SetDirty(tmpFont);
                created.Add(tmpFont);
                Debug.Log("[Phase0] Created Dynamic SDF FontAsset: " + assetPath);
            }

            if (created.Count > 0)
            {
                var primary = created[0];
                primary.fallbackFontAssetTable = created.Skip(1).ToList();
                EditorUtility.SetDirty(primary);

                // Register fallback chain in TMP_Settings if loaded
                var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
                if (settings != null)
                {
                    var so = new SerializedObject(settings);
                    var defFont = so.FindProperty("m_defaultFontAsset");
                    if (defFont != null) defFont.objectReferenceValue = primary;
                    var fallbacks = so.FindProperty("m_fallbackFontAssets");
                    if (fallbacks != null)
                    {
                        fallbacks.ClearArray();
                        for (int i = 1; i < created.Count; i++)
                        {
                            fallbacks.InsertArrayElementAtIndex(i - 1);
                            fallbacks.GetArrayElementAtIndex(i - 1).objectReferenceValue = created[i];
                        }
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(settings);
                    Debug.Log("[Phase0] Configured TMP_Settings default font = " + primary.name + " with " + (created.Count - 1) + " fallbacks.");
                }
            }
        }

        private static void SetupSpriteAtlases()
        {
            const string atlasDir = "Assets/GameArt/Atlases";
            Directory.CreateDirectory(atlasDir);

            CreateOrUpdateAtlas(atlasDir + "/Atlas_Effects.spriteatlasv2", new[] { "Assets/GameArt/Effects" });
            CreateOrUpdateAtlas(atlasDir + "/Atlas_JuiceSort.spriteatlasv2", new[] { "Assets/GameArt/Sprites/juice_sort" });
            CreateOrUpdateAtlas(atlasDir + "/Atlas_Finish.spriteatlasv2", new[] { "Assets/GameArt/Sprites/finish" });
            CreateOrUpdateAtlas(atlasDir + "/Atlas_RankMatch.spriteatlasv2", new[] { "Assets/GameArt/Sprites/rank_match" });
        }

        private static void CreateOrUpdateAtlas(string path, string[] folderPaths)
        {
            var packables = new List<UnityEngine.Object>();
            foreach (string folder in folderPaths)
            {
                var obj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(folder);
                if (obj != null) packables.Add(obj);
            }
            if (packables.Count == 0) return;

            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlasAsset>(path);
            if (atlas == null)
            {
                atlas = new SpriteAtlasAsset();
                atlas.Add(packables.ToArray());
                SpriteAtlasAsset.Save(atlas, path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

                var importer = AssetImporter.GetAtPath(path) as SpriteAtlasImporter;
                if (importer != null)
                {
                    importer.packingSettings = new SpriteAtlasPackingSettings
                    {
                        blockOffset = 1,
                        enableRotation = false,
                        enableTightPacking = false,
                        padding = 4
                    };
                    importer.textureSettings = new SpriteAtlasTextureSettings
                    {
                        readable = false,
                        generateMipMaps = false,
                        sRGB = true,
                        filterMode = FilterMode.Bilinear
                    };
                    importer.SaveAndReimport();
                }
                Debug.Log("[Phase0] Created SpriteAtlasV2: " + path);
            }
        }

        [MenuItem("SortStreak/Migration/Fix Spine Straight-Alpha & PMA Materials")]
        public static void FixSpineMaterialsPmaVsStraightAlpha()
        {
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/GameArt/Spine" });
            int fixedStraight = 0;
            int fixedPma = 0;
            int reimportedTex = 0;

            foreach (string guid in matGuids)
            {
                string matPath = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) continue;

                string folder = Path.GetDirectoryName(matPath);
                bool isPma = FolderHasPmaAtlas(folder);

                bool matChanged = false;
                if (mat.HasProperty("_StraightAlphaInput"))
                {
                    float desiredVal = isPma ? 0f : 1f;
                    if (!Mathf.Approximately(mat.GetFloat("_StraightAlphaInput"), desiredVal))
                    {
                        mat.SetFloat("_StraightAlphaInput", desiredVal);
                        matChanged = true;
                    }
                }

                if (isPma)
                {
                    if (mat.IsKeywordEnabled("_STRAIGHT_ALPHA_INPUT"))
                    {
                        mat.DisableKeyword("_STRAIGHT_ALPHA_INPUT");
                        matChanged = true;
                    }
                    fixedPma++;
                }
                else
                {
                    if (!mat.IsKeywordEnabled("_STRAIGHT_ALPHA_INPUT"))
                    {
                        mat.EnableKeyword("_STRAIGHT_ALPHA_INPUT");
                        matChanged = true;
                    }
                    fixedStraight++;
                }

                if (matChanged)
                    EditorUtility.SetDirty(mat);

                // Sync texture importer alphaIsTransparency to match the material strictly
                if (mat.HasProperty("_MainTex"))
                {
                    var tex = mat.GetTexture("_MainTex");
                    if (tex != null)
                    {
                        string texPath = AssetDatabase.GetAssetPath(tex);
                        var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
                        if (importer != null)
                        {
                            bool desiredAlpha = !isPma;
                            if (importer.alphaIsTransparency != desiredAlpha || importer.mipmapEnabled)
                            {
                                importer.alphaIsTransparency = desiredAlpha;
                                importer.mipmapEnabled = false;
                                importer.SaveAndReimport();
                                reimportedTex++;
                            }
                        }
                    }
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Phase0][SpineMatFix] Processed {matGuids.Length} Spine materials: StraightAlpha={fixedStraight}, PMA={fixedPma}, ReimportedTextures={reimportedTex}");
        }

        private static bool FolderHasPmaAtlas(string assetFolder)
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
                catch { }
            }
            return false;
        }

        private static void AuditSpineAssets()
        {
            string[] skelGuids = AssetDatabase.FindAssets("t:SkeletonDataAsset", new[] { "Assets/GameArt/Spine" });
            string[] atlasGuids = AssetDatabase.FindAssets("t:SpineAtlasAsset", new[] { "Assets/GameArt/Spine" });

            int validCount = 0;
            int brokenCount = 0;
            foreach (string guid in skelGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(path);
                if (data == null) { brokenCount++; continue; }
                try
                {
                    var skelData = data.GetSkeletonData(false);
                    if (skelData != null)
                    {
                        validCount++;
                    }
                    else
                    {
                        brokenCount++;
                        Debug.LogWarning("[Phase0][Spine] Null SkeletonData at: " + path);
                    }
                }
                catch (Exception ex)
                {
                    brokenCount++;
                    Debug.LogWarning("[Phase0][Spine] Exception loading " + path + ": " + ex.Message);
                }
            }

            Debug.Log($"[Phase0][SpineAudit] Atlases={atlasGuids.Length}, SkeletonDataAssets={skelGuids.Length}, Valid={validCount}, Broken={brokenCount}");
        }
    }
}
