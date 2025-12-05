using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using System.Threading.Tasks;

public class RelayTestManager : MonoBehaviour
{
    async void Start()
    {
        Debug.Log("Initializing Unity Services...");
        await UnityServices.InitializeAsync();

        Debug.Log("Unity Services initialized.");

        await SignIn();
        await TestRelay();
    }

    private async Task SignIn()
    {
        if (!AuthenticationService.Instance.IsSignedIn)
        {
            Debug.Log("Signing in anonymously...");
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
            Debug.Log("Signed in successfully!");
        }
        else
        {
            Debug.Log("Already signed in!");
        }
    }

    private async Task TestRelay()
    {
        try
        {
            Debug.Log("Requesting Relay allocation...");
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(4);

            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

            Debug.Log("Relay allocation SUCCESS.");
            Debug.Log("JOIN CODE: " + joinCode);
        }
        catch (RelayServiceException e)
        {
            Debug.LogError("Relay ERROR: " + e.Message);
        }
    }
}
