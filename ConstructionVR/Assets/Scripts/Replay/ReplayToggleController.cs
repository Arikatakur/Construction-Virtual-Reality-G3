using System.Collections;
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

        [Header("Sync")]
        public float uiSyncInterval = 0.2f;

        private bool _ignoreToggleCallback;
        private Coroutine _syncRoutine;

        private void Awake()
        {
            if (recordToggle == null)
                recordToggle = GetComponentInChildren<Toggle>(true);
        }

        private void OnEnable()
        {
            _syncRoutine = StartCoroutine(SyncLoop());
        }

        private void OnDisable()
        {
            if (_syncRoutine != null) StopCoroutine(_syncRoutine);
            _syncRoutine = null;
        }

        public void OnRecordToggleChanged(bool isOn)
        {
            if (_ignoreToggleCallback) return;

            // Debug.Log($"[RecordToggle] clicked -> {isOn}"); // Uncomment for debugging

            var mgr = ReplayManager.Instance;
            if (mgr == null || mgr.recorder == null)
            {
                Debug.LogError("[ReplayToggle] ReplayManager/Recorder missing in scene.");
                ForceToggleOff();
                SetStatus("Recorder missing");
                return;
            }

            // If toggle says ON but recorder already ON, do nothing
            if (isOn && mgr.recorder.IsRecording)
            {
                SetStatus("Recording...");
                return;
            }

            // If toggle says OFF but recorder already OFF, do nothing
            if (!isOn && !mgr.recorder.IsRecording)
            {
                SetStatus("Idle");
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

            // After changing state, force UI to match the actual recorder state
            SyncUI();
        }

        private IEnumerator SyncLoop()
        {
            // Keeps UI correct even if XR toggle misses an OFF event
            while (true)
            {
                SyncUI();
                yield return new WaitForSeconds(uiSyncInterval);
            }
        }

        public void SyncUI()
        {
            var mgr = ReplayManager.Instance;
            bool isRecording = (mgr != null && mgr.recorder != null && mgr.recorder.IsRecording);

            SetStatus(isRecording ? "Recording..." : "Idle");

            if (recordToggle != null && recordToggle.isOn != isRecording)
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
