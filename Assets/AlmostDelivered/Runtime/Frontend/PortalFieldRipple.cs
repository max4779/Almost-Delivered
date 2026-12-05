using UnityEngine;
using UnityEngine.Rendering;

namespace AlmostDelivered.Frontend
{
    /// <summary>A lightweight, animated energy surface that opens from the center.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PortalFieldRipple : MonoBehaviour
    {
        private const int Columns = 24;
        private const int Rows = 28;
        private Mesh surface;
        private Vector3[] vertices;
        private Color32[] colors;
        private float opening;

        public float Opening => opening;

        private void Awake()
        {
            var count = (Columns + 1) * (Rows + 1);
            vertices = new Vector3[count];
            colors = new Color32[count];
            var uv = new Vector2[count];
            var triangles = new int[Columns * Rows * 12];
            for (var row = 0; row <= Rows; row++)
                for (var column = 0; column <= Columns; column++)
                    uv[row * (Columns + 1) + column] =
                        new Vector2(column / (float)Columns, row / (float)Rows);
            var cursor = 0;
            for (var row = 0; row < Rows; row++)
                for (var column = 0; column < Columns; column++)
                {
                    var a = row * (Columns + 1) + column;
                    var b = a + 1;
                    var c = a + Columns + 1;
                    var d = c + 1;
                    triangles[cursor++] = a; triangles[cursor++] = c; triangles[cursor++] = b;
                    triangles[cursor++] = b; triangles[cursor++] = c; triangles[cursor++] = d;
                    triangles[cursor++] = b; triangles[cursor++] = c; triangles[cursor++] = a;
                    triangles[cursor++] = d; triangles[cursor++] = c; triangles[cursor++] = b;
                }
            surface = new Mesh { name = "Portal energy ripples" };
            surface.MarkDynamic();
            surface.vertices = vertices;
            surface.uv = uv;
            surface.triangles = triangles;
            surface.bounds = new Bounds(Vector3.zero, new Vector3(1.4f, 1.4f, 1f));
            GetComponent<MeshFilter>().mesh = surface;
            var renderer = GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void OnEnable() => opening = 0f;

        private void Update()
        {
            if (surface == null) return;
            opening = Mathf.Min(1f, opening + Time.deltaTime * 2.5f);
            var time = Time.time;
            for (var row = 0; row <= Rows; row++)
                for (var column = 0; column <= Columns; column++)
                {
                    var index = row * (Columns + 1) + column;
                    var x = column / (float)Columns - .5f;
                    var y = row / (float)Rows - .5f;
                    var ripple = Mathf.Sin(y * 25f - time * 5.4f + x * 6f) * .055f +
                        Mathf.Sin(x * 28f + time * 3.3f) * .025f;
                    vertices[index] = new Vector3(x * (.72f + .28f * opening) + ripple,
                        y * opening, Mathf.Sin(y * 20f - time * 6.5f + x * 9f) * .22f);
                    var edge = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(x) * 1.8f), .65f);
                    var bands = .5f + .5f * Mathf.Sin(y * 32f - time * 6f + x * 8f);
                    var alpha = opening * edge * (.21f + .37f * bands);
                    colors[index] = new Color32((byte)(70 + 45 * bands),
                        (byte)(205 + 35 * bands), 255, (byte)(255 * alpha));
                }
            surface.vertices = vertices;
            surface.colors32 = colors;
        }

        private void OnDestroy()
        {
            if (surface != null) Destroy(surface);
        }
    }
}
