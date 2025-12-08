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

    private async void Awake()
    {
        transport = GetComponent<UnityTransport>();
        await InitUnityServices();
    }

    private async Task InitUnityServices()
    {
        if (UnityServices.State == ServicesInitializationState.Uninitialized)
            await UnityServices.InitializeAsync();

        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    public async Task<string> CreateRelayHost()
    {
        Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);

        transport.SetRelayServerData(
            allocation.RelayServer.IpV4,
            (ushort)allocation.RelayServer.Port,
            allocation.AllocationIdBytes,
            allocation.Key,
            allocation.ConnectionData,
            allocation.ConnectionData,
            true
        );

        // IMPORTANT FIX
        await Task.Yield();

        NetworkManager.Singleton.StartHost();
        return await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
    }

    public async Task JoinRelayAsClient(string joinCode)
    {
        JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);

        transport.SetRelayServerData(
            joinAllocation.RelayServer.IpV4,
            (ushort)joinAllocation.RelayServer.Port,
            joinAllocation.AllocationIdBytes,
            joinAllocation.Key,
            joinAllocation.ConnectionData,
            joinAllocation.HostConnectionData,
            true
        );

        // IMPORTANT FIX
        await Task.Yield();

        NetworkManager.Singleton.StartClient();
    }
}
