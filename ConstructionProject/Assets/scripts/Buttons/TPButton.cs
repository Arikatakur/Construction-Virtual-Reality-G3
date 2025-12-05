using UnityEngine;
using UnityEngine.Events;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;

public class VRButtonAction : MonoBehaviour
{
    [Header("Teleport Settings")]
    public XROrigin xrOrigin;        // VR player rig
    public Transform teleportTarget; // Teleport destination

    [Header("Events")]
    public UnityEvent onPressed;

    public void Press()
    {
        onPressed?.Invoke();

        // Teleport logic
        if (xrOrigin != null && teleportTarget != null)
        {
            xrOrigin.MoveCameraToWorldLocation(teleportTarget.position);
        }
        else
        {
            Debug.LogWarning("[VRButton] Teleport failed — missing XR Origin or Teleport Target");
        }

        Debug.Log("[VRButton] Pressed: " + gameObject.name);
    }
}
