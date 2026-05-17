using System.Linq;
using Unity.Netcode;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using XRMultiplayer;

public class ConstructionCityOnlineSceneBootstrap : MonoBehaviour
{
    [Header("Spawns")]
    [SerializeField] Transform offlineSpawn;
    [SerializeField] Transform[] onlineSpawnPoints;

    [Header("XR")]
    [SerializeField] XROrigin xrOrigin;
    [SerializeField] TeleportationProvider teleportationProvider;
    [SerializeField] bool disableSceneCameras = true;

    void Start()
    {
        if (xrOrigin == null)
            xrOrigin = FindFirstObjectByType<XROrigin>();

        if (teleportationProvider == null && xrOrigin != null)
            teleportationProvider = xrOrigin.GetComponentInChildren<TeleportationProvider>(true);

        if (disableSceneCameras)
            DisableNonXrMainCameras();

        MoveToSpawn(offlineSpawn);

        if (XRINetworkGameManager.Instance != null)
        {
            XRINetworkGameManager.Connected.Subscribe(OnConnectedChanged);
            OnConnectedChanged(XRINetworkGameManager.Connected.Value);
        }
    }

    void OnDestroy()
    {
        if (XRINetworkGameManager.Instance != null)
            XRINetworkGameManager.Connected.Unsubscribe(OnConnectedChanged);
    }

    void OnConnectedChanged(bool connected)
    {
        MoveToSpawn(connected ? GetOnlineSpawn() : offlineSpawn);
    }

    Transform GetOnlineSpawn()
    {
        if (onlineSpawnPoints == null || onlineSpawnPoints.Length == 0)
            return offlineSpawn;

        ulong clientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        return onlineSpawnPoints[(int)(clientId % (ulong)onlineSpawnPoints.Length)];
    }

    void MoveToSpawn(Transform spawn)
    {
        if (spawn == null || xrOrigin == null)
            return;

        if (teleportationProvider != null)
        {
            var request = new TeleportRequest
            {
                destinationPosition = spawn.position,
                destinationRotation = spawn.rotation
            };

            if (teleportationProvider.QueueTeleportRequest(request))
                return;
        }

        xrOrigin.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
    }

    void DisableNonXrMainCameras()
    {
        var xrCameras = xrOrigin != null
            ? xrOrigin.GetComponentsInChildren<Camera>(true)
            : Enumerable.Empty<Camera>();

        foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (xrCameras.Contains(camera))
                continue;

            if (camera.CompareTag("MainCamera"))
                camera.gameObject.SetActive(false);
        }
    }
}
