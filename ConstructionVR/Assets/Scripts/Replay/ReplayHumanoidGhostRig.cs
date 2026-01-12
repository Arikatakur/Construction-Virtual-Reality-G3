using UnityEngine;

namespace Replay
{
    public class ReplayHumanoidGhostRig : MonoBehaviour, IReplayPoseApplier
    {
        [Header("Avatar")]
        public Animator animator;

        [Header("Root follow")]
        [Tooltip("Where the avatar root should be relative to the headset position.")]
        public Vector3 rootPositionOffset = new Vector3(0f, -1.6f, 0f);

        [Tooltip("Apply only Y (yaw) from head rotation to the body root.")]
        public bool rootYawOnly = true;

        [Header("Bone rotation offsets (optional)")]
        public Quaternion headRotOffset = Quaternion.identity;
        public Quaternion leftHandRotOffset = Quaternion.identity;
        public Quaternion rightHandRotOffset = Quaternion.identity;

        private Transform _headBone;
        private Transform _leftHandBone;
        private Transform _rightHandBone;

        private bool _hasHeadPose;
        private Vector3 _headPos;
        private Quaternion _headRot;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>(true);

            if (animator == null || !animator.isHuman)
            {
                Debug.LogError("[ReplayHumanoidGhostRig] Animator missing or avatar is not Humanoid.");
                return;
            }

            // Important: initialize bind pose before disabling Animator
            animator.Rebind();
            animator.Update(0f);
            animator.enabled = false;

            _headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            _leftHandBone = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            _rightHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);

            if (_headBone == null) Debug.LogWarning("[ReplayHumanoidGhostRig] Head bone not found.");
            if (_leftHandBone == null) Debug.LogWarning("[ReplayHumanoidGhostRig] LeftHand bone not found.");
            if (_rightHandBone == null) Debug.LogWarning("[ReplayHumanoidGhostRig] RightHand bone not found.");
        }

        public void ApplyPose(string trackId, Vector3 pos, Quaternion rot)
        {
            // Store head pose so LateUpdate can position the root once per frame
            if (trackId == "Head")
            {
                _hasHeadPose = true;
                _headPos = pos;
                _headRot = rot;
            }

            // Rotate bones only (do NOT set positions)
            switch (trackId)
            {
                case "Head":
                    if (_headBone != null) _headBone.rotation = rot * headRotOffset;
                    break;

                case "Left":
                    if (_leftHandBone != null) _leftHandBone.rotation = rot * leftHandRotOffset;
                    break;

                case "Right":
                    if (_rightHandBone != null) _rightHandBone.rotation = rot * rightHandRotOffset;
                    break;
            }
        }

        private void LateUpdate()
        {
            if (!_hasHeadPose) return;

            // Move the whole avatar to follow the recorded headset
            if (rootYawOnly)
            {
                float yaw = _headRot.eulerAngles.y;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            else
            {
                transform.rotation = _headRot;
            }

            transform.position = _headPos + rootPositionOffset;
        }
    }
}
