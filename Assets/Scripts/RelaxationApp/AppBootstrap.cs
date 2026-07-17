using System.Collections;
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

            // The app builds its own rig — disable any camera/listener left in
            // the scene (e.g. SampleScene's default Main Camera) to avoid
            // duplicate AudioListeners and extra rendering.
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                c.gameObject.SetActive(false);
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                l.enabled = false;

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
                Debug.Log($"[5G-Lab] XR active on start: {XRSettings.loadedDeviceName}");
            }
            else
            {
                // No headset (Editor testing): eye height + mouse look.
                camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                camGo.AddComponent<DesktopMouseLook>();
                Debug.Log("[5G-Lab] XR inactive: desktop mode (right-click drag to look around). " +
                          "If a headset is expected, check XR Plug-in Management → Oculus.");
                // XR sometimes finishes initializing a few seconds into Play
                // (e.g. Quest Link waking up) — keep watching and switch live.
                StartCoroutine(WatchForXR(camGo));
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

        IEnumerator WatchForXR(GameObject camGo)
        {
            for (float t = 0f; t < 20f; t += 0.5f)
            {
                yield return new WaitForSeconds(0.5f);
                if (!XRSettings.isDeviceActive) continue;

                Debug.Log($"[5G-Lab] XR became active: {XRSettings.loadedDeviceName}. Switching to headset mode.");
                var look = camGo.GetComponent<DesktopMouseLook>();
                if (look != null) Destroy(look);
                camGo.transform.localPosition = Vector3.zero;
                camGo.transform.localRotation = Quaternion.identity;
                camGo.AddComponent<HeadTracker>();
                yield break;
            }
        }
    }
}
