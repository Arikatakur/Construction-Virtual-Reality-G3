using Unity.Netcode;
using UnityEngine;

public class PlayerNetwork : NetworkBehaviour
{
    [Header("Mode")]
    [Tooltip("Set true for VR builds/players, false for desktop.")]
    public bool isVrPlayer = true;

    [Header("Avatar visible to others")]
    [Tooltip("Visual avatar (body / hands mesh) that remote players see.")]
    public GameObject remoteAvatar;

    [Header("Desktop setup")]
    public Camera desktopCamera;
    public AudioListener desktopListener;
    public DesktopDebugController desktopController;

    [Header("VR setup")]
    [Tooltip("Root of the XR rig (parent above XR Origin). NOT networked.")]
    public Transform xrRigRoot;

    [Tooltip("Main VR camera under XR Origin/Camera Offset.")]
    public Camera vrCamera;

    [Tooltip("Audio listener on the VR camera.")]
    public AudioListener vrListener;

    [Header("Spawns (world coordinates)")]
    [SerializeField]
    private Vector3 hostSpawn  = new Vector3(-48.28f, 2.2f, -195.51f);

    [SerializeField]
    private Vector3 clientSpawn = new Vector3(-48.28f, 2.2f, -197f);

    public override void OnNetworkSpawn()
    {
        Debug.Log($"PlayerNetwork Spawned | IsOwner={IsOwner}, " +
                  $"IsLocalPlayer={IsLocalPlayer}, IsServer={IsServer}, " +
                  $"OwnerClientId={OwnerClientId}, LocalClientId={NetworkManager.Singleton.LocalClientId}");

        // Server sets initial spawn of the NetworkObject root.
        if (IsServer)
        {
            transform.position = (OwnerClientId == NetworkManager.Singleton.LocalClientId)
                ? hostSpawn
                : clientSpawn;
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
        // Local player should not see their own remote avatar.
        if (remoteAvatar != null)
            remoteAvatar.SetActive(false);

        if (isVrPlayer)
            ActivateVR();
        else
            ActivateDesktop();
    }

    private void SetupRemotePlayer()
    {
        // Remote players never use our cameras / controllers / XR rig.
        if (desktopCamera != null)   desktopCamera.enabled   = false;
        if (desktopListener != null) desktopListener.enabled = false;

        if (vrCamera != null)        vrCamera.enabled        = false;
        if (vrListener != null)      vrListener.enabled      = false;

        if (desktopController != null)
            desktopController.enabled = false;

        if (xrRigRoot != null)
            xrRigRoot.gameObject.SetActive(false);

        // They only see the avatar.
        if (remoteAvatar != null)
            remoteAvatar.SetActive(true);
    }

    private void ActivateDesktop()
    {
        if (xrRigRoot != null)
            xrRigRoot.gameObject.SetActive(false);

        if (vrCamera != null)   vrCamera.enabled   = false;
        if (vrListener != null) vrListener.enabled = false;

        if (desktopCamera != null)   desktopCamera.enabled   = true;
        if (desktopListener != null) desktopListener.enabled = true;

        if (desktopController != null)
            desktopController.enabled = true;
    }

    private void ActivateVR()
    {
        // XR rig ON and reset its local offset so it matches the network root.
        if (xrRigRoot != null)
        {
            xrRigRoot.gameObject.SetActive(true);
            xrRigRoot.localPosition = Vector3.zero;
            xrRigRoot.localRotation = Quaternion.identity;
        }

        if (vrCamera != null)   vrCamera.enabled   = true;
        if (vrListener != null) vrListener.enabled = true;

        if (desktopCamera != null)   desktopCamera.enabled   = false;
        if (desktopListener != null) desktopListener.enabled = false;

        if (desktopController != null)
            desktopController.enabled = false;
    }
}
