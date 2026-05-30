using Unity.Netcode;
using UnityEngine;

public class NetworkMovableObject : NetworkBehaviour
{
    public void RequestMove(Vector3 targetPosition)
    {
        // Local fallback if multiplayer is not running
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned)
        {
            if (ConstructionObjectNetworkRegistry.TryRequestSyncedMove(transform, targetPosition))
                return;

            transform.position = targetPosition;
            return;
        }

        // Immediate local prediction so the user sees movement instantly
        transform.position = targetPosition;

        // If host/server, apply and broadcast directly
        if (IsServer)
        {
            ApplyMove(targetPosition);
            ApplyMoveClientRpc(targetPosition);
            return;
        }

        // If client, ask server
        MoveObjectServerRpc(targetPosition);
    }

    [ServerRpc(RequireOwnership = false)]
    private void MoveObjectServerRpc(Vector3 targetPosition)
    {
        ApplyMove(targetPosition);
        ApplyMoveClientRpc(targetPosition);
    }

    [ClientRpc]
    private void ApplyMoveClientRpc(Vector3 targetPosition)
    {
        ApplyMove(targetPosition);
    }

    private void ApplyMove(Vector3 targetPosition)
    {
        transform.position = targetPosition;
    }
}
