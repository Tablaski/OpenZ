// OpenZ (GPL-3.0). The Reveal RectMask2D clips the oversized triangle to the
// glass. This keeps the video free of texture derivative changes on a quad diagonal.
using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
    internal sealed class OzFieldFeed : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = GetPixelAdjustedRect();
            var uv = uvRect;
            var col = (Color32)color;
            mesh.AddVert(new Vector3(r.xMin, r.yMin), col, new Vector2(uv.xMin, uv.yMin));
            mesh.AddVert(new Vector3(r.xMin, r.yMin + 2f * r.height), col,
                new Vector2(uv.xMin, uv.yMin + 2f * uv.height));
            mesh.AddVert(new Vector3(r.xMin + 2f * r.width, r.yMin), col,
                new Vector2(uv.xMin + 2f * uv.width, uv.yMin));
            mesh.AddTriangle(0, 1, 2);
        }
    }
}
