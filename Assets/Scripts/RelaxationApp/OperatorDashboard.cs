using UnityEngine;
using UnityEngine.UI;

namespace MiraiRelaxation
{
    /// <summary>
    /// Operator console (Screen Space Overlay canvas: drawn only on the desktop
    /// window, never inside the headset). Shows the user's POV, the 8 EEG
    /// channels, the brain heatmap, the Relaxation Index and live scores.
    ///
    /// Branding: drop the institute logo as Assets/Resources/MiraiLogo.png
    /// (transparent background recommended) and it appears in the header;
    /// otherwise a styled text mark is used.
    ///
    /// Press O to show/hide. PC/Editor builds only.
    /// </summary>
    public class OperatorDashboard : MonoBehaviour
    {
        SessionManager session;
        EEGSimulator eeg;
        Camera userCam, povCam;

        Canvas canvas;
        Text statusText, indexText, phaseText;
        Image indexFill, liveDot, progressFill;
        RectTransform indexTextRt;
        readonly WaveformGraphic[] channelWaves = new WaveformGraphic[EEGSimulator.Channels];
        readonly float[] window = new float[300];
        Text[] scoreValues;
        Image[] scoreFills;
        float dispIndex = 50f;
        readonly float[] dispMeans = new float[5];

        static readonly Color Bg      = new Color(0.045f, 0.06f, 0.09f, 0.99f);
        static readonly Color PanelBg = new Color(0.085f, 0.115f, 0.155f, 1f);
        static readonly Color Accent  = new Color(0.30f, 0.85f, 0.75f);
        static readonly Color Warm    = new Color(0.95f, 0.60f, 0.25f);
        static readonly Color TextDim = new Color(1f, 1f, 1f, 0.55f);

        public void Init(Camera userCamera, SessionManager sessionManager, EEGSimulator eegSim)
        {
            session = sessionManager;
            eeg = eegSim;
            userCam = userCamera;

            // --- POV camera: mirrors the user's view into a RenderTexture ---
            var povRt = new RenderTexture(1280, 720, 16);
            var povGo = new GameObject("POVCamera");
            povGo.transform.SetParent(userCamera.transform, false);
            povCam = povGo.AddComponent<Camera>();
            povCam.CopyFrom(userCamera);
            povCam.stereoTargetEye = StereoTargetEyeMask.None;
            povCam.fieldOfView = 80f;
            povCam.targetTexture = povRt;
            povCam.depth = -10;

            // --- Canvas ---
            canvas = UIFactory.CreateOverlayCanvas("OperatorDashboard");
            var root = canvas.transform as RectTransform;
            UIFactory.Panel(root, 0f, 0f, 1f, 1f, Bg);

            BuildHeader(root);

            // --- Left column: POV + progress + status ---
            UIFactory.Label(root, 0.02f, 0.885f, 0.48f, 0.92f,
                "USER VIEW · ユーザー視点", 18, TextDim, TextAnchor.MiddleLeft, bold: true);
            var povPanel = UIFactory.Panel(root, 0.02f, 0.40f, 0.48f, 0.885f, PanelBg);
            var povImg = UIFactory.Raw(povPanel, 0f, 0f, 1f, 1f, padding: 4f);
            povImg.texture = povRt;

            var progressBg = UIFactory.Panel(root, 0.02f, 0.385f, 0.48f, 0.397f, new Color(1f, 1f, 1f, 0.10f));
            progressFill = UIFactory.Bar(progressBg, 0f, 0f, 0f, 1f, Accent);
            statusText = UIFactory.Label(root, 0.02f, 0.34f, 0.48f, 0.383f,
                "", 20, Color.white, TextAnchor.MiddleLeft);

            // Large relaxation index
            var idxPanel = UIFactory.Panel(root, 0.02f, 0.05f, 0.23f, 0.32f, PanelBg);
            UIFactory.Label(idxPanel, 0f, 0.74f, 1f, 0.98f,
                "RELAXATION INDEX\nリラックス指数", 15, TextDim, TextAnchor.MiddleCenter, bold: true);
            indexText = UIFactory.Label(idxPanel, 0f, 0.22f, 1f, 0.72f,
                "50", 68, Accent, TextAnchor.MiddleCenter, bold: true);
            indexTextRt = indexText.rectTransform;
            var idxBarBg = UIFactory.Panel(idxPanel, 0.08f, 0.08f, 0.92f, 0.18f, new Color(1f, 1f, 1f, 0.1f));
            indexFill = UIFactory.Bar(idxBarBg, 0f, 0f, 0.5f, 1f, Accent);

            // Per-environment scores
            var scorePanel = UIFactory.Panel(root, 0.25f, 0.05f, 0.48f, 0.32f, PanelBg);
            UIFactory.Label(scorePanel, 0.05f, 0.86f, 1f, 0.99f,
                "AVERAGE PER ENVIRONMENT · 環境別平均", 16, TextDim, TextAnchor.MiddleLeft, bold: true);
            int envs = SessionConfig.EnvironmentNames.Length;
            scoreValues = new Text[envs];
            scoreFills = new Image[envs];
            for (int i = 0; i < envs; i++)
            {
                float top = 0.84f - i * 0.16f;
                var row = UIFactory.Panel(scorePanel, 0.03f, top - 0.14f, 0.97f, top, new Color(0f, 0f, 0f, 0f));
                UIFactory.Label(row, 0f, 0f, 0.40f, 1f,
                    SessionConfig.EnvironmentLabel(i), 16, Color.white, TextAnchor.MiddleLeft);
                var barBg = UIFactory.Panel(row, 0.42f, 0.25f, 0.84f, 0.75f, new Color(1f, 1f, 1f, 0.1f));
                scoreFills[i] = UIFactory.Bar(barBg, 0f, 0f, 0f, 1f, Accent * 0.9f);
                scoreValues[i] = UIFactory.Label(row, 0.86f, 0f, 1f, 1f,
                    "—", 18, Color.white, TextAnchor.MiddleRight, bold: true);
            }

            // --- Right column: EEG channels ---
            UIFactory.Label(root, 0.52f, 0.885f, 0.98f, 0.92f,
                "EEG SIGNALS · 脳波 5 CHANNELS · FRONTAL (AURA)", 18, TextDim, TextAnchor.MiddleLeft, bold: true);
            var chPanel = UIFactory.Panel(root, 0.52f, 0.40f, 0.98f, 0.885f, PanelBg);
            for (int c = 0; c < EEGSimulator.Channels; c++)
            {
                float top = 1f - c * (1f / EEGSimulator.Channels);
                float bottom = top - 1f / EEGSimulator.Channels;
                UIFactory.Label(chPanel, 0.01f, bottom, 0.08f, top,
                    SessionConfig.ChannelNames[c], 16, TextDim, TextAnchor.MiddleCenter, bold: true);
                channelWaves[c] = UIFactory.Waveform(chPanel, 0.09f, bottom + 0.008f, 0.99f, top - 0.008f,
                    Color.Lerp(Accent, new Color(0.5f, 0.7f, 1f), c / 7f));
                channelWaves[c].thickness = 1.6f;
            }

            // --- 3D brain with projected heatmap ---
            var heatPanel = UIFactory.Panel(root, 0.52f, 0.05f, 0.75f, 0.375f, PanelBg);
            UIFactory.Label(heatPanel, 0.05f, 0.86f, 1f, 0.99f,
                "BRAIN ACTIVITY (α) · 脳活動", 16, TextDim, TextAnchor.MiddleLeft, bold: true);
            var heat = gameObject.AddComponent<BrainHeatmap>();
            heat.Init(eeg);
            var brainView = gameObject.AddComponent<Brain3DView>();
            var brainRt = brainView.Init(heat);
            var brainImg = UIFactory.Raw(heatPanel, 0.10f, 0.03f, 0.90f, 0.85f);
            brainImg.texture = brainRt;

            // Keep the brain view out of the user's cameras.
            userCam.cullingMask &= ~(1 << Brain3DView.BrainLayer);
            povCam.cullingMask &= ~(1 << Brain3DView.BrainLayer);

            // Legend + controls
            var legendPanel = UIFactory.Panel(root, 0.77f, 0.05f, 0.98f, 0.375f, PanelBg);
            UIFactory.Label(legendPanel, 0.08f, 0.82f, 1f, 0.96f,
                "LEGEND · 凡例", 17, TextDim, TextAnchor.MiddleLeft, bold: true);
            UIFactory.Label(legendPanel, 0.08f, 0.40f, 0.95f, 0.82f,
                "Blue → low α · 低\nGreen → medium · 中\nRed → high (relaxed) · 高\n" +
                "Frontal montage · 前頭部: Fp1 Fp2 F7 F8 Fz\nSimulated data (demo) · 模擬データ",
                15, new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperLeft);
            UIFactory.Label(legendPanel, 0.08f, 0.28f, 1f, 0.40f,
                "CONTROLS · 操作", 17, TextDim, TextAnchor.MiddleLeft, bold: true);
            UIFactory.Label(legendPanel, 0.08f, 0.04f, 0.95f, 0.28f,
                "[SPACE] start · 開始\n[R] reset · リセット\n[O] console · コンソール表示",
                15, Accent, TextAnchor.UpperLeft);
        }

        void BuildHeader(RectTransform root)
        {
            var header = UIFactory.Panel(root, 0f, 0.93f, 1f, 1f, PanelBg);
            UIFactory.Panel(root, 0f, 0.925f, 1f, 0.932f, Accent * 0.8f); // accent underline

            float titleStart = 0.012f;
            var logoTex = Resources.Load<Texture2D>("MiraiLogo");
            if (logoTex != null)
            {
                var logo = UIFactory.Raw(header, 0.006f, 0.12f, 0.075f, 0.88f);
                logo.texture = logoTex;
                var fitter = logo.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fitter.aspectRatio = (float)logoTex.width / logoTex.height;
                titleStart = 0.085f;
            }
            else
            {
                UIFactory.Label(header, 0.006f, 0f, 0.07f, 1f,
                    "MIRAI", 26, Accent, TextAnchor.MiddleLeft, bold: true);
                titleStart = 0.075f;
            }

            UIFactory.Label(header, titleStart, 0.45f, 0.62f, 1f,
                "5G Lab Relaxation — Operator Console", 22, Color.white, TextAnchor.LowerLeft, bold: true);
            UIFactory.Label(header, titleStart, 0f, 0.62f, 0.45f,
                "Mirai Innovation Research Institute · EEG AURA (simulated)",
                14, TextDim, TextAnchor.UpperLeft);

            liveDot = UIFactory.Dot(header, 0.63f, 0.36f, 0.648f, 0.64f, new Color(1f, 0.3f, 0.3f));
            UIFactory.Label(header, 0.655f, 0f, 0.73f, 1f,
                "LIVE", 18, new Color(1f, 0.45f, 0.45f), TextAnchor.MiddleLeft, bold: true);
            phaseText = UIFactory.Label(header, 0.73f, 0f, 0.99f, 1f,
                "", 22, Accent, TextAnchor.MiddleRight, bold: true);
        }

        void Update()
        {
            if (session == null) return;

            if (Input.GetKeyDown(KeyCode.O))
                canvas.enabled = !canvas.enabled;

            // Keep the POV camera rendering the same background as the user's
            // camera (skybox video vs solid color) — otherwise it shows black.
            povCam.clearFlags = userCam.clearFlags;
            povCam.backgroundColor = userCam.backgroundColor;

            if (!canvas.enabled) return;
            float dt = Time.deltaTime;

            for (int c = 0; c < EEGSimulator.Channels; c++)
            {
                eeg.CopyWindow(c, window);
                channelWaves[c].SetSamples(window);
            }

            // --- Animated relaxation index (smooth value + gentle breathing) ---
            bool standby = session.Phase == SessionPhase.Ready;
            dispIndex = Mathf.Lerp(dispIndex, standby ? 50f : eeg.RelaxationIndex, dt * 5f);
            indexText.text = standby ? "—" : Mathf.RoundToInt(dispIndex).ToString();
            indexText.color = Color.Lerp(Warm, Accent, dispIndex / 100f);
            indexTextRt.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.time * 2.2f));
            UIFactory.SetAnchors(indexFill.rectTransform, 0f, 0f,
                standby ? 0f : Mathf.Clamp01(dispIndex / 100f), 1f);
            indexFill.color = indexText.color;

            // --- Blinking LIVE dot ---
            var dotC = liveDot.color;
            dotC.a = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 2.5f));
            liveDot.color = dotC;

            // --- Animated per-environment scores ---
            for (int i = 0; i < scoreValues.Length; i++)
            {
                float mean = eeg.GetEnvironmentMean(i);
                dispMeans[i] = mean < 0f ? 0f : Mathf.Lerp(dispMeans[i], mean, dt * 5f);
                scoreValues[i].text = mean < 0f ? "—" : Mathf.RoundToInt(dispMeans[i]).ToString();
                UIFactory.SetAnchors(scoreFills[i].rectTransform, 0f, 0f,
                    Mathf.Clamp01(dispMeans[i] / 100f), 1f);

                bool isWinner = session.WinnerIndex == i;
                scoreValues[i].color = isWinner ? Accent : Color.white;
                var fillC = isWinner ? Accent : Accent * 0.6f;
                if (isWinner) // winner bar pulses
                    fillC = Color.Lerp(fillC, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.time * 4f));
                scoreFills[i].color = fillC;
            }

            // --- Phase, status and progress ---
            float progress = 0f;
            switch (session.Phase)
            {
                case SessionPhase.Ready:
                    phaseText.text = "STANDBY · 待機";
                    phaseText.color = Color.Lerp(Accent, Color.white,
                        0.5f + 0.5f * Mathf.Sin(Time.time * 3f)); // "press start" pulse
                    statusText.text = "Ready — press SPACE to start · スペースキーで開始 ([R] reset)";
                    break;

                case SessionPhase.Intro:
                    phaseText.text = "CALIBRATING";
                    statusText.text = $"Simulated calibration… {session.PhaseRemaining:0}s";
                    progress = 1f - session.PhaseRemaining / SessionConfig.IntroSeconds;
                    break;
                case SessionPhase.Video:
                    int i = session.CurrentVideo;
                    phaseText.text = $"ENVIRONMENT {i + 1}/5";
                    statusText.text = $"Playing: {SessionConfig.EnvironmentLabel(i)} · " +
                                      $"{session.PhaseRemaining:0}s left";
                    progress = 1f - session.PhaseRemaining / SessionConfig.VideoSeconds;
                    break;
                case SessionPhase.Countdown:
                    phaseText.text = $"ANALYZING · {session.CountdownValue}";
                    phaseText.color = Color.Lerp(Accent, Color.white,
                        0.5f + 0.5f * Mathf.Sin(Time.time * 6f)); // urgency pulse
                    statusText.text = $"Selecting optimal environment… {session.CountdownValue}";
                    progress = 1f - (float)session.CountdownValue / SessionConfig.CountdownFrom;
                    break;
                case SessionPhase.Winner:
                    phaseText.text = "★ WINNER";
                    phaseText.color = Accent;
                    statusText.text = $"Optimal: {SessionConfig.EnvironmentLabel(session.WinnerIndex)} · " +
                                      $"{session.PhaseRemaining:0}s left";
                    progress = 1f - session.PhaseRemaining / SessionConfig.WinnerSeconds;
                    break;
                case SessionPhase.Finished:
                    phaseText.text = "FINISHED · 終了";
                    phaseText.color = Accent;
                    statusText.text = "Session complete — press SPACE for a new session · スペースで再開";
                    progress = 1f;
                    break;
            }
            if (session.Phase == SessionPhase.Intro || session.Phase == SessionPhase.Video)
                phaseText.color = Accent;
            UIFactory.SetAnchors(progressFill.rectTransform, 0f, 0f, Mathf.Clamp01(progress), 1f);
        }
    }
}
