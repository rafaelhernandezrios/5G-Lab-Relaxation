using UnityEngine;

namespace MiraiRelaxation
{
    /// <summary>
    /// Mouse look for testing without a headset (Editor or PC without XR):
    /// hold the right mouse button and drag to look around.
    /// </summary>
    public class DesktopMouseLook : MonoBehaviour
    {
        float yaw, pitch;
        const float Sensitivity = 3f;

        void Update()
        {
            if (!Input.GetMouseButton(1)) return;
            yaw += Input.GetAxis("Mouse X") * Sensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * Sensitivity, -85f, 85f);
            transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}
