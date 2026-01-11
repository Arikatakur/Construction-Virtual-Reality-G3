using System.Linq;
using UnityEngine;

namespace Replay
{
    public class ReplayManager : MonoBehaviour
    {
        public static ReplayManager Instance { get; private set; }

        [Header("References")]
        public ReplayRecorder recorder;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (recorder == null) recorder = GetComponentInChildren<ReplayRecorder>();
        }

        public void RefreshAndRegisterAllTracks()
        {
            recorder.ClearTracks();

            var tracks = FindObjectsOfType<ReplayTrack>(includeInactive: true);
            foreach (var t in tracks)
                recorder.RegisterTrack(t);

            Debug.Log($"[ReplayManager] Registered {tracks.Length} tracks.");
        }

        public void StartRecording()
        {
            RefreshAndRegisterAllTracks();
            recorder.StartRecording();
        }

        public void StopRecording()
        {
            recorder.StopAndSave();
        }
    }
}
