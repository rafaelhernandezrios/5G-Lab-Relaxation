using UnityEngine;
using UnityEngine.UI;

namespace MiraiRelaxation
{
    /// <summary>
    /// Operator console. It is a Screen Space Overlay canvas: in VR these are
    /// drawn only on the desktop window, never inside the headset, so the user
    /// never sees it. Shows:
    ///  - what the user sees (POV camera → RenderTexture),
    ///  - the 8 EEG channels with labels,
    ///  - the brain heatmap,
    ///  - the Relaxation Index and live per-environment scores.
    /// Press O to show/hide. Only exists in PC/Editor builds.
    /// </summary>
    public class OperatorDashboard : MonoBehaviour
    {
        SessionManager session;
        EEGSimulator eeg;

        Canvas canvas;
        Text statusText, indexText, phaseText;
        Image indexFill;
        readonly WaveformGraphic[] channelWaves = new WaveformGraphic[EEGSimulator.Channels];
        readonly float[] window = new float[300];
        Text[] scoreValues;
        Image[] scoreFills;

        static readonly Color Bg      = new Color(0.055f, 0.075f, 0.10f, 0.98f);
        static readonly Color PanelBg = new Color(0.09f, 0.12f, 0.16f, 1f);
        static readonly Color Accent  = new Color(0.30f, 0.85f, 0.75f);
        static readonly Color TextDim = new Color(1f, 1f, 1f, 0.55f);

        public void Init(Camera userCamera, SessionManager sessionManager, EEGSimulator eegSim)
        {
            session = sessionManager;
            eeg = eegSim;

            // --- POV camera: mirrors the user's view into a RenderTexture ---
            var povRt = new RenderTexture(1280, 720, 16);
            var povGo = new GameObject("POVCamera");
            povGo.transform.SetParent(userCamera.transform, false);
            var pov = povGo.AddComponent<Camera>();
            pov.CopyFrom(userCamera);
            pov.stereoTargetEye = StereoTargetEyeMask.None;
            pov.fieldOfView = 80f;
            pov.targetTexture = povRt;
            pov.depth = -10;

            // --- Canvas ---
            canvas = UIFactory.CreateOverlayCanvas("OperatorDashboard");
            var root = canvas.transform as RectTransform;
            UIFactory.Panel(root, 0f, 0f, 1f, 1f, Bg);

            // Header
            var header = UIFactory.Panel(root, 0f, 0.93f, 1f, 1f, PanelBg);
            UIFactory.Label(header, 0.01f, 0f, 0.6f, 1f,
                "MIRAI · 5G Lab Relaxation — Operator Console オペレーター (EEG AURA · simulated)",
                22, Color.white, TextAnchor.MiddleLeft, bold: true);
            phaseText = UIFactory.Label(header, 0.6f, 0f, 0.99f, 1f,
                "", 22, Accent, TextAnchor.MiddleRight, bold: true);

            // --- Left column: POV + status ---
            UIFactory.Label(root, 0.02f, 0.885f, 0.48f, 0.925f,
                "USER VIEW · ユーザー視点", 18, TextDim, TextAnchor.MiddleLeft, bold: true);
            var povPanel = UIFactory.Panel(root, 0.02f, 0.40f, 0.48f, 0.885f, PanelBg);
            var povImg = UIFactory.Raw(povPanel, 0f, 0f, 1f, 1f, padding: 4f);
            povImg.texture = povRt;
            statusText = UIFactory.Label(root, 0.02f, 0.355f, 0.48f, 0.40f,
                "", 20, Color.white, TextAnchor.MiddleLeft);

            // Large relaxation index
            var idxPanel = UIFactory.Panel(root, 0.02f, 0.05f, 0.23f, 0.33f, PanelBg);
            UIFactory.Label(idxPanel, 0f, 0.72f, 1f, 0.98f,
                "RELAXATION INDEX\nリラックス指数", 15, TextDim, TextAnchor.MiddleCenter, bold: true);
            indexText = UIFactory.Label(idxPanel, 0f, 0.22f, 1f, 0.70f,
                "50", 68, Accent, TextAnchor.MiddleCenter, bold: true);
            var idxBarBg = UIFactory.Panel(idxPanel, 0.08f, 0.08f, 0.92f, 0.18f, new Color(1f, 1f, 1f, 0.1f));
            indexFill = UIFactory.Bar(idxBarBg, 0f, 0f, 0.5f, 1f, Accent);

            // Per-environment scores
            var scorePanel = UIFactory.Panel(root, 0.25f, 0.05f, 0.48f, 0.33f, PanelBg);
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

            // --- Right column: 8 EEG channels ---
            UIFactory.Label(root, 0.52f, 0.885f, 0.98f, 0.925f,
                "EEG SIGNALS · 脳波 8 CHANNELS (AURA)", 18, TextDim, TextAnchor.MiddleLeft, bold: true);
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

            // --- Brain heatmap ---
            var heatPanel = UIFactory.Panel(root, 0.52f, 0.05f, 0.75f, 0.375f, PanelBg);
            UIFactory.Label(heatPanel, 0.05f, 0.86f, 1f, 0.99f,
                "ACTIVITY MAP (α) · 活動マップ", 16, TextDim, TextAnchor.MiddleLeft, bold: true);
            UIFactory.Label(heatPanel, 0f, 0.74f, 1f, 0.86f,
                "▲ nose", 13, TextDim, TextAnchor.MiddleCenter);
            var heatImg = UIFactory.Raw(heatPanel, 0.28f, 0.04f, 0.72f, 0.74f);
            var heat = heatImg.gameObject.AddComponent<BrainHeatmap>();
            heat.Init(eeg, heatImg);

            // Heatmap legend
            var legendPanel = UIFactory.Panel(root, 0.77f, 0.05f, 0.98f, 0.375f, PanelBg);
            UIFactory.Label(legendPanel, 0.08f, 0.80f, 1f, 0.96f,
                "LEGEND", 17, TextDim, TextAnchor.MiddleLeft, bold: true);
            UIFactory.Label(legendPanel, 0.08f, 0.06f, 0.95f, 0.80f,
                "Blue → low α activity\nGreen → medium\nRed → high (relaxed)\n\n" +
                "Simulated data (demo).\nPress O to hide this console.",
                16, new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperLeft);
        }

        void Update()
        {
            if (session == null) return;

            if (Input.GetKeyDown(KeyCode.O))
                canvas.enabled = !canvas.enabled;
            if (!canvas.enabled) return;

            for (int c = 0; c < EEGSimulator.Channels; c++)
            {
                eeg.CopyWindow(c, window);
                channelWaves[c].SetSamples(window);
            }

            float idx = eeg.RelaxationIndex;
            indexText.text = Mathf.RoundToInt(idx).ToString();
            UIFactory.SetAnchors(indexFill.rectTransform, 0f, 0f, Mathf.Clamp01(idx / 100f), 1f);

            for (int i = 0; i < scoreValues.Length; i++)
            {
                float mean = eeg.GetEnvironmentMean(i);
                scoreValues[i].text = mean < 0f ? "—" : Mathf.RoundToInt(mean).ToString();
                UIFactory.SetAnchors(scoreFills[i].rectTransform, 0f, 0f,
                    mean < 0f ? 0f : Mathf.Clamp01(mean / 100f), 1f);
                bool isWinner = session.WinnerIndex == i;
                scoreValues[i].color = isWinner ? Accent : Color.white;
                scoreFills[i].color = isWinner ? Accent : Accent * 0.6f;
            }

            switch (session.Phase)
            {
                case SessionPhase.Intro:
                    phaseText.text = "CALIBRATING";
                    statusText.text = $"Simulated calibration… {session.PhaseRemaining:0}s";
                    break;
                case SessionPhase.Video:
                    int i = session.CurrentVideo;
                    phaseText.text = $"ENVIRONMENT {i + 1}/5";
                    statusText.text = $"Playing: {SessionConfig.EnvironmentLabel(i)} · " +
                                      $"{session.PhaseRemaining:0}s left";
                    break;
                case SessionPhase.Countdown:
                    phaseText.text = "ANALYZING";
                    statusText.text = $"Selecting optimal environment… {session.CountdownValue}";
                    break;
                case SessionPhase.Winner:
                    phaseText.text = "WINNER";
                    statusText.text = $"★ Optimal: {SessionConfig.EnvironmentLabel(session.WinnerIndex)} · " +
                                      $"{session.PhaseRemaining:0}s left";
                    break;
                case SessionPhase.Finished:
                    phaseText.text = "FINISHED";
                    statusText.text = "Session complete.";
                    break;
            }
        }
    }
}
