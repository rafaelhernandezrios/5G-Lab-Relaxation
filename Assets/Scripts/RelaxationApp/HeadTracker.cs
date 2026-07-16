using UnityEngine;
using UnityEngine.XR;

namespace MiraiRelaxation
{
    /// <summary>
    /// Minimal HMD head tracking using the built-in XR module
    /// (no extra packages required). Drives the camera transform from the
    /// headset's center-eye pose every frame.
    /// </summary>
    public class HeadTracker : MonoBehaviour
    {
        InputDevice hmd;

        void OnEnable() => TryGetDevice();

        void TryGetDevice()
        {
            hmd = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
        }

        void Update()
        {
            if (!hmd.isValid)
            {
                TryGetDevice();
                if (!hmd.isValid) return;
            }

            if (hmd.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 pos))
                transform.localPosition = pos;
            if (hmd.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion rot))
                transform.localRotation = rot;
        }
    }
}
