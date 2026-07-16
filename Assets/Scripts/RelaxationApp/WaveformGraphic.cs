using UnityEngine;
using UnityEngine.UI;

namespace MiraiRelaxation
{
    /// <summary>
    /// UI element that draws a polyline (EEG signal) inside its RectTransform.
    /// Fed via SetSamples() every frame; expected values roughly in [-1, 1].
    /// </summary>
    public class WaveformGraphic : MaskableGraphic
    {
        float[] samples;
        public float thickness = 2f;
        public float verticalScale = 0.9f;

        public void SetSamples(float[] s)
        {
            samples = s;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (samples == null || samples.Length < 2) return;

            Rect r = GetPixelAdjustedRect();
            int n = samples.Length;
            float halfT = thickness * 0.5f;
            var vert = UIVertex.simpleVert;
            vert.color = color;

            for (int i = 0; i < n; i++)
            {
                float x = r.xMin + (i / (float)(n - 1)) * r.width;
                float y = r.center.y + Mathf.Clamp(samples[i], -1.2f, 1.2f) * r.height * 0.5f * verticalScale;
                vert.position = new Vector3(x, y - halfT);
                vh.AddVert(vert);
                vert.position = new Vector3(x, y + halfT);
                vh.AddVert(vert);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int b = i * 2;
                vh.AddTriangle(b, b + 1, b + 3);
                vh.AddTriangle(b, b + 3, b + 2);
            }
        }
    }
}
