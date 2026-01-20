using UnityEngine;

namespace Replay
{
    public enum ReplayTrackType
    {
        Head,
        LeftHand,
        RightHand,
        Object // e.g., tools or other interactable objects
    }

    public class ReplayTrack : MonoBehaviour
    {

        public bool recordable = true;

        
        [Header("Identity")]
        public string participantId = "P0";   // set at runtime per player
        public ReplayTrackType trackType = ReplayTrackType.Head;

        [Tooltip("Unique id for this track within the participant. Example: Head/Left/Right")]
        public string trackId = "Head";

        public string FullId => $"{participantId}:{trackId}";
    }
}
