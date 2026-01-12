using UnityEngine;

namespace Replay
{
    public interface IReplayPoseApplier
    {
        void ApplyPose(string trackId, Vector3 pos, Quaternion rot);
    }
}
