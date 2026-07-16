# 5G Lab Relaxation — VR demo with simulated EEG (AURA)

Demo for Meta Quest (Oculus): the user watches a carousel of **5 environment
videos (~25 s each)** while a **simulated AURA-style EEG** shows the live signal
and **Relaxation Index**. Afterwards, a **countdown from 8 to 0** "analyzes" the
results and the **winning environment plays for 30 s** (highest average index).
All user-facing text is bilingual **English / Japanese**.

The same PC executable includes the **Operator Console** on the monitor:
the user's point of view (POV), the 8 EEG channels, the index, live
per-environment scores and a **brain heatmap** — all fed by the same simulator,
so it is perfectly in sync with what the user sees.

> ⚠️ The EEG is entirely **simulated** (demo). There is no real connection to
> the AURA device.

---

## Environments

The five 360° videos already live in `Assets/StreamingAssets/Videos/`:

| File | Environment | 日本語 |
|---|---|---|
| `FOREST.mp4` | Forest | 森 |
| `PLAYA.mp4` | Beach | ビーチ |
| `CENOTE.mp4` | Cenote | セノーテ |
| `TEMPLO.mp4` | Zen Garden | 禅の庭 |
| `EARTH.mp4` | Earth | 地球 |

They are 360 equirectangular encoded at 3840×2160 (16:9), so the app forces
the 360 skybox projection (`SessionConfig.Force360 = true`). Names, order and
durations are configured in `Assets/Scripts/RelaxationApp/SessionConfig.cs`.

## Requirements

- **Unity 6 (6000.x)** — the project is pinned to 6000.4.4f1. For a standalone
  Quest build, also install the **Android Build Support** module in Unity Hub.
- Meta Quest 2/3/Pro with **Quest Link or Air Link** (recommended mode for the
  demo with operator console) and the **Meta Quest Link** app on the PC (Windows).

## Cloning on another machine

The videos (~1 GB) are stored with **Git LFS**. On the target machine:

```bash
brew install git-lfs        # macOS (Windows: https://git-lfs.com)
git lfs install
git clone https://github.com/rafaelhernandezrios/5G-Lab-Relaxation.git
```

If you cloned before installing LFS, run `git lfs pull` inside the repo.

> Note: the GitHub free LFS quota is 1 GB storage / 1 GB download per month —
> roughly one full clone per month. If the quota runs out, copy the 5 `.mp4`
> files manually (USB drive) into `Assets/StreamingAssets/Videos/`; the demo
> also runs without them (colored placeholders).

## Opening the project

1. Unity Hub → **Add** → select this folder (`5G-Lab-Relaxation`).
2. First open takes a while (package download, `Library/` generation).
3. **Enable XR**: `Edit → Project Settings → XR Plug-in Management` → check
   **Oculus** on the **PC (Windows)** tab. For standalone builds, also check it
   on the **Android** tab.

Nothing needs to be set up in the scene: on **Play** the app builds itself
(XR camera, videos, HUD, operator console). Any scene works, including an
empty `SampleScene`.

## Japanese text / fonts

The UI loads a Japanese-capable OS font automatically (Hiragino on macOS,
Yu Gothic/Meiryo on Windows, Noto Sans CJK on Android/Quest). If Japanese shows
as squares on some device, drop any Japanese-capable `.ttf` into
`Assets/Resources/` named **`AppFont.ttf`** — it takes priority.

## Institute logo (operator console)

Save the institute logo as **`Assets/Resources/MiraiLogo.png`** (PNG with
transparent background recommended) — it appears automatically in the console
header. Without the file, a styled "MIRAI" text mark is shown instead.

## Building the Windows .exe

On the Windows PC:

1. `File → Build Profiles` (Unity 6) → select **Windows**.
2. In **Scene List**, click *Add Open Scenes* if the list is empty.
3. **Build** → choose an empty output folder (e.g. `Builds/Win64`).
4. Result: `5G-Lab-Relaxation.exe` + `..._Data/` folder (the videos are copied
   automatically into `..._Data/StreamingAssets/Videos/`). Ship the whole
   folder, not just the .exe.
5. Run: start Quest Link in the headset first, then launch the .exe — the
   monitor shows the operator console, the headset shows the experience.

## Operator controls (keyboard)

The app starts in **standby** (flat EEG, dark scene) and waits for the operator:

| Key | Action |
|---|---|
| **SPACE** | Start the session (or start a new one after it finishes) |
| **R** | Reset to standby — clears all EEG data and re-shuffles profiles |
| **O** | Show/hide the operator console |

## Testing in the Editor (no headset)

Press **Play** without the Quest connected: the Game window shows the operator
console (including the user-view panel). Hold **right-click and drag** to look
around. Press **SPACE** to start the session.

## Full demo (user in Quest + operator on PC) — recommended

1. Connect the Quest via **Link / Air Link**.
2. `File → Build Settings → Windows` → **Build** (creates the `.exe`), or just
   press Play in the Editor with Link active.
3. The user sees the experience in the headset; **the PC window shows the
   operator console** (the user never sees it — overlay canvases are not drawn
   inside the headset).

## Troubleshooting: Play works on screen but nothing shows in the headset

1. **You are on macOS** → Quest Link does not exist for Mac. Editor Play can
   never reach the headset from a Mac; use the Windows PC, or build the
   standalone Android APK to the Quest.
2. **Oculus is not enabled** → `Project Settings → XR Plug-in Management` →
   Windows tab → check **Oculus** ("Initialize XR on Startup" must be on).
   This creates `Assets/XR/XRGeneralSettingsPerBuildTarget.asset` — commit it.
3. **Wrong OpenXR runtime** → in the Meta Quest Link desktop app:
   `Settings → General → OpenXR Runtime` → set Meta Quest Link as default.
4. **Link not really active** → inside the headset you must see the Link
   desktop environment, not the regular Quest home, before pressing Play.
5. Check the Unity Console: the app logs `XR active…` / `XR inactive…` on
   start, and switches to headset mode automatically if XR comes up within
   the first 20 s of Play.

## Troubleshooting: everything is pink / magenta in a build

Pink means a shader was stripped from the build. The runtime materials must
exist as assets: the editor script `RuntimeMaterialCreator` creates
`Assets/Resources/VideoUnlit.mat` and `VideoSkybox.mat` automatically when the
project (re)compiles — just let Unity finish compiling once before building.
You can also run it manually: menu **MIRAI → Create Runtime Materials**.

## Troubleshooting: video stutters or freezes while audio plays

That is decoder overload from a too-high video bitrate. Keep environment
videos at or below ~20 Mbps H.264 (the repo videos are already re-encoded to
18 Mbps). To re-encode a new video:

```bash
ffmpeg -i input.mp4 -c:v libx264 -b:v 18M -maxrate 24M -profile:v high \
  -pix_fmt yuv420p -movflags +faststart -c:a aac -b:a 160k output.mp4
```

## Standalone Quest build (optional, no console)

1. Build Settings → **Android** → Switch Platform.
2. Player Settings: Minimum API Level **29+**, Scripting Backend **IL2CPP**,
   Target Architectures **ARM64**.
3. XR Plug-in Management → Android tab → **Oculus** checked.
4. Connect the Quest (developer mode) → **Build and Run**.

In standalone the operator console disables itself (there is no monitor); use
Link mode for the operator demo.

## Architecture (everything from code, no prefabs)

| Script | Purpose |
|---|---|
| `AppBootstrap.cs` | Self-instantiates on Play and builds the whole scene. |
| `SessionManager.cs` | State machine: intro → 5 videos → countdown 8-0 → winner. |
| `EEGSimulator.cs` | 8 channels at 250 Hz (α/β bands + noise) and Relaxation Index; single data source for headset and console. |
| `VideoScreen.cs` | Video playback (360 skybox or floating screen) with placeholder fallback. |
| `HeadsetHUD.cs` | User HUD: EEG waveform, index, countdown, winner announcement (EN/JA). |
| `OperatorDashboard.cs` | Operator console: POV, 8 channels, scores, heatmap. |
| `BrainHeatmap.cs` | Brain heatmap via Gaussian interpolation of the 8 electrodes. |
| `WaveformGraphic.cs` | Draws the signals in the UI. |
| `HeadTracker.cs` | Minimal HMD head tracking (built-in XR module, no extra packages). |

Total timeline: ~5 s intro + 5×25 s + 9 s countdown + 30 s winner ≈ **2 min 50 s**.
