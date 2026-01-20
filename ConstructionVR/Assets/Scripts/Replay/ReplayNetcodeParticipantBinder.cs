using Unity.Netcode;
using UnityEngine;

namespace Replay
{
    public class ReplayNetcodeParticipantBinder : NetworkBehaviour
    {
        public override void OnNetworkSpawn()
        {
            string pid = OwnerClientId.ToString();

            foreach (var t in GetComponentsInChildren<ReplayTrack>(true))
                t.participantId = pid;

            Debug.Log($"[Replay] Bound participantId={pid} on {gameObject.name}");
        }
    }
}
