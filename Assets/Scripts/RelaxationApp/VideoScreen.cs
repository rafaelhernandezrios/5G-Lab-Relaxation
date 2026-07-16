using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace MiraiRelaxation
{
    /// <summary>
    /// Plays the environment videos. Projection mode:
    ///  - SessionConfig.Force360 = true  → always 360 equirectangular (skybox).
    ///  - otherwise auto-detect: aspect ~2:1 → 360 skybox, else floating screen.
    /// If a file is missing, shows a colored placeholder with the environment
    /// name so the full demo still runs end to end.
    /// </summary>
    public class VideoScreen : MonoBehaviour
    {
        VideoPlayer player;
        AudioSource audioSource;
        RenderTexture rt;

        Transform quad;                 // floating 16:9 screen
        Material quadMaterial;
        Material skyboxMaterial;        // Skybox/Panoramic for 360
        Camera cam;
        UnityEngine.UI.Text placeholderLabel;
        Canvas placeholderCanvas;

        static readonly Color NeutralBackground = new Color(0.02f, 0.03f, 0.06f);

        public void Init(Camera mainCamera)
        {
            cam = mainCamera;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = NeutralBackground;

            // --- Floating screen ---
            var quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadGo.name = "VideoQuad";
            Destroy(quadGo.GetComponent<Collider>());
            quad = quadGo.transform;
            quad.SetParent(transform, false);
            quad.localPosition = new Vector3(0f, 1.6f, 4.5f);
            quad.localScale = new Vector3(6.4f, 3.6f, 1f);
            quadMaterial = new Material(Shader.Find("Unlit/Texture"));
            quadGo.GetComponent<MeshRenderer>().material = quadMaterial;
            quadGo.SetActive(false);

            // --- 360 skybox ---
            skyboxMaterial = new Material(Shader.Find("Skybox/Panoramic"));
            skyboxMaterial.SetFloat("_Mapping", 1f);   // Latitude Longitude
            skyboxMaterial.SetFloat("_ImageType", 0f); // 360 degrees

            // --- VideoPlayer + audio ---
            var vpGo = new GameObject("VideoPlayer");
            vpGo.transform.SetParent(transform, false);
            player = vpGo.AddComponent<VideoPlayer>();
            audioSource = vpGo.AddComponent<AudioSource>();
            player.playOnAwake = false;
            player.isLooping = true;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, audioSource);
            player.prepareCompleted += OnPrepared;
            player.errorReceived += (vp, msg) =>
            {
                Debug.LogWarning($"[VideoScreen] Video error: {msg}. Showing placeholder.");
                ShowPlaceholder(pendingEnv);
            };

            // --- Placeholder label (world-space canvas over the screen) ---
            placeholderCanvas = UIFactory.CreateWorldCanvas("PlaceholderLabel", transform,
                new Vector3(0f, 1.6f, 4.4f), new Vector2(1200f, 400f), 0.004f);
            placeholderLabel = UIFactory.Label(placeholderCanvas.transform as RectTransform,
                0f, 0f, 1f, 1f, "", 90, Color.white, TextAnchor.MiddleCenter, bold: true);
            placeholderCanvas.gameObject.SetActive(false);
        }

        int pendingEnv;

        public void PlayEnvironment(int env)
        {
            StopAllPlayback();
            pendingEnv = env;

            string path = Path.Combine(Application.streamingAssetsPath, "Videos",
                                       SessionConfig.VideoFiles[env]);

#if !UNITY_ANDROID || UNITY_EDITOR
            if (!File.Exists(path))
            {
                ShowPlaceholder(env);
                return;
            }
#endif
            player.url = path;
            player.Prepare();
        }

        void OnPrepared(VideoPlayer vp)
        {
            int w = (int)vp.width, h = (int)vp.height;
            if (w <= 0 || h <= 0) { ShowPlaceholder(pendingEnv); return; }

            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) rt.Release();
                rt = new RenderTexture(w, h, 0);
                rt.Create();
            }
            vp.targetTexture = rt;

            float aspect = (float)w / h;
            placeholderCanvas.gameObject.SetActive(false);

            if (SessionConfig.Force360 || aspect > 1.85f) // 360 equirectangular
            {
                quad.gameObject.SetActive(false);
                skyboxMaterial.mainTexture = rt;
                RenderSettings.skybox = skyboxMaterial;
                cam.clearFlags = CameraClearFlags.Skybox;
            }
            else // floating screen
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = NeutralBackground;
                quadMaterial.mainTexture = rt;
                float width = 6.4f;
                quad.localScale = new Vector3(width, width / aspect, 1f);
                quad.gameObject.SetActive(true);
            }
            vp.Play();
        }

        void ShowPlaceholder(int env)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SessionConfig.EnvironmentColors[env] * 0.55f;
            quadMaterial.mainTexture = null;
            quad.gameObject.SetActive(false);
            placeholderLabel.text = $"{SessionConfig.EnvironmentLabel(env)}\n" +
                $"<size=40>(video not found: StreamingAssets/Videos/{SessionConfig.VideoFiles[env]})</size>";
            placeholderCanvas.gameObject.SetActive(true);
        }

        public void ShowNeutral()
        {
            StopAllPlayback();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = NeutralBackground;
        }

        void StopAllPlayback()
        {
            if (player != null && (player.isPlaying || player.isPrepared)) player.Stop();
            quad.gameObject.SetActive(false);
            placeholderCanvas.gameObject.SetActive(false);
        }
    }
}
