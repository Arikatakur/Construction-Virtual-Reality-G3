using UnityEngine;
using UnityEngine.InputSystem;

namespace Replay
{
    public class ReplayInteractionStateRecorder : MonoBehaviour
    {
        [Header("Which hand is this for?")]
        public string hand = "Right"; // "Left" or "Right"

        [Header("Actions")]
        public InputActionProperty selectAction;   // trigger / select
        public InputActionProperty uiPressAction;  // UI press (if separate)
        public InputActionProperty rayActiveAction; // optional (if you have one)

        private ReplayManager _mgr;

        private bool _lastRay;
        private bool _lastSelect;

        private void Start()
        {
            _mgr = ReplayManager.Instance;
        }

        private void Update()
        {
            if (_mgr == null || _mgr.recorder == null || !_mgr.recorder.IsRecording)
                return;

            bool selectPressed = ReadPressed(selectAction) || ReadPressed(uiPressAction);
            bool rayActive = ReadPressed(rayActiveAction); // if you don't have this action, leave unassigned

            // If rayActiveAction isn't assigned, assume ray is active when select is pressed
            if (rayActiveAction.action == null)
                rayActive = selectPressed;

            // Only write frames when value changes (keeps files small)
            if (rayActive != _lastRay)
            {
                _mgr.recorder.RecordBool($"{_mgr.ParticipantId}:{hand}:Ray", rayActive);
                _lastRay = rayActive;
            }

            if (selectPressed != _lastSelect)
            {
                _mgr.recorder.RecordBool($"{_mgr.ParticipantId}:{hand}:Select", selectPressed);
                _lastSelect = selectPressed;
            }
        }

        private bool ReadPressed(InputActionProperty prop)
        {
            if (prop.action == null) return false;

            // works for float (trigger) or button
            if (prop.action.activeControl == null) return false;

            float v = 0f;
            try { v = prop.action.ReadValue<float>(); }
            catch { return prop.action.IsPressed(); }

            return v > 0.5f;
        }
    }
}
