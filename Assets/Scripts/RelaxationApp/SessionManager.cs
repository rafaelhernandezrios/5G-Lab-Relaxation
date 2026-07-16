using System.Collections;
using UnityEngine;

namespace MiraiRelaxation
{
    public enum SessionPhase { Ready, Intro, Video, Countdown, Winner, Finished }

    /// <summary>
    /// Demo state machine:
    /// Ready (standby) → Intro (calibration) → 5 videos of ~25 s →
    /// countdown 8→0 → winner video 30 s.
    ///
    /// Operator keyboard controls (works in Editor and PC builds):
    ///   SPACE — start the session (from standby, or restart after finishing)
    ///   R     — reset to standby (clears all EEG data, new profiles)
    ///   O     — show/hide the operator console (handled in OperatorDashboard)
    /// </summary>
    public class SessionManager : MonoBehaviour
    {
        public SessionPhase Phase { get; private set; } = SessionPhase.Ready;
        public int CurrentVideo { get; private set; } = -1;   // 0..4 during the Video phase
        public int CountdownValue { get; private set; } = SessionConfig.CountdownFrom;
        public int WinnerIndex { get; private set; } = -1;
        public float PhaseRemaining { get; private set; }

        EEGSimulator eeg;
        VideoScreen screen;

        public void Init(EEGSimulator eegSim, VideoScreen videoScreen)
        {
            eeg = eegSim;
            screen = videoScreen;
            screen.ShowNeutral();   // standby: wait for the operator to start
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.R))
                ResetSession();

            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (Phase == SessionPhase.Finished) ResetSession();
                if (Phase == SessionPhase.Ready) StartSession();
            }
        }

        public void StartSession()
        {
            if (Phase != SessionPhase.Ready) return;
            eeg.Begin();
            StartCoroutine(RunSession());
        }

        public void ResetSession()
        {
            StopAllCoroutines();
            eeg.ResetData();
            screen.ShowNeutral();
            Phase = SessionPhase.Ready;
            CurrentVideo = -1;
            WinnerIndex = -1;
            CountdownValue = SessionConfig.CountdownFrom;
            PhaseRemaining = 0f;
        }

        IEnumerator RunSession()
        {
            // --- Intro / simulated calibration ---
            Phase = SessionPhase.Intro;
            screen.ShowNeutral();
            screen.PreloadEnvironment(0);   // first video ready before the intro ends
            yield return Timed(SessionConfig.IntroSeconds);

            // --- Environment carousel ---
            for (int i = 0; i < SessionConfig.EnvironmentNames.Length; i++)
            {
                Phase = SessionPhase.Video;
                CurrentVideo = i;
                eeg.SetEnvironment(i);
                screen.PlayEnvironment(i);
                // Prepare the next video on the idle deck, but wait a few seconds
                // so its decoder warm-up doesn't compete with the one starting now.
                StartCoroutine(PreloadLater(i + 1, 6f));
                yield return Timed(SessionConfig.VideoSeconds);
                eeg.StopRecording();
            }

            // --- Countdown 8 → 0 ---
            Phase = SessionPhase.Countdown;
            CurrentVideo = -1;
            screen.ShowNeutral();
            // All data is in: pick the winner now and preload it during the countdown.
            WinnerIndex = eeg.GetWinner();
            screen.PreloadEnvironment(WinnerIndex);
            for (int n = SessionConfig.CountdownFrom; n >= 0; n--)
            {
                CountdownValue = n;
                yield return Timed(1f);
            }

            // --- Winner video ---
            Phase = SessionPhase.Winner;
            eeg.SetEnvironment(WinnerIndex, record: false);
            screen.PlayEnvironment(WinnerIndex);
            yield return Timed(SessionConfig.WinnerSeconds);

            // --- End ---
            Phase = SessionPhase.Finished;
            screen.ShowNeutral();
        }

        IEnumerator PreloadLater(int env, float delay)
        {
            yield return new WaitForSeconds(delay);
            screen.PreloadEnvironment(env);
        }

        IEnumerator Timed(float seconds)
        {
            PhaseRemaining = seconds;
            while (PhaseRemaining > 0f)
            {
                PhaseRemaining -= Time.deltaTime;
                yield return null;
            }
        }
    }
}
