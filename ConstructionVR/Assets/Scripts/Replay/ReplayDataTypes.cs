using System;
using System.Collections.Generic;
using UnityEngine;

namespace Replay
{

    [Serializable]
    public class ReplayParticipantInfo
    {
        public string participantId;
        public string displayName;
        public int avatarIndex = -1;
    }

    [Serializable]
    public class ReplaySessionHeader
    {
        public string sessionId;
        public string createdUtc;
        public float sampleInterval;
        public List<string> trackFullIds = new();
        public List<ReplayParticipantInfo> participants = new();
    }

    [System.Serializable]
    public struct BoolFrame
    {
        public float t;
        public bool value;
        public BoolFrame(float t, bool v) { this.t = t; value = v; }
    }

    // One pose sample
    public struct PoseFrame
    {
        public float t;              // seconds since start
        public Vector3 pos;
        public Quaternion rot;

        public PoseFrame(float t, Vector3 pos, Quaternion rot)
        {
            this.t = t;
            this.pos = pos;
            this.rot = rot;
        }
    }
}
