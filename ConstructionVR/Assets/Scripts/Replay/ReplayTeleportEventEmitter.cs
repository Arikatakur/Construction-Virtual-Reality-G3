using UnityEngine;

namespace Replay
{
    public class ReplayTeleportEventEmitter : MonoBehaviour
    {
        public ReplayEventId target; // assign MeetingRoom spot (with ReplayEventId)

        public void JoinTeleportSpot()
        {
            var mgr = ReplayManager.Instance;
            if (mgr != null && mgr.recorder != null && mgr.recorder.IsRecording && target != null)
            {
                mgr.recorder.AddEvent(new ReplayEvent
                {
                    t = mgr.recorder.RecordingTime,
                    participantId = mgr.ParticipantId,
                    type = ReplayEventType.JoinTeleportSpot,
                    targetId = target.id
                });
            }

            SendMessage("JoinTeleportSpot_Original", SendMessageOptions.DontRequireReceiver);
        }

        public void LeaveTeleportSpot()
        {
            var mgr = ReplayManager.Instance;
            if (mgr != null && mgr.recorder != null && mgr.recorder.IsRecording && target != null)
            {
                mgr.recorder.AddEvent(new ReplayEvent
                {
                    t = mgr.recorder.RecordingTime,
                    participantId = mgr.ParticipantId,
                    type = ReplayEventType.LeaveTeleportSpot,
                    targetId = target.id
                });
            }

            SendMessage("LeaveTeleportSpot_Original", SendMessageOptions.DontRequireReceiver);
        }
    }
}
