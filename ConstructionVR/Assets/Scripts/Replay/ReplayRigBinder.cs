using UnityEngine;

namespace Replay
{
    public class ReplayRigBinder : MonoBehaviour
    {
        [Tooltip("All ReplayTrack components under this player rig.")]
        public ReplayTrack[] tracks;

        public void BindParticipant(string participantId)
        {
            if (tracks == null || tracks.Length == 0)
                tracks = GetComponentsInChildren<ReplayTrack>(includeInactive: true);

            foreach (var t in tracks)
                t.participantId = participantId;
        }
    }
}
