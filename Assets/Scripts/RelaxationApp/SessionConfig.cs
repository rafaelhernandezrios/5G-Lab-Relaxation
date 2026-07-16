using UnityEngine;

namespace MiraiRelaxation
{
    /// <summary>
    /// Central demo configuration. Edit names, files and durations here.
    /// </summary>
    public static class SessionConfig
    {
        // Environment names (shown in the HUD and the operator console).
        public static readonly string[] EnvironmentNames =
        {
            "Forest",
            "Beach",
            "Cenote",
            "Zen Garden",
            "Earth"
        };

        // Japanese names, shown alongside the English ones.
        public static readonly string[] EnvironmentNamesJa =
        {
            "森",
            "ビーチ",
            "セノーテ",
            "禅の庭",
            "地球"
        };

        // Video files expected in Assets/StreamingAssets/Videos/
        public static readonly string[] VideoFiles =
        {
            "FOREST.mp4",
            "PLAYA.mp4",
            "CENOTE.mp4",
            "TEMPLO.mp4",
            "EARTH.mp4"
        };

        // The current videos are 360 equirectangular but encoded at 16:9
        // (3840x2160), so aspect-ratio auto-detection cannot tell them apart
        // from flat videos. Force the 360 skybox projection for all of them.
        // Set to false to fall back to auto-detection (2:1 → 360, else flat).
        public const bool Force360 = true;

        // Fallback colors if a video file is missing (placeholder mode).
        public static readonly Color[] EnvironmentColors =
        {
            new Color(0.13f, 0.42f, 0.22f), // Forest
            new Color(0.85f, 0.60f, 0.30f), // Beach
            new Color(0.10f, 0.35f, 0.55f), // Cenote
            new Color(0.45f, 0.42f, 0.35f), // Zen Garden
            new Color(0.10f, 0.10f, 0.25f)  // Earth
        };

        public const float IntroSeconds  = 5f;   // "Calibrating EEG sensors…"
        public const float VideoSeconds  = 25f;  // each environment
        public const int   CountdownFrom = 8;    // countdown 8 → 0
        public const float WinnerSeconds = 30f;  // winning video

        // Labels of the 8 simulated channels (AURA-style montage, 10-20 system).
        public static readonly string[] ChannelNames =
        {
            "Fp1", "Fp2", "C3", "C4", "P3", "P4", "O1", "O2"
        };

        /// <summary>Bilingual label, e.g. "Beach · ビーチ".</summary>
        public static string EnvironmentLabel(int i) =>
            $"{EnvironmentNames[i]} · {EnvironmentNamesJa[i]}";
    }
}
