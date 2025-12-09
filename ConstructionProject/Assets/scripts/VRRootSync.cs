using Unity.Netcode;
using UnityEngine;

public class VRRootSync : NetworkBehaviour
{
    [Tooltip("Root of the XR Rig / XR Origin that moves in VR.")]
    public Transform xrRigRoot;

    [Tooltip("Reference to PlayerNetwork to read isVrPlayer.")]
    public PlayerNetwork playerNetwork;

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
        {
            enabled = false;
            return;
        }
    }

    void LateUpdate()
    {
        if (!IsOwner) return;
        if (playerNetwork == null || !playerNetwork.isVrPlayer) return;
        if (xrRigRoot == null) return;

        // Copy local XR root position/rotation into the networked root.
        transform.position = xrRigRoot.position;
        transform.rotation = xrRigRoot.rotation;
    }
}
