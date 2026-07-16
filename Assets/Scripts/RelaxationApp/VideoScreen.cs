using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace MiraiRelaxation
{
    /// <summary>
    /// Plays the environment videos using two alternating "decks" (VideoPlayer +
    /// AudioSource + RenderTexture). While one environment plays, the next one is
    /// prepared on the idle deck, so switching is instant — this avoids the
    /// "audio starts but 4K video is frozen for a few seconds" decoder warm-up.
    ///
    /// Projection: SessionConfig.Force360 → 360 skybox; otherwise auto-detect
    /// (aspect ~2:1 → skybox, else floating screen). Missing files show a
    /// colored placeholder so the demo always runs end to end.
    /// </summary>
    public class VideoScreen : MonoBehaviour
    {
        class Deck
        {
            public VideoPlayer player;
            public RenderTexture rt;
            public int env = -1;     // environment loaded/loading on this deck
            public bool ready;       // Prepare() completed
            public bool missing;     // file not found / failed
        }

        readonly Deck[] decks = new Deck[2];
        int activeDeck = -1;
        int playRequest = -1;        // environment requested on screen right now

        Transform quad;              // floating 16:9 screen
        Material quadMaterial;
        Material skyboxMaterial;     // Skybox/Panoramic for 360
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
            quadMaterial = LoadRuntimeMaterial("VideoUnlit", "Unlit/Texture");
            quadGo.GetComponent<MeshRenderer>().material = quadMaterial;
            quadGo.SetActive(false);

            // --- 360 skybox ---
            skyboxMaterial = LoadRuntimeMaterial("VideoSkybox", "Skybox/Panoramic");
            skyboxMaterial.SetFloat("_Mapping", 1f);   // Latitude Longitude
            skyboxMaterial.SetFloat("_ImageType", 0f); // 360 degrees

            // --- Decks ---
            for (int i = 0; i < 2; i++) decks[i] = CreateDeck(i);

            // --- Placeholder label ---
            placeholderCanvas = UIFactory.CreateWorldCanvas("PlaceholderLabel", transform,
                new Vector3(0f, 1.6f, 4.4f), new Vector2(1200f, 400f), 0.004f);
            placeholderLabel = UIFactory.Label(placeholderCanvas.transform as RectTransform,
                0f, 0f, 1f, 1f, "", 90, Color.white, TextAnchor.MiddleCenter, bold: true);
            placeholderCanvas.gameObject.SetActive(false);
        }

        /// <summary>
        /// Loads a material from Resources (created by RuntimeMaterialCreator in
        /// the editor). Materials made only via Shader.Find() turn pink in builds
        /// because Unity strips shaders that no asset references.
        /// </summary>
        static Material LoadRuntimeMaterial(string resourceName, string shaderName)
        {
            var src = Resources.Load<Material>(resourceName);
            if (src != null) return new Material(src);
            Debug.LogWarning($"[VideoScreen] Resources/{resourceName}.mat not found; " +
                             "using Shader.Find fallback (may render pink in builds).");
            return new Material(Shader.Find(shaderName));
        }

        Deck CreateDeck(int i)
        {
            var go = new GameObject($"VideoDeck{i}");
            go.transform.SetParent(transform, false);
            var d = new Deck();
            d.player = go.AddComponent<VideoPlayer>();
            d.player.playOnAwake = false;
            d.player.isLooping = true;
            d.player.skipOnDrop = true;        // let video jump forward to stay in sync with audio
            d.player.waitForFirstFrame = true; // do not start audio before the first frame is out
            d.player.renderMode = VideoRenderMode.RenderTexture;
            // Direct audio: the native player keeps audio and video locked from
            // the first frame. Routing through an AudioSource makes the audio
            // clock start immediately while 4K video is still warming up.
            d.player.audioOutputMode = VideoAudioOutputMode.Direct;
            d.player.controlledAudioTrackCount = 1;
            d.player.EnableAudioTrack(0, true);
            d.player.prepareCompleted += _ => OnDeckPrepared(d);
            d.player.errorReceived += (_, msg) =>
            {
                Debug.LogWarning($"[VideoScreen] Video error on {SessionConfig.VideoFiles[Mathf.Max(0, d.env)]}: {msg}");
                d.missing = true;
                d.ready = false;
                if (playRequest == d.env) ShowPlaceholder(d.env);
            };
            return d;
        }

        /// <summary>Starts preparing an environment in the background (no visual change).</summary>
        public void PreloadEnvironment(int env)
        {
            if (env < 0 || env >= SessionConfig.VideoFiles.Length) return;
            foreach (var d in decks) if (d.env == env) return; // already loaded/loading
            var deck = PickIdleDeck();
            if (deck != null) LoadDeck(deck, env);
        }

        public void PlayEnvironment(int env)
        {
            playRequest = env;

            Deck target = null;
            foreach (var d in decks) if (d.env == env) target = d;
            if (target == null)
            {
                target = PickIdleDeck() ?? decks[0];
                LoadDeck(target, env);
            }

            if (target.missing) { StopOthers(null); ShowPlaceholder(env); return; }
            if (target.ready) Show(target);
            // Otherwise OnDeckPrepared() will call Show() when it finishes,
            // because playRequest matches this deck's environment.
        }

        public void ShowNeutral()
        {
            playRequest = -1;
            if (activeDeck >= 0)
            {
                var d = decks[activeDeck];
                d.player.Stop();
                d.env = -1; d.ready = false; d.missing = false;
                activeDeck = -1;
            }
            quad.gameObject.SetActive(false);
            placeholderCanvas.gameObject.SetActive(false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = NeutralBackground;
        }

        Deck PickIdleDeck()
        {
            for (int i = 0; i < 2; i++)
                if (i != activeDeck) return decks[i];
            return null;
        }

        void LoadDeck(Deck d, int env)
        {
            d.env = env;
            d.ready = false;
            d.missing = false;

            string path = Path.Combine(Application.streamingAssetsPath, "Videos",
                                       SessionConfig.VideoFiles[env]);
#if !UNITY_ANDROID || UNITY_EDITOR
            if (!File.Exists(path))
            {
                d.missing = true;
                if (playRequest == env) ShowPlaceholder(env);
                return;
            }
#endif
            d.player.frameReady -= PrimePause;
            d.player.sendFrameReadyEvents = false;
            d.player.Stop();
            d.player.url = path;
            d.player.Prepare();
        }

        void OnDeckPrepared(Deck d)
        {
            int w = (int)d.player.width, h = (int)d.player.height;
            if (w <= 0 || h <= 0)
            {
                d.missing = true;
                if (playRequest == d.env) ShowPlaceholder(d.env);
                return;
            }

            if (d.rt == null || d.rt.width != w || d.rt.height != h)
            {
                if (d.rt != null) d.rt.Release();
                d.rt = new RenderTexture(w, h, 0);
                d.rt.Create();
            }
            d.player.targetTexture = d.rt;
            d.ready = true;

            if (playRequest == d.env) { Show(d); return; }

            // Prime the decoder: play muted until the first frame is decoded,
            // then pause. When this deck is shown later, playback resumes with
            // a frame already on screen (no black/frozen start).
            d.player.SetDirectAudioMute(0, true);
            d.player.sendFrameReadyEvents = true;
            d.player.frameReady += PrimePause;
            d.player.Play();
        }

        static void PrimePause(VideoPlayer vp, long frame)
        {
            vp.frameReady -= PrimePause;
            vp.sendFrameReadyEvents = false;
            vp.Pause();
        }

        void Show(Deck d)
        {
            StopOthers(d);
            placeholderCanvas.gameObject.SetActive(false);

            // Cancel any pending priming state and restore audio.
            d.player.frameReady -= PrimePause;
            d.player.sendFrameReadyEvents = false;
            d.player.SetDirectAudioMute(0, false);

            float aspect = (float)d.rt.width / d.rt.height;
            if (SessionConfig.Force360 || aspect > 1.85f) // 360 equirectangular
            {
                quad.gameObject.SetActive(false);
                skyboxMaterial.mainTexture = d.rt;
                RenderSettings.skybox = skyboxMaterial;
                cam.clearFlags = CameraClearFlags.Skybox;
            }
            else // floating screen
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = NeutralBackground;
                quadMaterial.mainTexture = d.rt;
                float width = 6.4f;
                quad.localScale = new Vector3(width, width / aspect, 1f);
                quad.gameObject.SetActive(true);
            }

            d.player.Play(); // resumes instantly if the deck was primed-paused
            activeDeck = System.Array.IndexOf(decks, d);
            playRequest = -1;
        }

        void StopOthers(Deck except)
        {
            for (int i = 0; i < 2; i++)
            {
                var d = decks[i];
                if (d == except) continue;
                if (i == activeDeck || d.player.isPlaying)
                {
                    d.player.frameReady -= PrimePause;
                    d.player.sendFrameReadyEvents = false;
                    d.player.Stop();
                    d.env = -1; d.ready = false; d.missing = false;
                }
            }
            if (except == null) activeDeck = -1;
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
            playRequest = -1;
        }
    }
}
