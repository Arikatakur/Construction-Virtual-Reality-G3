using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Replay
{
    public class ReplayPlayback : MonoBehaviour
    {
        public const float DEFAULT_SPEED = 1.0f;
        public const float MIN_SPEED = 0.25f;
        public const float MAX_SPEED = 3.0f;

        [Header("Ghost Prefab")]
        [Tooltip("Fallback ghost prefab used when a participant has no recorded avatar choice.")]
        public GameObject ghostPrefab;

        [Tooltip("Ghost prefab for recorded male avatars. Avatar index 0.")]
        public GameObject maleGhostPrefab;

        [Tooltip("Ghost prefab for recorded female avatars. Avatar index 1.")]
        public GameObject femaleGhostPrefab;

        [Header("Controls")]
        public bool playOnStart = false;
        public string loadSessionId = "";
        public float playbackSpeed = DEFAULT_SPEED;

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
            // HARD RESET — CRITICAL
            playbackSpeed = DEFAULT_SPEED;

            Load(sessionId);
            BuildGhosts();

            _t = 0f;
            _eventIndex = 0;
            _playing = true;

            if (voicePlayback != null && ReplayManager.Instance != null)
            {
                string folder = Path.Combine(
                    Application.persistentDataPath,
                    "ReplaySessions",
                    sessionId
                );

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

            float speed = Mathf.Clamp(playbackSpeed, MIN_SPEED, MAX_SPEED);
            _t += Time.deltaTime * speed;

            // Execute events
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

            var root = Path.Combine(Application.persistentDataPath, "ReplaySessions");
            if (!Directory.Exists(root))
            {
                Debug.LogError("[ReplayPlayback] ReplaySessions folder not found.");
                return;
            }

            var latest = new DirectoryInfo(root)
                .GetDirectories()
                .OrderByDescending(d => d.LastWriteTimeUtc)
                .FirstOrDefault();

            if (latest == null)
            {
                Debug.LogError("[ReplayPlayback] No replay sessions found.");
                return;
            }

            LoadAndPlay(latest.Name);
        }

        private void Load(string sessionId)
        {
            _ghosts.Clear();
            _indices.Clear();
            _data.Clear();
            _events.Clear();
            _header = null;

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

            if (File.Exists(eventsPath))
            {
                try
                {
                    var list = JsonUtility.FromJson<ReplayEventList>(File.ReadAllText(eventsPath));
                    if (list?.events != null)
                        _events = list.events.OrderBy(x => x.t).ToList();
                }
                catch { }
            }
        }

        private void BuildGhosts()
        {
            foreach (var trackFullId in _header.trackFullIds)
            {
                SplitTrackId(trackFullId, out var participantId, out _);
                if (_ghosts.ContainsKey(participantId)) continue;

                var prefab = GetGhostPrefab(participantId);
                if (prefab == null)
                {
                    Debug.LogError($"[ReplayPlayback] No ghost prefab assigned for participant {participantId}. " +
                                   "Assign ghostPrefab, maleGhostPrefab, or femaleGhostPrefab on ReplayPlayback.");
                    continue;
                }

                var go = Instantiate(prefab);
                go.name = $"Ghost_{participantId}";

                var applier = go.GetComponentInChildren<IReplayPoseApplier>();
                if (applier == null)
                {
                    applier = go.AddComponent<ReplayHumanoidGhostRig>();
                }

                var humanoidGhost = go.GetComponentInChildren<ReplayHumanoidGhostRig>(true);
                if (humanoidGhost != null)
                {
                    humanoidGhost.SetAvatarIndex(GetAvatarIndex(participantId));
                }

                var tag = go.GetComponentInChildren<GhostNameTag>(true);
                if (tag == null)
                {
                    tag = go.AddComponent<GhostNameTag>();
                }

                if (tag != null)
                {
                    tag.SetName(GetDisplayName(participantId));
                }

                _ghosts[participantId] = applier;
                _spawnedGhosts.Add(go);
            }
        }

        private string GetDisplayName(string participantId)
        {
            if (_header?.participants != null)
            {
                var p = _header.participants.FirstOrDefault(x => x.participantId == participantId);
                if (p != null && !string.IsNullOrWhiteSpace(p.displayName))
                    return p.displayName;
            }
            return $"Player {participantId}";
        }

        private GameObject GetGhostPrefab(string participantId)
        {
            int avatarIndex = GetAvatarIndex(participantId);

            return avatarIndex switch
            {
                0 when maleGhostPrefab != null => maleGhostPrefab,
                1 when femaleGhostPrefab != null => femaleGhostPrefab,
                _ when ghostPrefab != null => ghostPrefab,
                _ when maleGhostPrefab != null => maleGhostPrefab,
                _ when femaleGhostPrefab != null => femaleGhostPrefab,
                _ => null
            };
        }

        private int GetAvatarIndex(string participantId)
        {
            if (_header?.participants != null)
            {
                var p = _header.participants.FirstOrDefault(x => x.participantId == participantId);
                if (p != null)
                    return p.avatarIndex;
            }

            return -1;
        }

        public void ClearGhosts()
        {
            foreach (var g in _spawnedGhosts)
                if (g != null) Destroy(g);

            _spawnedGhosts.Clear();
        }

        private static void SplitTrackId(string full, out string participantId, out string trackId)
        {
            int idx = full.IndexOf(':');
            participantId = idx < 0 ? "P0" : full[..idx];
            trackId = idx < 0 ? full : full[(idx + 1)..];
        }

        private void ReadBinary(string path)
        {
            using var fs = new FileStream(path, FileMode.Open);
            using var br = new BinaryReader(fs);

            int count = br.ReadInt32();
            for (int t = 0; t < count; t++)
            {
                string id = br.ReadString();
                int frames = br.ReadInt32();

                var list = new List<PoseFrame>(frames);
                for (int i = 0; i < frames; i++)
                {
                    float time = br.ReadSingle();
                    Vector3 pos = new(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    Quaternion rot = new(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    list.Add(new PoseFrame(time, pos, rot));
                }

                _data[id] = list;
            }
        }
    }
}
