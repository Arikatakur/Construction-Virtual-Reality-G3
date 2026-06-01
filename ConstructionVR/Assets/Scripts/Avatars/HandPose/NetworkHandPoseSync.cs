using System;
using Unity.Netcode;
using UnityEngine;

namespace ConstructionVR.HandPose
{
    /// <summary>
    /// Replicates controller-driven finger poses across the network with Netcode for GameObjects.
    ///
    /// Instead of streaming dozens of per-joint euler angles (what the template's
    /// XRHandPoseReplicator does for hand-tracking), this sends only SIX bytes total:
    /// trigger / grip / thumb per hand, quantized to 0..255. The remote Animator's blend
    /// trees expand those three numbers back into a full finger pose, so every player sees
    /// the same wrap, the same trigger-finger motion, and the same thumb behaviour.
    ///
    /// Owner  : reads the two LOCAL <see cref="ControllerDrivenHand"/> sources and publishes.
    /// Remotes: read the NetworkVariable and feed the AVATAR hand Animators via ApplyReplicated.
    /// </summary>
    [DisallowMultipleComponent]
    public class NetworkHandPoseSync : NetworkBehaviour
    {
        [Header("Local source (owner reads these — the rig hands)")]
        [SerializeField] ControllerDrivenHand m_LocalLeft;
        [SerializeField] ControllerDrivenHand m_LocalRight;

        [Header("Replicated target (remotes drive these — the avatar hands)")]
        [SerializeField] ControllerDrivenHand m_AvatarLeft;
        [SerializeField] ControllerDrivenHand m_AvatarRight;

        [Tooltip("Only resend when a value changes by more than this (0..1). Saves bandwidth on idle hands.")]
        [SerializeField, Range(0f, 0.2f)] float m_SendThreshold = 1f / 255f;

        readonly NetworkVariable<HandsPose> m_Pose = new(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        HandsPose m_LastSent;

        void Update()
        {
            if (!IsSpawned) return;

            if (IsOwner)
            {
                var current = new HandsPose
                {
                    LTrigger = Quantize(m_LocalLeft ? m_LocalLeft.Trigger : 0f),
                    LGrip = Quantize(m_LocalLeft ? m_LocalLeft.Grip : 0f),
                    LThumb = Quantize(m_LocalLeft ? m_LocalLeft.Thumb : 0f),
                    RTrigger = Quantize(m_LocalRight ? m_LocalRight.Trigger : 0f),
                    RGrip = Quantize(m_LocalRight ? m_LocalRight.Grip : 0f),
                    RThumb = Quantize(m_LocalRight ? m_LocalRight.Thumb : 0f),
                };

                if (Changed(current, m_LastSent))
                {
                    m_Pose.Value = current;
                    m_LastSent = current;
                }
            }
            else
            {
                var p = m_Pose.Value;
                if (m_AvatarLeft)
                    m_AvatarLeft.ApplyReplicated(Dequantize(p.LTrigger), Dequantize(p.LGrip), Dequantize(p.LThumb));
                if (m_AvatarRight)
                    m_AvatarRight.ApplyReplicated(Dequantize(p.RTrigger), Dequantize(p.RGrip), Dequantize(p.RThumb));
            }
        }

        bool Changed(HandsPose a, HandsPose b)
        {
            int threshold = Mathf.Max(1, Mathf.RoundToInt(m_SendThreshold * 255f));
            return Math.Abs(a.LTrigger - b.LTrigger) >= threshold
                || Math.Abs(a.LGrip - b.LGrip) >= threshold
                || Math.Abs(a.LThumb - b.LThumb) >= threshold
                || Math.Abs(a.RTrigger - b.RTrigger) >= threshold
                || Math.Abs(a.RGrip - b.RGrip) >= threshold
                || Math.Abs(a.RThumb - b.RThumb) >= threshold;
        }

        static byte Quantize(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
        static float Dequantize(byte b) => b / 255f;

        /// <summary>Six bytes on the wire: trigger/grip/thumb per hand.</summary>
        struct HandsPose : INetworkSerializable, IEquatable<HandsPose>
        {
            public byte LTrigger, LGrip, LThumb;
            public byte RTrigger, RGrip, RThumb;

            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref LTrigger);
                s.SerializeValue(ref LGrip);
                s.SerializeValue(ref LThumb);
                s.SerializeValue(ref RTrigger);
                s.SerializeValue(ref RGrip);
                s.SerializeValue(ref RThumb);
            }

            public bool Equals(HandsPose o) =>
                LTrigger == o.LTrigger && LGrip == o.LGrip && LThumb == o.LThumb &&
                RTrigger == o.RTrigger && RGrip == o.RGrip && RThumb == o.RThumb;

            public override bool Equals(object obj) => obj is HandsPose o && Equals(o);
            public override int GetHashCode() =>
                HashCode.Combine(LTrigger, LGrip, LThumb, RTrigger, RGrip, RThumb);
        }
    }
}
