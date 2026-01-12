using UnityEngine;

namespace Replay
{
public class ReplayGhostRig : MonoBehaviour, IReplayPoseApplier
    {
        public Transform head;
        public Transform leftHand;
        public Transform rightHand;

        public void ApplyPose(string trackId, Vector3 pos, Quaternion rot)
        {
            switch (trackId)
            {
                case "Head": if (head) { head.SetPositionAndRotation(pos, rot); } break;
                case "Left": if (leftHand) { leftHand.SetPositionAndRotation(pos, rot); } break;
                case "Right": if (rightHand) { rightHand.SetPositionAndRotation(pos, rot); } break;
            }
        }
    }
}
