using Unity.Netcode;
using UnityEngine;

public class PlayerNetwork : NetworkBehaviour
{
    [Header("Local Components")]
    public Camera xrCamera;
    public AudioListener audioListener;
    public GameObject localRigRoot;

    public override void OnNetworkSpawn()
    {
        bool isLocal = IsOwner;

        if (xrCamera) xrCamera.enabled = isLocal;
        if (audioListener) audioListener.enabled = isLocal;
        if (localRigRoot) localRigRoot.SetActive(isLocal);
    }
}
