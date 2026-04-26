using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace ARMuseum.UI
{
    [ExcludeFromCodeCoverage] // Custom UI graphic — purely visual rendering code
    // Custom MaskableGraphic that draws a rounded rectangle with a downward-pointing arrow at the bottom
    // Attach this to the PreviewCard background object instead of a plain Image
    //
    // Inspector tips:
    //   radius          — corner roundness
    //   arrowWidth/Height — size of the arrow tip
    //   arrowOffset     — horizontal shift of the arrow (0 = centered)
    [RequireComponent(typeof(CanvasRenderer))]
    public class RoundedCardWithArrow : MaskableGraphic
    {
        [Header("Rounded corners")]
        [SerializeField] private float radius = 20f;
        [SerializeField, Range(2, 20)] private int cornerSegments = 8;

        [Header("Arrow")]
        [SerializeField] private float arrowWidth  = 30f;
        [SerializeField] private float arrowHeight = 20f;
        [Tooltip("Horizontal shift of the arrow — 0 means centered at the bottom")]
        [SerializeField] private float arrowOffset = 0f;

        // Unity calls this whenever the mesh needs to be rebuilt (resize, color change, etc.)
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect rect = GetPixelAdjustedRect();

            // the arrow sits below the card body, so push the body up by arrowHeight
            float bodyBottom = rect.yMin + arrowHeight;
            float bodyTop    = rect.yMax;
            float bodyLeft   = rect.xMin;
            float bodyRight  = rect.xMax;

            float bodyWidth  = bodyRight - bodyLeft;
            float bodyHeight = bodyTop - bodyBottom;

            // clamp radius so it never exceeds half of either dimension
            float r = Mathf.Min(radius, bodyWidth / 2f, bodyHeight / 2f);

            float totalWidth  = rect.width;
            float totalHeight = rect.height;

            List<Vector2> outerVerts = new List<Vector2>();

            // build the outline clockwise starting from the top-right corner
            AddCornerVerts(outerVerts, new Vector2(bodyRight - r, bodyTop    - r),   0f,  90f, r, cornerSegments);
            AddCornerVerts(outerVerts, new Vector2(bodyLeft  + r, bodyTop    - r),  90f, 180f, r, cornerSegments);
            AddCornerVerts(outerVerts, new Vector2(bodyLeft  + r, bodyBottom + r), 180f, 270f, r, cornerSegments);

            // bottom edge: left corner end → arrow left → arrow tip → arrow right → right corner start
            float arrowCenterX = (bodyLeft + bodyRight) / 2f + arrowOffset;
            float arrowLeftX   = Mathf.Max(arrowCenterX - arrowWidth / 2f, bodyLeft  + r);
            float arrowRightX  = Mathf.Min(arrowCenterX + arrowWidth / 2f, bodyRight - r);

            outerVerts.Add(new Vector2(arrowLeftX,   bodyBottom));
            outerVerts.Add(new Vector2(arrowCenterX, rect.yMin));   // arrow tip
            outerVerts.Add(new Vector2(arrowRightX,  bodyBottom));

            AddCornerVerts(outerVerts, new Vector2(bodyRight - r, bodyBottom + r), 270f, 360f, r, cornerSegments);

            // center point for the fan triangulation
            Vector2 center = new Vector2((bodyLeft + bodyRight) / 2f, (bodyBottom + bodyTop) / 2f);
            Vector2 centerUV = new Vector2(
                (center.x - rect.xMin) / totalWidth,
                (center.y - rect.yMin) / totalHeight
            );

            // vertex 0 = center
            vh.AddVert(new UIVertex { position = center, color = color, uv0 = centerUV });

            // vertices 1..N = outline
            for (int i = 0; i < outerVerts.Count; i++)
            {
                Vector2 pos = outerVerts[i];
                Vector2 uv  = new Vector2(
                    (pos.x - rect.xMin) / totalWidth,
                    (pos.y - rect.yMin) / totalHeight
                );
                vh.AddVert(new UIVertex { position = pos, color = color, uv0 = uv });
            }

            // fan-fill: connect center to each pair of adjacent outline verts
            int vertCount = outerVerts.Count;
            for (int i = 0; i < vertCount; i++)
            {
                int current = i + 1;
                int next    = (i + 1) % vertCount + 1;
                vh.AddTriangle(0, current, next);
            }
        }

        // generate arc vertices for one rounded corner, sweeping from startAngle to endAngle
        private void AddCornerVerts(List<Vector2> verts, Vector2 center, float startAngle, float endAngle, float r, int segments)
        {
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.Deg2Rad * Mathf.Lerp(startAngle, endAngle, (float)i / segments);
                verts.Add(new Vector2(center.x + Mathf.Cos(angle) * r, center.y + Mathf.Sin(angle) * r));
            }
        }

#if UNITY_EDITOR
        // mark the mesh dirty in the editor so Inspector tweaks preview instantly
        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
        }
#endif
    }
}
