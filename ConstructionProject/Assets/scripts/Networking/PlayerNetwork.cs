using Unity.Netcode;
using UnityEngine;

public class PlayerNetwork : NetworkBehaviour
{
    [Header("VR Rig")]
    public GameObject cameraOffset;

    [Header("Cameras")]
    public Camera vrCamera;
    public Camera desktopCamera;
    public AudioListener vrListener;
    public AudioListener desktopListener;

    private static readonly Vector3 HostSpawn = new Vector3(-48.28f, 2.2f, -195.51f);
    private static readonly Vector3 ClientSpawn = new Vector3(-48.28f, 2.2f, -197f);

    public override void OnNetworkSpawn()
    {
        Debug.Log("PlayerNetwork Spawned: " +
                  "IsOwner=" + IsOwner +
                  ", IsLocalPlayer=" + IsLocalPlayer +
                  ", IsServer=" + IsServer +
                  ", OwnerClientId=" + OwnerClientId +
                  ", LocalClientId=" + NetworkManager.Singleton.LocalClientId);

        // SERVER chooses spawn position ONCE → does not control movement after
        if (IsServer)
        {
            transform.position =
                (OwnerClientId == NetworkManager.Singleton.LocalClientId)
                ? HostSpawn
                : ClientSpawn;
        }

        if (IsOwner)
        {
            EnableLocalView();
            Invoke(nameof(ConfirmLocalCamera), 0.1f);
        }
        else
        {
            DisableAllCameras();
        }
    }

    private void EnableLocalView()
    {
        cameraOffset.SetActive(false);

        vrCamera.enabled = false;
        vrListener.enabled = false;

        desktopCamera.enabled = true;
        desktopListener.enabled = true;
    }

    private void DisableAllCameras()
    {
        cameraOffset.SetActive(false);

        vrCamera.enabled = false;
        vrListener.enabled = false;

        desktopCamera.enabled = false;
        desktopListener.enabled = false;
    }

    private void ConfirmLocalCamera()
    {
        // Ensures camera is active after network sync
        desktopCamera.enabled = true;
        desktopListener.enabled = true;
    }
}
