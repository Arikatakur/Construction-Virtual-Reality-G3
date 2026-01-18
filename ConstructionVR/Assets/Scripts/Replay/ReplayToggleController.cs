using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Replay
{
    public class ReplayToggleController : MonoBehaviour
    {
        [Header("UI")]
        public Toggle recordToggle;
        public TMP_Text statusText;

        private bool _ignore;

        private void Awake()
        {
            if (!recordToggle)
                recordToggle = GetComponentInChildren<Toggle>(true);

            recordToggle.onValueChanged.AddListener(OnToggleChanged);
            SyncFromRecorder();
        }

        private void OnDestroy()
        {
            recordToggle.onValueChanged.RemoveListener(OnToggleChanged);
        }

        private void OnToggleChanged(bool isOn)
        {
            if (_ignore) return;

            var mgr = ReplayManager.Instance;
            if (mgr == null || mgr.recorder == null)
            {
                ForceToggle(false);
                SetStatus("Recorder missing");
                return;
            }

            if (isOn)
            {
                Debug.Log("[ReplayToggle] UI → START");
                mgr.StartRecording();
            }
            else
            {
                Debug.Log("[ReplayToggle] UI → STOP");
                mgr.StopRecording();
            }

            SyncFromRecorder();
        }

        private void SyncFromRecorder()
        {
            var mgr = ReplayManager.Instance;
            bool recording = mgr != null && mgr.recorder != null && mgr.recorder.IsRecording;

            ForceToggle(recording);
            SetStatus(recording ? "Recording..." : "Idle");
        }

        private void ForceToggle(bool value)
        {
            _ignore = true;
            recordToggle.isOn = value;
            _ignore = false;
        }

        private void SetStatus(string text)
        {
            if (statusText)
                statusText.text = text;
        }
    }
}
