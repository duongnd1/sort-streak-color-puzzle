using System;
using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace SortStreak.Polish
{
    /// <summary>
    /// Unified Spine 4.2 spawn & playback helper for both world-space SkeletonAnimation
    /// and uGUI SkeletonGraphic, enforcing Canvas additionalShaderChannels automatically.
    /// </summary>
    public static class GodotSpineHelper
    {
        public static void EnsureCanvasSpineChannels(Canvas canvas)
        {
            if (canvas == null) return;
            var root = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
            root.additionalShaderChannels |=
                AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.TexCoord2 |
                AdditionalCanvasShaderChannels.Normal |
                AdditionalCanvasShaderChannels.Tangent;
        }

        public static SkeletonAnimation SpawnWorld(
            string spineKey,
            Transform parent,
            Vector3 localPosition,
            float scale = 1f,
            string animationName = null,
            bool loop = true,
            int sortingOrder = 50,
            string skinName = null,
            string queuedAnimName = null,
            bool queuedLoop = true,
            float timeScale = 1f,
            float mixDuration = 0f)
        {
            var reg = PolishMaterialRegistry.Instance;
            var sda = reg != null ? reg.GetSpine(spineKey) : null;
            return SpawnWorld(sda, parent, localPosition, scale, animationName, loop, sortingOrder, skinName, queuedAnimName, queuedLoop, timeScale, mixDuration);
        }

        public static SkeletonAnimation SpawnWorld(
            SkeletonDataAsset sda,
            Transform parent,
            Vector3 localPosition,
            float scale = 1f,
            string animationName = null,
            bool loop = true,
            int sortingOrder = 50,
            string skinName = null,
            string queuedAnimName = null,
            bool queuedLoop = true,
            float timeScale = 1f,
            float mixDuration = 0f)
        {
            if (sda == null) return null;
            var skelData = sda.GetSkeletonData(true);
            if (skelData == null) return null;

            var go = new GameObject("Spine_" + sda.name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = Vector3.one * scale;

            var anim = SkeletonAnimation.AddToGameObject(go, sda);
            if (anim == null)
            {
                UnityEngine.Object.Destroy(go);
                return null;
            }

            if (!string.IsNullOrEmpty(skinName) && skelData.FindSkin(skinName) != null)
            {
                anim.initialSkinName = skinName;
            }
            anim.Initialize(true);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = sortingOrder;

            ApplySkinSafe(anim.Skeleton, skelData, skinName);
            PlaySequence(anim.AnimationState, skelData, animationName, loop, queuedAnimName, queuedLoop, timeScale, mixDuration);
            anim.Update(0f);
            return anim;
        }

        public static SkeletonGraphic SpawnUI(
            string spineKey,
            Transform parent,
            Vector2 anchoredPosition,
            float scale = 1f,
            string animationName = null,
            bool loop = true,
            string skinName = null,
            string queuedAnimName = null,
            bool queuedLoop = true,
            float timeScale = 1f,
            float mixDuration = 0f)
        {
            var reg = PolishMaterialRegistry.Instance;
            var sda = reg != null ? reg.GetSpine(spineKey) : null;
            return SpawnUI(sda, parent, anchoredPosition, scale, animationName, loop, skinName, queuedAnimName, queuedLoop, timeScale, mixDuration);
        }

        public static SkeletonGraphic SpawnUI(
            SkeletonDataAsset sda,
            Transform parent,
            Vector2 anchoredPosition,
            float scale = 1f,
            string animationName = null,
            bool loop = true,
            string skinName = null,
            string queuedAnimName = null,
            bool queuedLoop = true,
            float timeScale = 1f,
            float mixDuration = 0f)
        {
            if (sda == null) return null;
            var skelData = sda.GetSkeletonData(true);
            if (skelData == null) return null;

            if (parent != null)
                EnsureCanvasSpineChannels(parent.GetComponentInParent<Canvas>());

            var go = new GameObject("SpineUI_" + sda.name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPosition;
            rt.localScale = Vector3.one * scale;

            var uiShader = Shader.Find("Spine/SkeletonGraphic");
            Material mat = uiShader != null ? new Material(uiShader) : null;
            // Respect Straight Alpha vs PMA from the imported Spine atlas primary material
            bool straightAlpha = false;
            if (sda.atlasAssets != null && sda.atlasAssets.Length > 0 && sda.atlasAssets[0] != null)
            {
                var primMat = sda.atlasAssets[0].PrimaryMaterial;
                if (primMat != null && primMat.IsKeywordEnabled("_STRAIGHT_ALPHA_INPUT"))
                    straightAlpha = true;
            }
            if (mat != null && straightAlpha)
            {
                mat.EnableKeyword("_STRAIGHT_ALPHA_INPUT");
                mat.SetFloat("_StraightAlphaInput", 1f);
            }

            var sg = SkeletonGraphic.AddSkeletonGraphicComponent(go, sda, mat);
            if (sg == null)
            {
                UnityEngine.Object.Destroy(go);
                return null;
            }

            sg.raycastTarget = false;
            sg.allowMultipleCanvasRenderers = true;
            if (!string.IsNullOrEmpty(skinName) && skelData.FindSkin(skinName) != null)
                sg.initialSkinName = skinName;

            sg.Initialize(true);

            ApplySkinSafe(sg.Skeleton, skelData, skinName);
            PlaySequence(sg.AnimationState, skelData, animationName, loop, queuedAnimName, queuedLoop, timeScale, mixDuration);
            sg.Update(0f);
            return sg;
        }

        public static void ReplayUI(
            SkeletonGraphic sg,
            string animationName,
            bool loop = false,
            string queuedAnimName = null,
            bool queuedLoop = true,
            string skinName = null,
            float timeScale = 1f)
        {
            if (sg == null || sg.AnimationState == null || sg.SkeletonData == null) return;
            sg.AnimationState.ClearTracks();
            if (sg.Skeleton != null)
            {
                ApplySkinSafe(sg.Skeleton, sg.SkeletonData, skinName);
                sg.Skeleton.SetToSetupPose();
            }
            PlaySequence(sg.AnimationState, sg.SkeletonData, animationName, loop, queuedAnimName, queuedLoop, timeScale, 0f);
            sg.Update(0f);
        }

        public static void ApplySkinSafe(Skeleton skeleton, SkeletonData skelData, string skinName)
        {
            if (skeleton == null || skelData == null || string.IsNullOrEmpty(skinName)) return;
            var skin = skelData.FindSkin(skinName);
            if (skin == null) return;
            skeleton.SetSkin(skin);
            skeleton.SetSlotsToSetupPose();
        }

        public static void PlaySequence(
            Spine.AnimationState state,
            SkeletonData skelData,
            string firstAnim,
            bool firstLoop,
            string queuedAnim = null,
            bool queuedLoop = true,
            float timeScale = 1f,
            float mixDuration = 0f)
        {
            if (state == null || skelData == null) return;
            state.TimeScale = Mathf.Max(0.01f, timeScale);
            string chosen = PickAnimationName(skelData, firstAnim);
            if (string.IsNullOrEmpty(chosen)) return;
            var entry = state.SetAnimation(0, chosen, firstLoop);
            if (entry != null) entry.MixDuration = 0f;

            if (!string.IsNullOrEmpty(queuedAnim))
            {
                string next = FindAnimationExactOrCaseInsensitive(skelData, queuedAnim);
                if (!string.IsNullOrEmpty(next))
                {
                    var qEntry = state.AddAnimation(0, next, queuedLoop, 0f);
                    if (qEntry != null && mixDuration > 0f)
                        qEntry.MixDuration = mixDuration;
                }
            }
        }

        public static string FindAnimationExactOrCaseInsensitive(SkeletonData skelData, string preferred)
        {
            if (skelData == null || skelData.Animations == null || string.IsNullOrEmpty(preferred))
                return null;
            if (skelData.FindAnimation(preferred) != null)
                return preferred;
            for (int i = 0; i < skelData.Animations.Count; i++)
            {
                string n = skelData.Animations.Items[i].Name;
                if (string.Equals(n, preferred, StringComparison.OrdinalIgnoreCase))
                    return n;
            }
            return null;
        }

        public static string PickAnimationName(SkeletonData skelData, string preferred)
        {
            if (skelData == null || skelData.Animations == null || skelData.Animations.Count == 0)
                return null;
            string exact = FindAnimationExactOrCaseInsensitive(skelData, preferred);
            if (!string.IsNullOrEmpty(exact))
                return exact;
            return skelData.Animations.Items[0].Name;
        }

        public static List<string> GetAnimationNames(SkeletonDataAsset sda)
        {
            var list = new List<string>();
            if (sda == null) return list;
            var data = sda.GetSkeletonData(true);
            if (data == null || data.Animations == null) return list;
            for (int i = 0; i < data.Animations.Count; i++)
                list.Add(data.Animations.Items[i].Name);
            return list;
        }
    }
}
