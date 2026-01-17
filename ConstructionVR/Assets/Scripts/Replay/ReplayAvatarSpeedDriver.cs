using UnityEngine;

namespace Replay
{
    public class ReplayAvatarSpeedDriver : MonoBehaviour
    {
        public Animator animator;
        public string speedParam = "Speed";

        [Header("Tuning")]
        public float smooth = 12f;
        public float deadzone = 0.05f;     // anything below this becomes 0
        public float walkThreshold = 0.20f; // for debugging / reference
        public float maxSpeed = 2.0f;

        [Header("Measure movement from")]
        public Transform measureFrom; // set to the ghost root (same object your replay moves)

        private Vector3 _lastPos;
        private float _smoothed;
        private int _speedHash;

        private void Awake()
        {
            if (!animator) animator = GetComponentInChildren<Animator>(true);
            if (!measureFrom) measureFrom = transform;

            _lastPos = measureFrom.position;
            _speedHash = Animator.StringToHash(speedParam);
        }

        private void Update()
        {
            if (!animator) return;

            Vector3 p = measureFrom.position;
            float raw = (p - _lastPos).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            _lastPos = p;

            // kill tiny jitter
            if (raw < deadzone) raw = 0f;

            raw = Mathf.Min(raw, maxSpeed);

            // smooth
            _smoothed = Mathf.Lerp(_smoothed, raw, 1f - Mathf.Exp(-smooth * Time.deltaTime));

            // after smoothing, kill jitter again
            if (_smoothed < deadzone) _smoothed = 0f;

            animator.SetFloat(_speedHash, _smoothed);
        }
    }
}
