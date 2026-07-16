using UnityEngine;
using UnityEngine.XR;

namespace MiraiRelaxation
{
    /// <summary>
    /// Entry point. Self-instantiates in any scene on Play (no scene setup
    /// needed) and builds everything from code: XR rig, video playback,
    /// EEG simulator, headset HUD and operator console.
    /// </summary>
    public class AppBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (FindFirstObjectByType<AppBootstrap>() != null) return;
            var go = new GameObject("~5G-Lab-Relaxation");
            DontDestroyOnLoad(go);
            go.AddComponent<AppBootstrap>();
        }

        void Start()
        {
            Application.runInBackground = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            // --- XR rig: head-tracked camera ---
            var rig = new GameObject("XRRig").transform;
            rig.SetParent(transform, false);

            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rig, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();

            if (XRSettings.isDeviceActive)
            {
                camGo.AddComponent<HeadTracker>();
            }
            else
            {
                // No headset (Editor testing): eye height + mouse look.
                camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                camGo.AddComponent<DesktopMouseLook>();
                Debug.Log("[5G-Lab] XR inactive: desktop mode (right-click drag to look around).");
            }

            // --- Systems ---
            var eeg = gameObject.AddComponent<EEGSimulator>();

            var screenGo = new GameObject("VideoScreen");
            screenGo.transform.SetParent(transform, false);
            var screen = screenGo.AddComponent<VideoScreen>();
            screen.Init(cam);

            var session = gameObject.AddComponent<SessionManager>();

            var hud = camGo.AddComponent<HeadsetHUD>();
            hud.Init(cam, session, eeg);

#if !UNITY_ANDROID || UNITY_EDITOR
            // Operator console: PC/Editor only (a standalone Quest build has
            // no desktop window to draw it on).
            var dashGo = new GameObject("OperatorDashboard");
            dashGo.transform.SetParent(transform, false);
            var dash = dashGo.AddComponent<OperatorDashboard>();
            dash.Init(cam, session, eeg);
#endif

            session.Init(eeg, screen);
        }
    }
}
