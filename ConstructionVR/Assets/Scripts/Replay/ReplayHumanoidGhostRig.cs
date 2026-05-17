using UnityEngine;

namespace Replay
{
    // Humanoid ghost that keeps Animator enabled (human-looking),
    // follows recorded head movement for root position/yaw,
    // and does NOT directly overwrite humanoid bones (prevents T-pose / twisting).
    public class ReplayHumanoidGhostRig : MonoBehaviour, IReplayPoseApplier
    {
        [Header("Avatar")]
        public Animator animator;

        [Header("Root follow")]
        [Tooltip("Offset from recorded head position to place the avatar root on the floor.")]
        public Vector3 rootPositionOffset = new Vector3(0f, -1.6f, 0f);

        [Tooltip("Use only Y rotation from the head for the body facing direction.")]
        public bool rootYawOnly = true;

        [Header("Optional hand targets (for later IK)")]
        public Transform leftHandTarget;
        public Transform rightHandTarget;
        public Transform headTarget;

        private bool _hasHeadPose;
        private Vector3 _headPos;
        private Quaternion _headRot;

        private void Awake()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);

            if (animator == null)
            {
                Debug.LogError("[ReplayHumanoidGhostRig] Animator missing on ghost prefab.");
                return;
            }

            // Keep animator ON so the avatar looks human.
            animator.Rebind();
            animator.Update(0f);
            animator.enabled = true;
            animator.applyRootMotion = false; // replay drives root transform
        }

        // Called by ReplayPlayback each frame for each track ("Head", "Left", "Right")
        public void ApplyPose(string trackId, Vector3 pos, Quaternion rot)
        {
            switch (trackId)
            {
                case "Head":
                    _hasHeadPose = true;
                    _headPos = pos;
                    _headRot = rot;

                    // Optional: drive a head IK target if you add Animation Rigging later
                    if (headTarget != null)
                    {
                        headTarget.position = pos;
                        headTarget.rotation = rot;
                    }
                    break;

                case "Left":
                case "LeftHand":
                    if (leftHandTarget != null)
                    {
                        leftHandTarget.position = pos;
                        leftHandTarget.rotation = rot;
                    }
                    break;

                case "Right":
                case "RightHand":
                    if (rightHandTarget != null)
                    {
                        rightHandTarget.position = pos;
                        rightHandTarget.rotation = rot;
                    }
                    break;
            }

            // IMPORTANT:
            // Do not set humanoid bone rotations here. Animator should control the body.
            // Hands/head posing should be done via IK targets (Animation Rigging) later.
        }

        private void LateUpdate()
        {
            if (!_hasHeadPose) return;

            // Face direction from head yaw (human-like)
            if (rootYawOnly)
            {
                float yaw = _headRot.eulerAngles.y;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            else
            {
                transform.rotation = _headRot;
            }

            // Place avatar root relative to head position (human height)
            transform.position = _headPos + rootPositionOffset;
        }
    }
}
