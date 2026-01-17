using System;

namespace Replay
{
    public enum ReplayEventType
    {
        JoinTeleportSpot,
        LeaveTeleportSpot,
        UIButtonClick
    }

    [Serializable]
    public struct ReplayEvent
    {
        public float t;
        public string participantId;
        public ReplayEventType type;
        public string targetId;
    }

    [Serializable]
    public class ReplayEventList
    {
        public ReplayEvent[] events;
    }
}
