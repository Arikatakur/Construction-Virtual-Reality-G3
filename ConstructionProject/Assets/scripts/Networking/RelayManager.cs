using System.Threading.Tasks;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

public class RelayManager : MonoBehaviour
{
    [SerializeField] private int maxConnections = 5;

    private UnityTransport transport;

    private async void Start()
    {
        Debug.Log("[Relay] Initializing...");
        transport = GetComponent<UnityTransport>();

        await InitUnityServices();
        await StartRelayHost();
    }

    private async Task InitUnityServices()
    {
        Debug.Log("[Relay] Initializing Unity Services...");
        await UnityServices.InitializeAsync();

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            Debug.Log("[Relay] Signing in anonymously...");
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        Debug.Log("[Relay] Unity Services ready + Authenticated.");
    }

    private async Task StartRelayHost()
    {
        try
        {
            Debug.Log("[Relay] Creating allocation...");
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);

            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            Debug.Log($"[Relay] Allocation success! Join code: {joinCode}");

            // Correct relay transport setup for your Unity Transport version
            transport.SetRelayServerData(
                allocation.RelayServer.IpV4,
                (ushort)allocation.RelayServer.Port,
                allocation.AllocationIdBytes,
                allocation.Key,
                allocation.ConnectionData,
                allocation.ConnectionData,
                true
            );

            Debug.Log("[Relay] Starting NGO Host...");
            await Task.Delay(100); // small wait to let transport initialize
            NetworkManager.Singleton.StartHost();

            Debug.Log("[Relay] Host started successfully.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Relay] ERROR: " + e.Message);
        }
    }
}
