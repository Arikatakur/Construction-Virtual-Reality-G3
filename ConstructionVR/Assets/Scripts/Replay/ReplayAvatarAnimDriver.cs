using UnityEngine;

namespace Replay
{
    public class ReplayAvatarAnimDriver : MonoBehaviour
    {
        public Animator animator;

        [Header("Parameter names (use the one your controller has)")]
        public string speedParam = "Speed";
        public string moveSpeedParam = "MoveSpeed";
        public string velocityParam = "Velocity";
        public string isWalkingParam = "IsWalking";

        [Header("Tuning")]
        public float smooth = 12f;
        public float walkThreshold = 0.10f;   // meters/sec
        public float maxSpeed = 2.0f;         // clamp

        private Vector3 _lastPos;
        private float _smoothedSpeed;

        private int _speedHash, _moveSpeedHash, _velocityHash, _isWalkingHash;
        private bool _hasSpeed, _hasMoveSpeed, _hasVelocity, _hasIsWalking;

        private void Awake()
        {
            if (!animator) animator = GetComponentInChildren<Animator>(true);
            _lastPos = transform.position;

            _speedHash = Animator.StringToHash(speedParam);
            _moveSpeedHash = Animator.StringToHash(moveSpeedParam);
            _velocityHash = Animator.StringToHash(velocityParam);
            _isWalkingHash = Animator.StringToHash(isWalkingParam);

            // Detect which parameters exist on this controller
            if (animator)
            {
                foreach (var p in animator.parameters)
                {
                    if (p.nameHash == _speedHash && p.type == AnimatorControllerParameterType.Float) _hasSpeed = true;
                    if (p.nameHash == _moveSpeedHash && p.type == AnimatorControllerParameterType.Float) _hasMoveSpeed = true;
                    if (p.nameHash == _velocityHash && p.type == AnimatorControllerParameterType.Float) _hasVelocity = true;
                    if (p.nameHash == _isWalkingHash && p.type == AnimatorControllerParameterType.Bool) _hasIsWalking = true;
                }
            }
        }

        private void Update()
        {
            if (!animator) return;

            var pos = transform.position;
            float raw = (pos - _lastPos).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            _lastPos = pos;

            raw = Mathf.Min(raw, maxSpeed);

            // Smooth to avoid teleport spikes
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, raw, 1f - Mathf.Exp(-smooth * Time.deltaTime));

            bool walking = _smoothedSpeed > walkThreshold;

            // Set whichever parameters exist
            if (_hasSpeed) animator.SetFloat(_speedHash, _smoothedSpeed);
            if (_hasMoveSpeed) animator.SetFloat(_moveSpeedHash, _smoothedSpeed);
            if (_hasVelocity) animator.SetFloat(_velocityHash, _smoothedSpeed);

            if (_hasIsWalking) animator.SetBool(_isWalkingHash, walking);
        }
    }
}
