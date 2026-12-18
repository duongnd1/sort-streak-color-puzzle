using System;
using System.Collections.Generic;
using Spine.Unity;
using TMPro;
using UnityEngine;

namespace SortStreak.Polish
{
    [Serializable]
    public struct NamedShaderEntry
    {
        public string key;
        public Shader shader;
    }

    [Serializable]
    public struct NamedSpineEntry
    {
        public string key;
        public string folder;
        public SkeletonDataAsset skeletonData;
    }

    [Serializable]
    public struct NamedAudioEntry
    {
        public string key;
        public AudioClip clip;
    }

    [Serializable]
    public struct NamedSpriteEntry
    {
        public string key;
        public Sprite sprite;
    }

    [Serializable]
    public struct NamedTextureEntry
    {
        public string key;
        public Texture2D texture;
    }

    /// <summary>
    /// Central build-safe registry loaded from Resources/PolishRegistry.asset.
    /// Avoids Shader.Find() stripping on Android/iOS and provides O(1) lookup for
    /// all 17 HLSL Shaders, 51 Spine 4.2 rigs, 112 AudioClips, 7 TMP SDF Fonts, and key VFX/UI textures.
    /// </summary>
    [CreateAssetMenu(fileName = "PolishRegistry", menuName = "SortStreak/Polish Material Registry")]
    public sealed class PolishMaterialRegistry : ScriptableObject
    {
        public const string ResourcesPath = "PolishRegistry";

        [Header("TMP SDF Fonts")]
        public TMP_FontAsset primaryFont;
        public List<TMP_FontAsset> fallbackFonts = new List<TMP_FontAsset>();

        [Header("Built-in RP Custom Shaders (17)")]
        public List<NamedShaderEntry> shaders = new List<NamedShaderEntry>();

        [Header("Spine 4.2 SkeletonDataAssets (51)")]
        public List<NamedSpineEntry> spineAssets = new List<NamedSpineEntry>();

        [Header("Audio Clips (112)")]
        public List<NamedAudioEntry> audioClips = new List<NamedAudioEntry>();

        [Header("Key Sprites & VFX Textures")]
        public List<NamedSpriteEntry> sprites = new List<NamedSpriteEntry>();
        public List<NamedTextureEntry> textures = new List<NamedTextureEntry>();

        private Dictionary<string, Shader> _shaderMap;
        private Dictionary<string, SkeletonDataAsset> _spineMap;
        private Dictionary<string, AudioClip> _audioMap;
        private Dictionary<string, Sprite> _spriteMap;
        private Dictionary<string, Texture2D> _textureMap;

        private static PolishMaterialRegistry _cached;

        public static PolishMaterialRegistry Instance
        {
            get
            {
                if (_cached == null)
                {
                    _cached = Resources.Load<PolishMaterialRegistry>(ResourcesPath);
                    if (_cached != null)
                        _cached.EnsureMaps();
                }
                return _cached;
            }
        }

        public void EnsureMaps(bool forceRebuild = false)
        {
            if (_shaderMap != null && !forceRebuild) return;

            _shaderMap = new Dictionary<string, Shader>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in shaders)
                if (!string.IsNullOrEmpty(e.key) && e.shader != null)
                    _shaderMap[e.key] = e.shader;

            _spineMap = new Dictionary<string, SkeletonDataAsset>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in spineAssets)
            {
                if (e.skeletonData == null) continue;
                if (!string.IsNullOrEmpty(e.key)) _spineMap[e.key] = e.skeletonData;
                if (!string.IsNullOrEmpty(e.folder) && !_spineMap.ContainsKey(e.folder))
                    _spineMap[e.folder] = e.skeletonData;
            }

            _audioMap = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in audioClips)
                if (!string.IsNullOrEmpty(e.key) && e.clip != null)
                    _audioMap[e.key] = e.clip;

            _spriteMap = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in sprites)
                if (!string.IsNullOrEmpty(e.key) && e.sprite != null)
                    _spriteMap[e.key] = e.sprite;

            _textureMap = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in textures)
                if (!string.IsNullOrEmpty(e.key) && e.texture != null)
                    _textureMap[e.key] = e.texture;
        }

        public Shader GetShader(string key)
        {
            EnsureMaps();
            if (_shaderMap.TryGetValue(key, out var sh) && sh != null) return sh;
            return Shader.Find(key);
        }

        public Material CreateMaterial(string shaderKey)
        {
            var sh = GetShader(shaderKey);
            return sh != null ? new Material(sh) : null;
        }

        public SkeletonDataAsset GetSpine(string key)
        {
            EnsureMaps();
            if (_spineMap.TryGetValue(key, out var sda)) return sda;
            return null;
        }

        public AudioClip GetAudio(string key)
        {
            EnsureMaps();
            if (_audioMap.TryGetValue(key, out var clip)) return clip;
            return null;
        }

        public Sprite GetSprite(string key)
        {
            EnsureMaps();
            if (_spriteMap.TryGetValue(key, out var sp)) return sp;
            return null;
        }

        public Texture2D GetTexture(string key)
        {
            EnsureMaps();
            if (_textureMap.TryGetValue(key, out var tex)) return tex;
            return null;
        }
    }
}
