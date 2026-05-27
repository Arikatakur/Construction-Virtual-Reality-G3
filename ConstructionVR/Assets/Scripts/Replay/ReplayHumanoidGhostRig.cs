using UnityEngine;
using UnityEngine.Animations.Rigging;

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
        public Vector3 rootPositionOffset = new Vector3(0f, -1.45f, 0f);

        [Tooltip("Use only Y rotation from the head for the body facing direction.")]
        public bool rootYawOnly = true;

        [Header("Optional hand targets (for later IK)")]
        public Transform leftHandTarget;
        public Transform rightHandTarget;
        public Transform leftWristRotationTarget;
        public Transform rightWristRotationTarget;
        public Transform headTarget;

        [Header("Replay IK")]
        [Tooltip("When true, recorded hand tracks drive the avatar's existing Animation Rigging arm IK.")]
        public bool bindExistingArmRig = true;

        [Tooltip("Fallback local position for the left hand before the first replay hand frame arrives.")]
        public Vector3 leftHandIdleLocalPosition = new Vector3(-0.25f, 1.2f, 0.35f);

        [Tooltip("Fallback local position for the right hand before the first replay hand frame arrives.")]
        public Vector3 rightHandIdleLocalPosition = new Vector3(0.25f, 1.2f, 0.35f);

        [Header("Wrist Rotation Offsets")]
        public Vector3 maleLeftWristRotationEuler = new Vector3(90f, 90f, -10f);
        public Vector3 maleRightWristRotationEuler = new Vector3(-90f, 90f, -10f);
        public Vector3 femaleLeftWristRotationEuler = new Vector3(-90f, -170f, -90f);
        public Vector3 femaleRightWristRotationEuler = new Vector3(-270f, 170f, -90f);

        private bool _hasHeadPose;
        private Vector3 _headPos;
        private Quaternion _headRot;
        private bool _hasLeftHandPose;
        private bool _hasRightHandPose;
        private Vector3 _leftHandPos;
        private Quaternion _leftHandRot;
        private Vector3 _rightHandPos;
        private Quaternion _rightHandRot;
        private RigBuilder _rigBuilder;
        private Transform _leftWristRotationOffset;
        private Transform _rightWristRotationOffset;
        private int _avatarIndex = -1;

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

            if (bindExistingArmRig)
                BindArmRig();
        }

        public void SetAvatarIndex(int avatarIndex)
        {
            _avatarIndex = avatarIndex;

            if (bindExistingArmRig && animator != null)
                BindArmRig();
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
                    _hasLeftHandPose = true;
                    _leftHandPos = pos;
                    _leftHandRot = rot;
                    ApplyLeftHandPose(pos, rot);
                    break;

                case "Right":
                case "RightHand":
                    _hasRightHandPose = true;
                    _rightHandPos = pos;
                    _rightHandRot = rot;
                    ApplyRightHandPose(pos, rot);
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

            if (_hasLeftHandPose)
                ApplyLeftHandPose(_leftHandPos, _leftHandRot);
            else
                ApplyLeftHandPose(transform.TransformPoint(leftHandIdleLocalPosition), transform.rotation);

            if (_hasRightHandPose)
                ApplyRightHandPose(_rightHandPos, _rightHandRot);
            else
                ApplyRightHandPose(transform.TransformPoint(rightHandIdleLocalPosition), transform.rotation);
        }

        private void BindArmRig()
        {
            leftHandTarget ??= CreateReplayTarget("ReplayLeftHandTarget", leftHandIdleLocalPosition);
            rightHandTarget ??= CreateReplayTarget("ReplayRightHandTarget", rightHandIdleLocalPosition);
            leftWristRotationTarget ??= CreateReplayTarget("ReplayLeftWristRotationTarget", leftHandIdleLocalPosition);
            rightWristRotationTarget ??= CreateReplayTarget("ReplayRightWristRotationTarget", rightHandIdleLocalPosition);

            _leftWristRotationOffset = CreateOrUpdateWristOffset(
                _leftWristRotationOffset,
                leftWristRotationTarget,
                "ReplayLeftWristRotationOffset",
                GetLeftWristRotationEuler()
            );
            _rightWristRotationOffset = CreateOrUpdateWristOffset(
                _rightWristRotationOffset,
                rightWristRotationTarget,
                "ReplayRightWristRotationOffset",
                GetRightWristRotationEuler()
            );

            BindTwoBoneIk("LeftArmIK", leftHandTarget);
            BindTwoBoneIk("RightArmIK", rightHandTarget);
            BindRotationConstraint("LeftHandRotationConstraint", _leftWristRotationOffset);
            BindRotationConstraint("RightHandRotationConstraint", _rightWristRotationOffset);

            _rigBuilder = GetComponentInChildren<RigBuilder>(true);
            if (_rigBuilder != null && isActiveAndEnabled)
            {
                _rigBuilder.Clear();
                _rigBuilder.Build();
            }
        }

        private void ApplyLeftHandPose(Vector3 pos, Quaternion rot)
        {
            ApplyHandPose(leftHandTarget, pos, rot);
            ApplyHandPose(leftWristRotationTarget, pos, rot);
        }

        private void ApplyRightHandPose(Vector3 pos, Quaternion rot)
        {
            ApplyHandPose(rightHandTarget, pos, rot);
            ApplyHandPose(rightWristRotationTarget, pos, rot);
        }

        private void ApplyHandPose(Transform target, Vector3 pos, Quaternion rot)
        {
            if (target != null)
                target.SetPositionAndRotation(pos, rot);
        }

        private Transform CreateReplayTarget(string targetName, Vector3 localPosition)
        {
            var target = new GameObject(targetName).transform;
            target.SetParent(transform, false);
            target.localPosition = localPosition;
            target.localRotation = Quaternion.identity;
            return target;
        }

        private void BindTwoBoneIk(string objectName, Transform target)
        {
            var constraint = FindConstraintByObjectName<TwoBoneIKConstraint>(objectName);
            if (constraint == null) return;

            ref var data = ref constraint.data;
            data.target = target;
            data.targetPositionWeight = 1f;
            data.targetRotationWeight = 0f;
            data.maintainTargetPositionOffset = false;
            data.maintainTargetRotationOffset = false;
            constraint.weight = 1f;
            constraint.enabled = true;
        }

        private void BindRotationConstraint(string objectName, Transform target)
        {
            var constraint = FindConstraintByObjectName<MultiRotationConstraint>(objectName);
            if (constraint == null) return;

            var sources = new WeightedTransformArray(1);
            sources[0] = new WeightedTransform(target, 1f);

            ref var data = ref constraint.data;
            data.sourceObjects = sources;
            data.constrainedXAxis = true;
            data.constrainedYAxis = true;
            data.constrainedZAxis = true;
            data.maintainOffset = false;
            constraint.weight = 1f;
            constraint.enabled = true;
        }

        private T FindConstraintByObjectName<T>(string objectName) where T : Component
        {
            foreach (var constraint in GetComponentsInChildren<T>(true))
            {
                if (constraint.gameObject.name == objectName)
                    return constraint;
            }

            return null;
        }

        private Transform CreateOrUpdateWristOffset(
            Transform existing,
            Transform parent,
            string targetName,
            Vector3 localEuler
        )
        {
            if (existing == null)
            {
                existing = new GameObject(targetName).transform;
                existing.SetParent(parent, false);
            }

            existing.localPosition = Vector3.zero;
            existing.localRotation = Quaternion.Euler(localEuler);
            existing.localScale = Vector3.one;
            return existing;
        }

        private Vector3 GetLeftWristRotationEuler()
        {
            return _avatarIndex == 1 ? femaleLeftWristRotationEuler : maleLeftWristRotationEuler;
        }

        private Vector3 GetRightWristRotationEuler()
        {
            return _avatarIndex == 1 ? femaleRightWristRotationEuler : maleRightWristRotationEuler;
        }
    }
}
