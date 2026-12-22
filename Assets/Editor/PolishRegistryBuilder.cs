using System.Collections.Generic;
using System.IO;
using System.Linq;
using SortStreak.Polish;
using Spine.Unity;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace SortStreak.EditorTools
{
    public static class PolishRegistryBuilder
    {
        private const string AssetPath = "Assets/Resources/PolishRegistry.asset";

        [MenuItem("SortStreak/Migration/Rebuild Polish Material Registry")]
        public static void RebuildRegistry()
        {
            Directory.CreateDirectory("Assets/Resources");
            var reg = AssetDatabase.LoadAssetAtPath<PolishMaterialRegistry>(AssetPath);
            if (reg == null)
            {
                reg = ScriptableObject.CreateInstance<PolishMaterialRegistry>();
                AssetDatabase.CreateAsset(reg, AssetPath);
            }

            // 1. TMP SDF Fonts
            reg.primaryFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/GameArt/Fonts/TMP/BaggageGo-Bold SDF.asset");
            reg.fallbackFonts.Clear();
            string[] fontGuids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets/GameArt/Fonts/TMP" });
            foreach (string guid in fontGuids)
            {
                var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (fa != null && fa != reg.primaryFont)
                    reg.fallbackFonts.Add(fa);
            }

            // 2. All 17 Custom Built-in RP Shaders
            reg.shaders.Clear();
            string[] shaderGuids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Shaders/SortStreak" });
            foreach (string guid in shaderGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (sh != null)
                {
                    reg.shaders.Add(new NamedShaderEntry { key = sh.name, shader = sh });
                    reg.shaders.Add(new NamedShaderEntry { key = Path.GetFileNameWithoutExtension(path), shader = sh });
                }
            }

            // 3. All 51 Spine 4.2 SkeletonDataAssets
            reg.spineAssets.Clear();
            string[] spineGuids = AssetDatabase.FindAssets("t:SkeletonDataAsset", new[] { "Assets/GameArt/Spine" });
            foreach (string guid in spineGuids.OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sda = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(path);
                if (sda == null) continue;
                string rel = path.Substring("Assets/GameArt/Spine/".Length);
                string topFolder = rel.Split('/')[0];
                string stem = Path.GetFileNameWithoutExtension(path).Replace("_SkeletonData", "");
                string key = rel.Replace("_SkeletonData.asset", "");
                reg.spineAssets.Add(new NamedSpineEntry
                {
                    key = key,
                    folder = topFolder,
                    skeletonData = sda
                });
                if (!string.Equals(key, stem))
                {
                    reg.spineAssets.Add(new NamedSpineEntry
                    {
                        key = stem,
                        folder = topFolder,
                        skeletonData = sda
                    });
                }
            }

            // 4. Optimize AudioImporters (Vorbis mobile compression) & index all 112 AudioClips
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            OptimizeAudioFolder("Assets/GameArt/Audio");
            OptimizeAudioFolder("Assets/Resources/Rank");

            reg.audioClips.Clear();
            string[] audioGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/GameArt/Audio" });
            foreach (string guid in audioGuids.OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                reg.audioClips.Add(new NamedAudioEntry
                {
                    key = Path.GetFileNameWithoutExtension(path),
                    clip = clip
                });
            }

            // 5. All GameArt Sprites & Effects Textures (indexed by relative path without ext & by filename)
            reg.sprites.Clear();
            reg.textures.Clear();
            var seenSpriteNames = new HashSet<string>();
            var seenTexNames = new HashSet<string>();

            string[] spriteRoots = { "Assets/GameArt/Sprites", "Assets/GameArt/Effects" };
            foreach (string root in spriteRoots)
            {
                string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { root });
                foreach (string guid in texGuids.OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    string relNoExt = path.Substring("Assets/GameArt/".Length);
                    int dot = relNoExt.LastIndexOf('.');
                    if (dot >= 0) relNoExt = relNoExt.Substring(0, dot);
                    string shortName = Path.GetFileNameWithoutExtension(path);

                    var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (sp != null)
                    {
                        reg.sprites.Add(new NamedSpriteEntry { key = relNoExt, sprite = sp });
                        if (seenSpriteNames.Add(shortName))
                            reg.sprites.Add(new NamedSpriteEntry { key = shortName, sprite = sp });
                    }

                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (tex != null)
                    {
                        reg.textures.Add(new NamedTextureEntry { key = relNoExt, texture = tex });
                        if (seenTexNames.Add(shortName))
                            reg.textures.Add(new NamedTextureEntry { key = shortName, texture = tex });
                    }
                }
            }

            EditorUtility.SetDirty(reg);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PolishRegistry] Rebuilt cleanly: Shaders={reg.shaders.Count / 2}, SpineEntries={spineGuids.Length}, AudioClips={reg.audioClips.Count}, Sprites={reg.sprites.Count}, Textures={reg.textures.Count}, PrimaryFont={(reg.primaryFont != null ? reg.primaryFont.name : "NULL")}");
        }

        private static void OptimizeAudioFolder(string rootFolder)
        {
            if (!AssetDatabase.IsValidFolder(rootFolder)) return;
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { rootFolder });
            int updated = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;
                bool isBgm = path.Replace('\\', '/').Contains("/music/")
                    || Path.GetFileNameWithoutExtension(path).StartsWith("bgm");

                bool dirty = false;
                var settings = importer.defaultSampleSettings;
                var desiredLoad = isBgm ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                var desiredFmt = AudioCompressionFormat.Vorbis;
                float desiredQuality = isBgm ? 0.60f : 0.70f;

                if (settings.loadType != desiredLoad) { settings.loadType = desiredLoad; dirty = true; }
                if (settings.compressionFormat != desiredFmt) { settings.compressionFormat = desiredFmt; dirty = true; }
                if (Mathf.Abs(settings.quality - desiredQuality) > 0.02f) { settings.quality = desiredQuality; dirty = true; }
                if (settings.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate)
                {
                    settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                    dirty = true;
                }
                if (importer.loadInBackground != isBgm) { importer.loadInBackground = isBgm; dirty = true; }

                if (dirty)
                {
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                    updated++;
                }
            }
            if (updated > 0)
                Debug.Log($"[PolishRegistry] Optimized {updated} AudioImporters in {rootFolder} (Vorbis mobile preset).");
        }
    }
}
