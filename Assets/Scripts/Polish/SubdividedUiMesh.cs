using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    /// <summary>
    /// Subdivides a single-quad uGUI Graphic (such as ClothBanner using SortStreak/BannerClothWave)
    /// into a horizontal grid so vertex-shader cloth unfolding and wave ripples match Godot 1:1.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SubdividedUiMesh : BaseMeshEffect
    {
        [Range(2, 48)] public int horizontalSegments = 24;
        [Range(1, 8)] public int verticalSegments = 2;

        private readonly List<UIVertex> _src = new List<UIVertex>(6);
        private readonly List<UIVertex> _out = new List<UIVertex>(256);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount < 4) return;

            _src.Clear();
            vh.GetUIVertexStream(_src);
            if (_src.Count < 6) return;

            // Only subdivide a single quad (6 triangle vertices); leave Sliced/Tiled meshes intact.
            if (_src.Count > 6) return;

            // Standard uGUI quad triangle stream order: BL(0), TL(1), TR(2), TR(3), BR(4), BL(5)
            UIVertex bl = _src[0];
            UIVertex tl = _src[1];
            UIVertex tr = _src[2];
            UIVertex br = _src[4];

            int cols = Mathf.Clamp(horizontalSegments, 2, 48);
            int rows = Mathf.Clamp(verticalSegments, 1, 8);

            _out.Clear();
            vh.Clear();

            for (int y = 0; y <= rows; y++)
            {
                float fy = (float)y / rows;
                UIVertex left = LerpVertex(bl, tl, fy);
                UIVertex right = LerpVertex(br, tr, fy);
                for (int x = 0; x <= cols; x++)
                {
                    float fx = (float)x / cols;
                    vh.AddVert(LerpVertex(left, right, fx));
                }
            }

            int stride = cols + 1;
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                {
                    int i0 = y * stride + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    vh.AddTriangle(i0, i2, i3);
                    vh.AddTriangle(i0, i3, i1);
                }
            }
        }

        private static UIVertex LerpVertex(UIVertex a, UIVertex b, float t)
        {
            UIVertex v = a;
            v.position = Vector3.LerpUnclamped(a.position, b.position, t);
            v.normal = Vector3.LerpUnclamped(a.normal, b.normal, t);
            v.tangent = Vector4.LerpUnclamped(a.tangent, b.tangent, t);
            v.color = Color32.LerpUnclamped(a.color, b.color, t);
            v.uv0 = Vector4.LerpUnclamped(a.uv0, b.uv0, t);
            v.uv1 = Vector4.LerpUnclamped(a.uv1, b.uv1, t);
            return v;
        }
    }
}
