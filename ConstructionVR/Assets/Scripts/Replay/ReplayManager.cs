using UnityEngine;
using Unity.Netcode;

namespace Replay
{
    public class ReplayManager : MonoBehaviour
    {
        public static ReplayManager Instance { get; private set; }

        public string ParticipantId { get; private set; }

        [Header("References")]
        public ReplayRecorder recorder;
        public ReplayVoiceRecorder voiceRecorder;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Netcode unique id per client (works for two-player editor test + real multiplayer)
            ParticipantId = NetworkManager.Singleton != null
                ? NetworkManager.Singleton.LocalClientId.ToString()
                : "0";

            Debug.Log($"[ReplayManager] ParticipantId = {ParticipantId}");
        }

        private void Start()
        {
            BindLocalPlayerRig();
        }

        private void BindLocalPlayerRig()
        {
            var binders = FindObjectsOfType<ReplayRigBinder>(true);
            foreach (var b in binders)
            {
                b.BindParticipant(ParticipantId);
            }

            Debug.Log($"[Replay] Bound {binders.Length} binders to participant {ParticipantId}");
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
            if (recorder == null)
            {
                Debug.LogError("[ReplayManager] Recorder reference is missing.");
                return;
            }

            RefreshAndRegisterAllTracks();
            recorder.StartRecording(); // Recorder will generate + store sessionId internally

            // Start voice into the SAME session folder
            string folder = recorder.GetCurrentSessionFolder();
            voiceRecorder?.StartVoice(folder, ParticipantId);
        }

        public void StopRecording()
        {
            if (recorder == null) return;

            string folder = recorder.GetCurrentSessionFolder();
            voiceRecorder?.StopVoice(folder, ParticipantId);

            recorder.StopAndSave();
        }
    }
}
