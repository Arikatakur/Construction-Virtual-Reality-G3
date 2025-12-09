using Unity.Netcode;
using UnityEngine;

public class VRRootSync : NetworkBehaviour
{
    [Tooltip("Root of the XR rig (parent above XR Origin).")]
    public Transform xrRigRoot;

    [Tooltip("Reference to PlayerNetwork to check if this is a VR player.")]
    public PlayerNetwork playerNetwork;

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
        {
            enabled = false;
            return;
        }
    }

    private void LateUpdate()
    {
        if (!IsOwner) return;
        if (playerNetwork == null || !playerNetwork.isVrPlayer) return;
        if (xrRigRoot == null) return;

        // Networked root follows the local XR rig so others see the correct pose.
        transform.position = xrRigRoot.position;
        transform.rotation = xrRigRoot.rotation;
    }
}
