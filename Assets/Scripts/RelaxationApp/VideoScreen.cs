using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace MiraiRelaxation
{
    /// <summary>
    /// Plays the environment videos using two alternating "decks" (VideoPlayer +
    /// RenderTexture). While one environment plays, the next one is prepared and
    /// primed (playing muted) on the idle deck, so switching is instant.
    ///
    /// IMPORTANT: each deck's RenderTexture is created once and assigned to the
    /// VideoPlayer BEFORE Prepare(). On Windows the render target is bound during
    /// Prepare — assigning it afterwards makes the player blit a single frame and
    /// then deliver nothing until the stream loops (static first pass).
    ///
    /// Projection: SessionConfig.Force360 → 360 skybox; otherwise auto-detect
    /// (aspect ~2:1 → skybox, else floating screen). Missing files show a
    /// colored placeholder so the demo always runs end to end.
    /// </summary>
    public class VideoScreen : MonoBehaviour
    {
        // Fixed deck RT size; the player scales any video into it.
        const int RtWidth = 3840, RtHeight = 2160;

        class Deck
        {
            public VideoPlayer player;
            public RenderTexture rt;
            public int env = -1;     // environment loaded/loading on this deck
            public bool ready;       // Prepare() completed
            public bool missing;     // file not found / failed

            // Stall watchdog state (see Update()).
            public long lastFrame = -1;
            public float stallTime;
            public float nextHealAt;
            public int heals;

            public void ResetWatchdog()
            {
                lastFrame = -1; stallTime = 0f; nextHealAt = 0f; heals = 0;
            }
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
            // skipOnDrop OFF: with it on, a 4K decoder that starts behind the
            // audio clock keeps DROPPING every frame trying to catch up — the
            // frame counter advances but nothing is blitted to the texture
            // until the loop resets both clocks (static first pass). These are
            // ambient videos; audio/video lip-sync does not matter here.
            d.player.skipOnDrop = false;
            // waitForFirstFrame stays OFF: with URL sources on Windows it can
            // hold back frame presentation while audio runs (static picture).
            // Priming makes it unnecessary — videos are already rolling when shown.
            d.player.waitForFirstFrame = false;
            d.player.renderMode = VideoRenderMode.RenderTexture;
            // Direct audio: the native player keeps audio and video locked from
            // the first frame. Routing through an AudioSource makes the audio
            // clock start immediately while 4K video is still warming up.
            d.player.audioOutputMode = VideoAudioOutputMode.Direct;
            d.player.controlledAudioTrackCount = 1;
            d.player.EnableAudioTrack(0, true);
            // RT created once and bound BEFORE any Prepare() — see class comment.
            d.rt = new RenderTexture(RtWidth, RtHeight, 0);
            d.rt.Create();
            d.player.targetTexture = d.rt;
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

        /// <summary>
        /// Stall watchdog: if a deck reports isPlaying but its frame counter is
        /// not advancing (Windows quirk where the pipeline presents nothing
        /// until the next seek — normally the loop point), force an in-place
        /// frame seek, which re-binds presentation immediately. This is the
        /// same mechanism that made stalled videos recover "on the second
        /// loop", applied within a fraction of a second instead.
        /// </summary>
        void Update()
        {
            for (int i = 0; i < 2; i++)
            {
                var d = decks[i];
                if (d == null || !d.ready || !d.player.isPlaying) continue;

                long f = d.player.frame;
                if (f != d.lastFrame)
                {
                    d.lastFrame = f;
                    d.stallTime = 0f;
                    continue;
                }

                d.stallTime += Time.deltaTime;
                if (d.stallTime > 0.35f && Time.time >= d.nextHealAt && d.heals < 4)
                {
                    d.heals++;
                    d.nextHealAt = Time.time + 1f;
                    d.stallTime = 0f;
                    Debug.LogWarning($"[VideoScreen] Deck {i} " +
                        $"({SessionConfig.VideoFiles[Mathf.Max(0, d.env)]}) stalled at frame {f} " +
                        $"while playing; forcing in-place seek (heal #{d.heals}).");
                    d.player.frame = f + 1; // seek: forces the pipeline to present again
                }
            }
        }

        void LoadDeck(Deck d, int env)
        {
            d.env = env;
            d.ready = false;
            d.missing = false;
            d.ResetWatchdog();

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
            d.player.Stop();
            d.player.url = path;
            d.player.Prepare();
        }

        void OnDeckPrepared(Deck d)
        {
            if (d.player.width <= 0 || d.player.height <= 0)
            {
                d.missing = true;
                if (playRequest == d.env) ShowPlaceholder(d.env);
                return;
            }
            d.ready = true;

            if (playRequest == d.env) { Show(d); return; }

            // Prime the decoder: keep playing muted (never pause — on Windows a
            // Pause/Play cycle stops frames reaching the RenderTexture until the
            // next loop). When this deck is shown, we just unmute: the video is
            // already rolling, so the switch is seamless.
            d.player.SetDirectAudioMute(0, true);
            d.player.Play();
            StartCoroutine(NudgeAfterStart(d));
        }

        /// <summary>
        /// Shortly after a deck starts playing, seek back to the beginning.
        /// This replicates the loop restart that empirically restores frame
        /// presentation on Windows (both clocks reset together), and it makes
        /// each environment start from its first seconds when shown.
        /// </summary>
        IEnumerator NudgeAfterStart(Deck d)
        {
            int env = d.env;
            yield return new WaitForSeconds(0.4f);
            if (d.env != env || !d.player.isPlaying) yield break;
            d.player.time = 0.0;
        }

        void Show(Deck d)
        {
            StopOthers(d);
            placeholderCanvas.gameObject.SetActive(false);

            // Unmute (the deck may have been playing silently while primed).
            d.player.SetDirectAudioMute(0, false);

            // Real video aspect (the deck RT is fixed-size; the player scales
            // into it, and flat mode un-stretches via the quad scale).
            float aspect = d.player.height > 0
                ? (float)d.player.width / d.player.height : 16f / 9f;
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

            if (!d.player.isPlaying)
            {
                // Not primed (direct show right after prepare): start playback
                // and apply the same clock-reset nudge as primed decks.
                d.player.Play();
                StartCoroutine(NudgeAfterStart(d));
            }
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
