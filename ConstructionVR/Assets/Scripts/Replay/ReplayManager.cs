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

        [System.Serializable]
        public class ReplayParticipantInfo
        {
            public string participantId;
            public string displayName;
        }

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

            int kept = 0, skipped = 0;

            foreach (var t in tracks)
            {
                // ONLY record networked avatars
                bool isNetworkAvatar = t.GetComponentInParent<Unity.Netcode.NetworkObject>() != null;
                if (!isNetworkAvatar)
                {
                    skipped++;
                    continue;
                }

                recorder.RegisterTrack(t);
                kept++;
            }

            Debug.Log($"[ReplayManager] Registered network-only tracks kept={kept}, skipped={skipped}");
        }



        public void StartRecording()
        {

            var nm = Unity.Netcode.NetworkManager.Singleton;
            Debug.Log($"[Replay] StartRecording clicked. NM={(nm != null)} Listening={(nm != null && nm.IsListening)} " +
                      $"Local={nm?.LocalClientId} IsServer={nm?.IsServer} IsHost={nm?.IsHost} IsClient={nm?.IsClient}");

            if (recorder == null)
            {
                Debug.LogError("[ReplayManager] Recorder reference is missing.");
                return;
            }

            // if (nm == null || !nm.IsListening)
            // {
            //     Debug.LogWarning("[Replay] Netcode not started yet. Can't start recording.");
            //     return;
            // }

            // if (!nm.IsHost)
            // {
            //     Debug.Log($"[Replay] Only host can record. LocalClientId={nm.LocalClientId} IsServer={nm.IsServer} IsHost={nm.IsHost}");
            //     return;
            // }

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
