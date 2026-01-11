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

        private bool _ignoreToggleCallback;

        private void Awake()
        {
            if (recordToggle == null)
                recordToggle = GetComponentInChildren<Toggle>(true);
        }

        private void Start()
        {
            SyncUI();
        }

        public void OnRecordToggleChanged(bool isOn)
        {
            if (_ignoreToggleCallback) return;

            var mgr = ReplayManager.Instance;
            if (mgr == null || mgr.recorder == null)
            {
                Debug.LogError("[ReplayToggle] ReplayManager/Recorder missing in scene.");
                ForceToggleOff();
                SetStatus("Recorder missing");
                return;
            }

            if (isOn)
            {
                mgr.StartRecording();
                SetStatus("Recording...");
            }
            else
            {
                mgr.StopRecording();
                SetStatus("Idle");
            }
        }

        public void SyncUI()
        {
            var mgr = ReplayManager.Instance;
            bool isRecording = (mgr != null && mgr.recorder != null && mgr.recorder.IsRecording);

            SetStatus(isRecording ? "Recording..." : "Idle");

            if (recordToggle != null)
            {
                _ignoreToggleCallback = true;
                recordToggle.isOn = isRecording;
                _ignoreToggleCallback = false;
            }
        }

        private void ForceToggleOff()
        {
            if (recordToggle == null) return;
            _ignoreToggleCallback = true;
            recordToggle.isOn = false;
            _ignoreToggleCallback = false;
        }

        private void SetStatus(string text)
        {
            if (statusText != null)
                statusText.text = text;
        }
    }
}
