using UnityEngine;

namespace MiraiRelaxation
{
    /// <summary>
    /// Renders the 3D brain model (Resources/BrainModel.obj) with the EEG
    /// heatmap projected on top of it, into a RenderTexture shown in the
    /// operator console. The brain lives on an isolated layer far away from
    /// the scene, and a small camera slowly orbits it.
    /// Falls back to a sphere if the model asset is missing.
    /// </summary>
    public class Brain3DView : MonoBehaviour
    {
        public const int BrainLayer = 30;

        Camera cam;
        Vector3 center;
        float angle;

        public RenderTexture Init(BrainHeatmap heatmap)
        {
            var rt = new RenderTexture(512, 512, 16);

            var pivot = new GameObject("BrainView").transform;
            pivot.SetParent(transform, false);
            pivot.position = new Vector3(500f, -500f, 500f); // far from the demo scene

            var prefab = Resources.Load<GameObject>("BrainModel");
            GameObject inst;
            if (prefab != null)
            {
                inst = Instantiate(prefab, pivot);
            }
            else
            {
                Debug.LogWarning("[Brain3DView] Resources/BrainModel not found; using a sphere.");
                inst = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(inst.GetComponent<Collider>());
                inst.transform.SetParent(pivot, false);
            }

            // Normalize: max dimension = 1, centered on the pivot.
            var rends = inst.GetComponentsInChildren<Renderer>();
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            inst.transform.localScale *= 1f / maxDim;

            b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            inst.transform.position += pivot.position - b.center;

            // Heatmap material + isolated layer.
            var shader = Resources.Load<Shader>("BrainHeat");
            var mat = new Material(shader != null ? shader : Shader.Find("Diffuse"));
            if (shader != null)
            {
                mat.SetTexture("_HeatTex", heatmap.Texture);
            }
            foreach (var r in rends)
            {
                r.sharedMaterial = mat;
                r.gameObject.layer = BrainLayer;
            }
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = BrainLayer;

            // World bounds for the shader's top-down projection (the brain is
            // static — the camera orbits — so these stay valid).
            b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            center = b.center;
            mat.SetVector("_BoundsMin", b.min);
            mat.SetVector("_BoundsSize", b.size);

            // Orbiting camera.
            var camGo = new GameObject("BrainCamera");
            camGo.transform.SetParent(pivot, false);
            cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << BrainLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.085f, 0.115f, 0.155f, 1f);
            cam.targetTexture = rt;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 10f;
            cam.fieldOfView = 34f;

            return rt;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            angle += Time.deltaTime * 18f; // slow orbit
            var rot = Quaternion.Euler(24f, angle, 0f);
            cam.transform.position = center + rot * new Vector3(0f, 0f, -2.1f);
            cam.transform.LookAt(center);
        }
    }
}
