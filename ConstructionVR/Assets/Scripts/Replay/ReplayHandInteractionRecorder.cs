using UnityEngine;
using UnityEngine.InputSystem;

namespace Replay
{
    public class ReplayHandInteractionRecorder : MonoBehaviour
    {
        public string hand = "Right"; // "Left" or "Right"
        public InputActionProperty triggerAction;

        private ReplayManager _mgr;

        private void Start()
        {
            _mgr = ReplayManager.Instance;
        }

        private void Update()
        {
            if (_mgr == null || _mgr.recorder == null || !_mgr.recorder.IsRecording)
                return;

            bool pressed = triggerAction.action.ReadValue<float>() > 0.5f;

            _mgr.recorder.RecordBool(
                $"{_mgr.ParticipantId}:{hand}:Interact",
                pressed
            );
        }
    }
}
