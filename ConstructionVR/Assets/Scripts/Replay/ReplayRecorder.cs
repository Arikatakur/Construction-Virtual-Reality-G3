using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using XRMultiplayer;


namespace Replay
{
    public class ReplayRecorder : MonoBehaviour
    {
        [Header("Recording")]
        [Range(0.02f, 0.2f)]
        public float sampleInterval = 0.05f; // 20Hz

        public bool IsRecording { get; private set; }
        public float RecordingTime { get; private set; }      // seconds since start
        public string CurrentSessionId { get; private set; }  // folder name

        // 🔔 STATE CHANGE EVENT (authoritative)
        public event Action<bool> OnRecordingStateChanged;

        private float _startTime;
        private float _nextSampleTime;

        private readonly Dictionary<string, ReplayTrack> _tracks = new();
        private readonly Dictionary<string, List<PoseFrame>> _frames = new();

        private readonly Dictionary<string, List<BoolFrame>> _boolTracks = new();
        private readonly List<ReplayEvent> _events = new();

        private ReplaySessionHeader _header;

        // =========================
        // TRACK REGISTRATION
        // =========================

        public void RegisterTrack(ReplayTrack track)
        {
            if (track == null) return;

            var id = track.FullId;
            _tracks[id] = track;

            if (!_frames.ContainsKey(id))
                _frames[id] = new List<PoseFrame>(4096);
        }

        public void ClearTracks()
        {
            _tracks.Clear();
            _frames.Clear();
        }

        // =========================
        // RECORDING CONTROL
        // =========================

        public void StartRecording(string sessionId = null)
        {
            if (IsRecording)
            {
                Debug.Log("[ReplayRecorder] StartRecording ignored (already recording)");
                return;
            }

            if (string.IsNullOrWhiteSpace(sessionId))
                sessionId = Guid.NewGuid().ToString("N");

            CurrentSessionId = sessionId;

            _header = new ReplaySessionHeader
            {
                sessionId = sessionId,
                createdUtc = DateTime.UtcNow.ToString("o"),
                sampleInterval = sampleInterval,
                trackFullIds = new List<string>(_tracks.Keys)
            };

            // Build participant list from track IDs: "participantId:trackId"
            var uniqueParticipants = new HashSet<string>();
            foreach (var full in _header.trackFullIds)
            {
                int idx = full.IndexOf(':');
                string pid = idx < 0 ? "0" : full.Substring(0, idx);
                uniqueParticipants.Add(pid);
            }

            // Build a lookup from Netcode clientId -> XRMultiplayer playerName
            var nameLookup = new Dictionary<string, string>();
            var avatarLookup = new Dictionary<string, int>();

            var netPlayers = GameObject.FindObjectsOfType<XRINetworkPlayer>(true);
            Debug.Log($"[ReplayRecorder] XRINetworkPlayer found: {netPlayers.Length}");
            foreach (var p in netPlayers)
            {
                var pid = p.OwnerClientId.ToString();
                Debug.Log($"[ReplayRecorder] Player OwnerClientId={p.OwnerClientId} playerName='{p.playerName}'");

                if (!nameLookup.ContainsKey(pid) && !string.IsNullOrWhiteSpace(p.playerName))
                    nameLookup[pid] = p.playerName;

                var avatarSelector = p.GetComponentInParent<NetworkAvatarSelector>();
                if (avatarSelector == null)
                    avatarSelector = p.GetComponentInChildren<NetworkAvatarSelector>(true);

                if (avatarSelector != null)
                    avatarLookup[pid] = avatarSelector.SelectedAvatarIndex;
            }
            Debug.Log("[ReplayRecorder] uniqueParticipants=" + string.Join(",", uniqueParticipants));


            // Save into header.json
            _header.participants.Clear();
            foreach (var pid in uniqueParticipants)
            {
                string displayName = nameLookup.TryGetValue(pid, out var n) && !string.IsNullOrWhiteSpace(n)
                    ? n
                    : $"Player {pid}";

                _header.participants.Add(new ReplayParticipantInfo
                {
                    participantId = pid,
                    displayName = displayName,
                    avatarIndex = avatarLookup.TryGetValue(pid, out int avatarIndex) ? avatarIndex : -1
                });
            }



            _startTime = Time.time;
            _nextSampleTime = Time.time;

            RecordingTime = 0f;
            _events.Clear();
            _boolTracks.Clear();

            foreach (var k in _frames.Keys)
                _frames[k].Clear();

            IsRecording = true;

            Debug.Log($"[ReplayRecorder] START recording: {sessionId} (tracks={_tracks.Count})");

            OnRecordingStateChanged?.Invoke(true);
        }

        public string StopAndSave()
        {
            if (!IsRecording)
            {
                Debug.Log("[ReplayRecorder] StopRecording ignored (already stopped)");
                return null;
            }

            IsRecording = false;

            Debug.Log("[ReplayRecorder] STOP recording");

            OnRecordingStateChanged?.Invoke(false);

            var folder = Path.Combine(
                Application.persistentDataPath,
                "ReplaySessions",
                _header.sessionId
            );

            Directory.CreateDirectory(folder);

            var headerPath = Path.Combine(folder, "header.json");
            var dataPath = Path.Combine(folder, "poses.bin");
            var eventsPath = Path.Combine(folder, "events.json");

            File.WriteAllText(headerPath, JsonUtility.ToJson(_header, true));
            WriteBinary(dataPath);

            try
            {
                var eventsJson = JsonUtility.ToJson(
                    new ReplayEventList { events = _events.ToArray() },
                    true
                );
                File.WriteAllText(eventsPath, eventsJson);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ReplayRecorder] Failed to save events.json: " + ex.Message);
            }

            Debug.Log($"[ReplayRecorder] Replay saved to:\n{folder}");
            return folder;
        }

        // =========================
        // RECORDING LOOP
        // =========================

        private void Update()
        {
            if (!IsRecording) return;
            if (Time.time < _nextSampleTime) return;

            _nextSampleTime += sampleInterval;

            float t = Time.time - _startTime;
            RecordingTime = t;

            foreach (var kv in _tracks)
            {
                var tr = kv.Value.transform;
                _frames[kv.Key].Add(new PoseFrame(t, tr.position, tr.rotation));
            }
        }

        // =========================
        // AUXILIARY DATA
        // =========================

        public string GetCurrentSessionFolder()
        {
            return Path.Combine(
                Application.persistentDataPath,
                "ReplaySessions",
                CurrentSessionId
            );
        }

        public void AddEvent(ReplayEvent e)
        {
            if (!IsRecording) return;
            _events.Add(e);
        }

        public void RecordBool(string id, bool value)
        {
            if (!IsRecording) return;

            if (!_boolTracks.TryGetValue(id, out var list))
            {
                list = new List<BoolFrame>(64);
                _boolTracks[id] = list;
                list.Add(new BoolFrame(RecordingTime, value));
                return;
            }

            if (list.Count > 0 && list[^1].value == value)
                return;

            list.Add(new BoolFrame(RecordingTime, value));
        }

        // =========================
        // BINARY WRITE
        // =========================

        private void WriteBinary(string path)
        {
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs);

            bw.Write(_header.trackFullIds.Count);

            foreach (var trackFullId in _header.trackFullIds)
            {
                bw.Write(trackFullId);

                var list = _frames.TryGetValue(trackFullId, out var framesList)
                    ? framesList
                    : new List<PoseFrame>();

                bw.Write(list.Count);

                foreach (var f in list)
                {
                    bw.Write(f.t);
                    bw.Write(f.pos.x); bw.Write(f.pos.y); bw.Write(f.pos.z);
                    bw.Write(f.rot.x); bw.Write(f.rot.y); bw.Write(f.rot.z); bw.Write(f.rot.w);
                }
            }
        }
    }
}
