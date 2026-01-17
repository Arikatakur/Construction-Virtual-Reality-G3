using System.Linq;
using UnityEngine;
using Unity.Netcode;

namespace Replay
{
    public class ReplayManager : MonoBehaviour
    {
        public string ParticipantId { get; private set; }
        public static ReplayManager Instance { get; private set; }

        [Header("References")]
        public ReplayRecorder recorder;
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
                Debug.Log($"[Replay] Bound tracks to participant {ParticipantId}");
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // ParticipantId = GetLocalParticipantId();
            string participantId = NetworkManager.Singleton.LocalClientId.ToString();

            Debug.Log($"[ReplayManager] ParticipantId = {participantId}");
        }

        private string GetLocalParticipantId()
        {
#if PHOTON_UNITY_NETWORKING
                            return Photon.Pun.PhotonNetwork.LocalPlayer.ActorNumber.ToString();
#elif UNITY_NETCODE
                            return Unity.Netcode.NetworkManager.Singleton.LocalClientId.ToString();
#else
            return SystemInfo.deviceUniqueIdentifier;
#endif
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
