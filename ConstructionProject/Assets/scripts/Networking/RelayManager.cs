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
        Debug.Log("[RelayTest] Starting...");
        transport = GetComponent<UnityTransport>();

        await InitServices();
        await TestRelayHost();
    }

    private async Task InitServices()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();

        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();

        Debug.Log("[RelayTest] Services ready.");
    }

    private async Task TestRelayHost()
    {
        try
        {
            Debug.Log("[RelayTest] Creating Relay allocation...");
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);

            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            Debug.Log($"[RelayTest] Relay Allocation success. Join code = {joinCode}");

            transport.SetRelayServerData(
                allocation.RelayServer.IpV4,
                (ushort)allocation.RelayServer.Port,
                allocation.AllocationIdBytes,
                allocation.Key,
                allocation.ConnectionData,
                allocation.ConnectionData,
                true
            );

            Debug.Log("[RelayTest] Configured transport. Starting host...");
            NetworkManager.Singleton.StartHost();

            Debug.Log("[RelayTest] Host started.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[RelayTest] ERROR: " + e.Message);
        }
    }
}
