Environment videos used by the demo (already in place):

  FOREST.mp4  -> Forest      / 森
  PLAYA.mp4   -> Beach       / ビーチ
  CENOTE.mp4  -> Cenote      / セノーテ
  TEMPLO.mp4  -> Zen Garden  / 禅の庭
  EARTH.mp4   -> Earth       / 地球

All five are 360 equirectangular videos encoded at 3840x2160, so the app
forces the 360 skybox projection (SessionConfig.Force360 = true).

Recommended format: MP4 (H.264 + AAC).

If a file is missing, the demo still runs and shows a colored placeholder
with the environment name.

File names, display names (EN/JA) and playback order are configured in:
  Assets/Scripts/RelaxationApp/SessionConfig.cs
