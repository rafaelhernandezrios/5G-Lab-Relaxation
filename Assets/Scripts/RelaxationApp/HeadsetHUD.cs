using UnityEngine;
using UnityEngine.UI;

namespace MiraiRelaxation
{
    /// <summary>
    /// In-headset HUD: bottom panel with the EEG waveform and the Relaxation
    /// Index, plus a large center text for the countdown, the initial
    /// calibration and the winner announcement. Text is bilingual EN / JA.
    /// </summary>
    public class HeadsetHUD : MonoBehaviour
    {
        SessionManager session;
        EEGSimulator eeg;

        Text envLabel, indexLabel, centerText;
        Image indexFill;
        WaveformGraphic wave;
        readonly float[] window = new float[240];

        static readonly Color Accent = new Color(0.30f, 0.85f, 0.75f);
        static readonly Color PanelBg = new Color(0.02f, 0.05f, 0.08f, 0.55f);

        public void Init(Camera cam, SessionManager sessionManager, EEGSimulator eegSim)
        {
            session = sessionManager;
            eeg = eegSim;

            // --- Bottom panel (waveform + index) ---
            var panelCanvas = UIFactory.CreateWorldCanvas("HUD_Panel", cam.transform,
                new Vector3(0f, -0.52f, 1.5f), new Vector2(1000f, 260f), 0.001f);
            panelCanvas.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            var root = panelCanvas.transform as RectTransform;

            UIFactory.Panel(root, 0f, 0f, 1f, 1f, PanelBg);
            envLabel = UIFactory.Label(root, 0.02f, 0.72f, 0.70f, 0.98f,
                "", 38, Color.white, TextAnchor.MiddleLeft, bold: true);
            UIFactory.Label(root, 0.02f, 0.50f, 0.40f, 0.72f,
                "EEG Signal · 脳波 (AURA)", 22, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleLeft);
            wave = UIFactory.Waveform(root, 0.02f, 0.10f, 0.63f, 0.52f, Accent);
            wave.thickness = 3f;

            indexLabel = UIFactory.Label(root, 0.66f, 0.40f, 0.98f, 0.75f,
                "", 52, Accent, TextAnchor.MiddleCenter, bold: true);
            UIFactory.Label(root, 0.66f, 0.72f, 0.98f, 0.95f,
                "Relaxation Index · リラックス指数", 22, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter);
            var barBg = UIFactory.Panel(root, 0.66f, 0.16f, 0.98f, 0.32f, new Color(1f, 1f, 1f, 0.12f));
            indexFill = UIFactory.Bar(barBg, 0f, 0f, 0.5f, 1f, Accent);

            // --- Large center text ---
            var centerCanvas = UIFactory.CreateWorldCanvas("HUD_Center", cam.transform,
                new Vector3(0f, 0.25f, 2.2f), new Vector2(1600f, 500f), 0.0015f);
            centerText = UIFactory.Label(centerCanvas.transform as RectTransform,
                0f, 0f, 1f, 1f, "", 130, Color.white, TextAnchor.MiddleCenter, bold: true);
        }

        void Update()
        {
            if (session == null) return;

            eeg.CopyAverageWindow(window);
            wave.SetSamples(window);

            bool standby = session.Phase == SessionPhase.Ready;
            float idx = eeg.RelaxationIndex;
            indexLabel.text = standby ? "—" : Mathf.RoundToInt(idx).ToString();
            UIFactory.SetAnchors(indexFill.rectTransform, 0f, 0f,
                standby ? 0f : Mathf.Clamp01(idx / 100f), 1f);
            indexFill.color = Color.Lerp(new Color(0.9f, 0.55f, 0.25f), Accent, idx / 100f);

            switch (session.Phase)
            {
                case SessionPhase.Ready:
                    envLabel.text = "Standby · 待機中";
                    centerText.fontSize = 76;
                    centerText.text = "5G Lab Relaxation\n<size=46>Please relax · リラックスしてください</size>";
                    break;

                case SessionPhase.Intro:
                    envLabel.text = "Calibrating… · 調整中…";
                    centerText.fontSize = 64;
                    centerText.text = "Placing EEG sensors\nCalibrating signal…\n" +
                                      "<size=48>脳波センサーを調整しています…</size>";
                    break;

                case SessionPhase.Video:
                    int i = session.CurrentVideo;
                    envLabel.text = $"Environment {i + 1}/5 · {SessionConfig.EnvironmentLabel(i)}";
                    centerText.text = "";
                    break;

                case SessionPhase.Countdown:
                    envLabel.text = "Analyzing results… · 解析中…";
                    centerText.fontSize = 200;
                    centerText.text = session.CountdownValue.ToString();
                    break;

                case SessionPhase.Winner:
                    int w = session.WinnerIndex;
                    envLabel.text = $"★ Optimal environment: {SessionConfig.EnvironmentLabel(w)}" +
                                    $"  ({Mathf.RoundToInt(eeg.GetEnvironmentMean(w))})";
                    centerText.fontSize = 84;
                    // Announcement only for the first seconds, so it doesn't cover the video.
                    centerText.text = session.PhaseRemaining > SessionConfig.WinnerSeconds - 4f
                        ? $"Optimal Environment\n{SessionConfig.EnvironmentNames[w]}\n" +
                          $"<size=60>最適な環境 · {SessionConfig.EnvironmentNamesJa[w]}</size>"
                        : "";
                    break;

                case SessionPhase.Finished:
                    envLabel.text = "Session complete · セッション終了";
                    centerText.fontSize = 72;
                    centerText.text = "Demo complete\nThank you\n<size=54>ありがとうございました</size>";
                    break;
            }
        }
    }
}
