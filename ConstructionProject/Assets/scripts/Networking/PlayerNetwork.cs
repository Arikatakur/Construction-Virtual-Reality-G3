using Unity.Netcode;
using UnityEngine;

public class PlayerNetwork : NetworkBehaviour
{
    [Header("Mode")]
    [Tooltip("Set true for VR builds/players, false for desktop.")]
    public bool isVrPlayer = false;

    [Header("Root & Avatar")]
    [Tooltip("Visual avatar that remote players see (head/body/hands mesh).")]
    public GameObject remoteAvatar; // enable only for non-owners

    [Header("Desktop")]
    public Camera desktopCamera;
    public AudioListener desktopListener;
    public DesktopDebugController desktopController;

    [Header("VR")]
    [Tooltip("Root of the XR Rig (XR Origin / XR Rig parent). NOT networked.")]
    public GameObject xrRigRoot;
    public Camera vrCamera;
    public AudioListener vrListener;

    private static readonly Vector3 HostSpawn  = new Vector3(-48.28f, 2.2f, -195.51f);
    private static readonly Vector3 ClientSpawn = new Vector3(-48.28f, 2.2f, -197f);

    public override void OnNetworkSpawn()
    {
        Debug.Log("PlayerNetwork Spawned: " +
                  "IsOwner=" + IsOwner +
                  ", IsLocalPlayer=" + IsLocalPlayer +
                  ", IsServer=" + IsServer +
                  ", OwnerClientId=" + OwnerClientId +
                  ", LocalClientId=" + NetworkManager.Singleton.LocalClientId);

        // Server assigns spawn positions ONCE. Movement after that is owner-authoritative.
        if (IsServer)
        {
            transform.position =
                (OwnerClientId == NetworkManager.Singleton.LocalClientId)
                ? HostSpawn
                : ClientSpawn;
        }

        if (IsOwner)
        {
            SetupLocalPlayer();
        }
        else
        {
            SetupRemotePlayer();
        }
    }

    private void SetupLocalPlayer()
    {
        // Owner should NOT see their own remote avatar.
        if (remoteAvatar != null)
            remoteAvatar.SetActive(false);

        // Desktop vs VR
        if (isVrPlayer)
        {
            ActivateVR();
        }
        else
        {
            ActivateDesktop();
        }
    }

    private void SetupRemotePlayer()
    {
        // Remote players never use our cameras or controllers.
        if (desktopCamera != null) desktopCamera.enabled = false;
        if (desktopListener != null) desktopListener.enabled = false;

        if (vrCamera != null) vrCamera.enabled = false;
        if (vrListener != null) vrListener.enabled = false;

        if (desktopController != null)
            desktopController.enabled = false;

        if (xrRigRoot != null)
            xrRigRoot.SetActive(false);

        // They just see the avatar.
        if (remoteAvatar != null)
            remoteAvatar.SetActive(true);
    }

    private void ActivateDesktop()
    {
        if (xrRigRoot != null)
            xrRigRoot.SetActive(false);

        if (vrCamera != null) vrCamera.enabled = false;
        if (vrListener != null) vrListener.enabled = false;

        if (desktopCamera != null) desktopCamera.enabled = true;
        if (desktopListener != null) desktopListener.enabled = true;

        if (desktopController != null)
            desktopController.enabled = true;
    }

    private void ActivateVR()
    {
        if (xrRigRoot != null)
            xrRigRoot.SetActive(true);

        // VR camera + audio ON
        if (vrCamera != null) vrCamera.enabled = true;
        if (vrListener != null) vrListener.enabled = true;

        // Desktop camera OFF
        if (desktopCamera != null) desktopCamera.enabled = false;
        if (desktopListener != null) desktopListener.enabled = false;

        if (desktopController != null)
            desktopController.enabled = false;
    }
}
