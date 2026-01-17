using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Replay
{
    public class ReplayPlayback : MonoBehaviour
    {
        [Header("Ghost Prefab")]
        public GameObject ghostPrefab;

        [Header("Controls")]
        public bool playOnStart = false;
        public string loadSessionId = "";
        public float playbackSpeed = 1f;

        [Header("Voice")]
        public ReplayVoicePlayback voicePlayback;

        private ReplaySessionHeader _header;
        private Dictionary<string, List<PoseFrame>> _data = new();

        private float _t;
        private bool _playing;

        private readonly Dictionary<string, IReplayPoseApplier> _ghosts = new();
        private readonly Dictionary<string, int> _indices = new();
        private readonly List<GameObject> _spawnedGhosts = new();

        private List<ReplayEvent> _events = new();
        private int _eventIndex = 0;

        private void Start()
        {
            if (playOnStart && !string.IsNullOrWhiteSpace(loadSessionId))
                LoadAndPlay(loadSessionId);
        }

        public void LoadAndPlay(string sessionId)
        {
            Load(sessionId);
            BuildGhosts();

            _t = 0f;
            _playing = true;

            if (voicePlayback != null && ReplayManager.Instance != null)
            {
                string folder = Path.Combine(Application.persistentDataPath, "ReplaySessions", sessionId);
                voicePlayback.PlayVoice(folder, ReplayManager.Instance.ParticipantId);
            }
        }

        public void Pause() => _playing = false;
        public void Resume() => _playing = true;

        public void Stop()
        {
            _playing = false;
            _t = 0f;
            voicePlayback?.StopVoice();
            ClearGhosts();
        }

        private void Update()
        {
            if (!_playing || _header == null) return;

            _t += Time.deltaTime * playbackSpeed;

            // ✅ events executed once per frame (not inside track loop)
            while (_eventIndex < _events.Count && _events[_eventIndex].t <= _t)
            {
                ExecuteEvent(_events[_eventIndex]);
                _eventIndex++;
            }

            foreach (var trackFullId in _header.trackFullIds)
            {
                if (!_data.TryGetValue(trackFullId, out var frames) || frames.Count < 2)
                    continue;

                SplitTrackId(trackFullId, out var participantId, out var trackId);

                if (!_ghosts.TryGetValue(participantId, out var rig))
                    continue;

                if (!_indices.TryGetValue(trackFullId, out int i))
                    i = 0;

                while (i < frames.Count - 2 && frames[i + 1].t <= _t)
                    i++;

                _indices[trackFullId] = i;

                var a = frames[i];
                var b = frames[i + 1];

                float span = b.t - a.t;
                float alpha = span <= 0.0001f ? 0f : Mathf.Clamp01((_t - a.t) / span);

                Vector3 pos = Vector3.Lerp(a.pos, b.pos, alpha);
                Quaternion rot = Quaternion.Slerp(a.rot, b.rot, alpha);

                rig.ApplyPose(trackId, pos, rot);
            }
        }

        private void ExecuteEvent(ReplayEvent e)
        {
            var all = GameObject.FindObjectsOfType<ReplayEventId>(true);
            ReplayEventId target = all.FirstOrDefault(x => x.id == e.targetId);

            if (target == null)
            {
                Debug.LogWarning($"[ReplayPlayback] Target not found: {e.targetId}");
                return;
            }

            switch (e.type)
            {
                case ReplayEventType.JoinTeleportSpot:
                    target.gameObject.SendMessage("JoinTeleportSpot_Original", SendMessageOptions.DontRequireReceiver);
                    break;

                case ReplayEventType.LeaveTeleportSpot:
                    target.gameObject.SendMessage("LeaveTeleportSpot_Original", SendMessageOptions.DontRequireReceiver);
                    break;
            }
        }

        public void LoadLatestAndPlay()
        {
            ClearGhosts();

            var sessionsRoot = Path.Combine(Application.persistentDataPath, "ReplaySessions");
            if (!Directory.Exists(sessionsRoot))
            {
                Debug.LogError("[ReplayPlayback] ReplaySessions folder not found.");
                return;
            }

            var latestDir = new DirectoryInfo(sessionsRoot)
                .GetDirectories()
                .OrderByDescending(d => d.LastWriteTimeUtc)
                .FirstOrDefault();

            if (latestDir == null)
            {
                Debug.LogError("[ReplayPlayback] No replay sessions found.");
                return;
            }

            Debug.Log($"[ReplayPlayback] Loading latest session: {latestDir.Name}");
            LoadAndPlay(latestDir.Name);
        }

        private void Load(string sessionId)
        {
            _ghosts.Clear();
            _indices.Clear();
            _data.Clear();
            _header = null;

            _events.Clear();
            _eventIndex = 0;

            var folder = Path.Combine(Application.persistentDataPath, "ReplaySessions", sessionId);
            var headerPath = Path.Combine(folder, "header.json");
            var dataPath = Path.Combine(folder, "poses.bin");
            var eventsPath = Path.Combine(folder, "events.json");

            if (!File.Exists(headerPath) || !File.Exists(dataPath))
            {
                Debug.LogError($"[ReplayPlayback] Missing replay files in: {folder}");
                return;
            }

            _header = JsonUtility.FromJson<ReplaySessionHeader>(File.ReadAllText(headerPath));
            ReadBinary(dataPath);

            // events are optional
            if (File.Exists(eventsPath))
            {
                try
                {
                    var list = JsonUtility.FromJson<ReplayEventList>(File.ReadAllText(eventsPath));
                    if (list != null && list.events != null)
                        _events = list.events.OrderBy(x => x.t).ToList();
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("[ReplayPlayback] Failed to read events.json: " + ex.Message);
                }
            }

            Debug.Log($"[ReplayPlayback] Loaded session {sessionId}, tracks={_header.trackFullIds.Count}, events={_events.Count}");
        }

        private void BuildGhosts()
        {
            foreach (var trackFullId in _header.trackFullIds)
            {
                SplitTrackId(trackFullId, out var participantId, out _);

                if (_ghosts.ContainsKey(participantId)) continue;

                var go = Instantiate(ghostPrefab, Vector3.zero, Quaternion.identity);
                go.name = $"Ghost_{participantId}";

                var applier = go.GetComponentInChildren<IReplayPoseApplier>();
                if (applier == null)
                {
                    Debug.LogError("[ReplayPlayback] Ghost prefab missing IReplayPoseApplier.");
                    Destroy(go);
                    continue;
                }

                _spawnedGhosts.Add(go);
                _ghosts[participantId] = applier;
            }
        }

        public void ClearGhosts()
        {
            for (int i = _spawnedGhosts.Count - 1; i >= 0; i--)
            {
                if (_spawnedGhosts[i] != null)
                    Destroy(_spawnedGhosts[i]);
            }
            _spawnedGhosts.Clear();
        }

        private static void SplitTrackId(string full, out string participantId, out string trackId)
        {
            int idx = full.IndexOf(':');
            if (idx < 0) { participantId = "P0"; trackId = full; return; }

            participantId = full.Substring(0, idx);
            trackId = full.Substring(idx + 1);
        }

        private void ReadBinary(string path)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
            using var br = new BinaryReader(fs);

            int trackCount = br.ReadInt32();
            for (int t = 0; t < trackCount; t++)
            {
                string trackFullId = br.ReadString();
                int frameCount = br.ReadInt32();

                var list = new List<PoseFrame>(frameCount);

                for (int i = 0; i < frameCount; i++)
                {
                    float time = br.ReadSingle();

                    float px = br.ReadSingle();
                    float py = br.ReadSingle();
                    float pz = br.ReadSingle();

                    float qx = br.ReadSingle();
                    float qy = br.ReadSingle();
                    float qz = br.ReadSingle();
                    float qw = br.ReadSingle();

                    list.Add(new PoseFrame(time, new Vector3(px, py, pz), new Quaternion(qx, qy, qz, qw)));
                }

                _data[trackFullId] = list;
            }
        }
    }
}
