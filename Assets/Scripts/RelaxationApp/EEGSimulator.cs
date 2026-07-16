using UnityEngine;

namespace MiraiRelaxation
{
    /// <summary>
    /// 5-channel frontal EEG simulator (AURA headband, frontal montage:
    /// Fp1, Fp2, F7, F8, Fz) at 250 Hz. Generates a plausible signal
    /// (delta/theta/alpha/beta bands + noise) and a Relaxation Index (0-100)
    /// that converges to the active environment's profile. The whole app
    /// (headset HUD and operator console) reads from here, so both views are
    /// always in sync.
    /// </summary>
    public class EEGSimulator : MonoBehaviour
    {
        public const int Channels    = 5;
        public const int SampleRate  = 250;
        public const int WindowSize  = 500; // 2 s visible per channel

        // Relative alpha responsiveness per channel (Fp1, Fp2, F7, F8, Fz):
        // midline/lateral frontal sites react a bit more than the prefrontal
        // pair, so the heatmap has a believable frontal spatial pattern.
        static readonly float[] ChannelWeight = { 0.55f, 0.55f, 0.80f, 0.80f, 1f };

        readonly float[][] buffers = new float[Channels][];
        readonly int[] heads = new int[Channels];
        readonly float[] phases = new float[Channels * 4];
        readonly float[] activation = new float[Channels];

        float[] envTargets;                 // target index per environment
        readonly float[] envSum = new float[5];
        readonly int[] envCount = new int[5];

        float currentTarget = 50f;
        float index = 50f;
        int recordingEnv = -1;
        double sampleClock;
        float simTime;

        public float RelaxationIndex => index;

        /// <summary>False while in standby: flat signals, no data recorded.</summary>
        public bool Running { get; private set; }

        void Awake()
        {
            for (int c = 0; c < Channels; c++) buffers[c] = new float[WindowSize];
            for (int i = 0; i < phases.Length; i++) phases[i] = Random.Range(0f, Mathf.PI * 2f);
            ShuffleTargets();
        }

        /// <summary>Start generating live signals (called when the operator starts the session).</summary>
        public void Begin() => Running = true;

        /// <summary>Back to standby: clears all recorded data and re-shuffles the
        /// environment profiles so the next run can have a different winner.</summary>
        public void ResetData()
        {
            Running = false;
            index = 50f;
            currentTarget = 50f;
            recordingEnv = -1;
            for (int i = 0; i < envSum.Length; i++) { envSum[i] = 0f; envCount[i] = 0; }
            for (int c = 0; c < Channels; c++)
            {
                System.Array.Clear(buffers[c], 0, WindowSize);
                heads[c] = 0;
                activation[c] = 0f;
            }
            ShuffleTargets();
        }

        void ShuffleTargets()
        {
            // Distinct profile per environment, shuffled every session so the
            // winner varies between demos but there is always a clear one.
            float[] baseTargets = { 46f, 56f, 63f, 71f, 86f };
            envTargets = new float[baseTargets.Length];
            for (int i = 0; i < baseTargets.Length; i++) envTargets[i] = baseTargets[i] + Random.Range(-3f, 3f);
            for (int i = envTargets.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (envTargets[i], envTargets[j]) = (envTargets[j], envTargets[i]);
            }
        }

        /// <summary>Environment 'env' starts playing. record=false for the winner replay.</summary>
        public void SetEnvironment(int env, bool record = true)
        {
            currentTarget = envTargets[env];
            recordingEnv = record ? env : -1;
        }

        public void StopRecording() => recordingEnv = -1;

        /// <summary>Mean index while the environment played (-1 if no data yet).</summary>
        public float GetEnvironmentMean(int env) =>
            envCount[env] > 0 ? envSum[env] / envCount[env] : -1f;

        public int GetWinner()
        {
            int best = 0;
            for (int i = 1; i < envSum.Length; i++)
                if (GetEnvironmentMean(i) > GetEnvironmentMean(best)) best = i;
            return best;
        }

        /// <summary>Per-channel activation 0-1 (for the operator heatmap).</summary>
        public float GetChannelActivation(int channel) => activation[channel];

        /// <summary>Copies the latest samples of a channel (normalized ~[-1,1]) into dst.</summary>
        public void CopyWindow(int channel, float[] dst)
        {
            int head = heads[channel];
            var buf = buffers[channel];
            int n = Mathf.Min(dst.Length, WindowSize);
            for (int i = 0; i < n; i++)
                dst[i] = buf[(head + WindowSize - n + i) % WindowSize];
        }

        /// <summary>All-channel average (for the headset HUD).</summary>
        public void CopyAverageWindow(float[] dst)
        {
            int n = Mathf.Min(dst.Length, WindowSize);
            for (int i = 0; i < n; i++) dst[i] = 0f;
            var tmp = new float[n];
            for (int c = 0; c < Channels; c++)
            {
                CopyWindow(c, tmp);
                for (int i = 0; i < n; i++) dst[i] += tmp[i] / Channels;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            simTime += dt;

            if (!Running)
            {
                // Standby: flat lines, activation fades out.
                for (int c = 0; c < Channels; c++)
                    activation[c] = Mathf.Lerp(activation[c], 0f, dt * 2f);
                return;
            }

            // --- Relaxation Index dynamics ---
            float wander = 5f * Mathf.Sin(simTime * 0.23f) + 2.5f * Mathf.Sin(simTime * 0.61f + 1.7f);
            float goal = Mathf.Clamp(currentTarget + wander, 2f, 98f);
            index = Mathf.MoveTowards(index, goal, dt * 7f);       // ~3-4 s transition between environments
            index = Mathf.Clamp(index + Random.Range(-0.4f, 0.4f), 2f, 98f);

            if (recordingEnv >= 0)
            {
                envSum[recordingEnv] += index;
                envCount[recordingEnv]++;
            }

            // --- Sample generation at 250 Hz ---
            sampleClock += dt * SampleRate;
            int newSamples = (int)sampleClock;
            sampleClock -= newSamples;
            newSamples = Mathf.Min(newSamples, SampleRate); // safety cap

            float relax = index / 100f;
            for (int s = 0; s < newSamples; s++)
            {
                float t = (float)Time.timeAsDouble + s / (float)SampleRate;
                for (int c = 0; c < Channels; c++)
                {
                    float alphaAmp = 0.25f + relax * 1.1f * ChannelWeight[c];
                    float betaAmp  = 0.85f - relax * 0.55f;
                    int p = c * 4;
                    float v =
                        0.55f * Mathf.Sin(2f * Mathf.PI * 2.1f * t + phases[p]) +
                        0.40f * Mathf.Sin(2f * Mathf.PI * 6.3f * t + phases[p + 1]) +
                        alphaAmp * Mathf.Sin(2f * Mathf.PI * 10.2f * t + phases[p + 2]) +
                        betaAmp * Mathf.Sin(2f * Mathf.PI * 21.7f * t + phases[p + 3]) +
                        Random.Range(-0.35f, 0.35f);
                    buffers[c][heads[c]] = v * 0.38f; // roughly normalize to [-1,1]
                    heads[c] = (heads[c] + 1) % WindowSize;
                }
            }

            // --- Per-channel activation for the heatmap ---
            for (int c = 0; c < Channels; c++)
            {
                float targetAct = Mathf.Clamp01(0.18f + relax * ChannelWeight[c] * 0.85f
                                                + Mathf.PerlinNoise(simTime * 0.5f, c * 3.7f) * 0.15f);
                activation[c] = Mathf.Lerp(activation[c], targetAct, dt * 3f);
            }
        }
    }
}
