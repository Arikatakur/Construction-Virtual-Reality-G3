using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Replay
{
    public class ReplayRecorder : MonoBehaviour
    {
        [Header("Recording")]
        [Range(0.02f, 0.2f)]
        public float sampleInterval = 0.05f; // 20Hz (0.1f = 10Hz)

        public bool IsRecording { get; private set; }

        private float _startTime;
        private float _nextSampleTime;

        private readonly Dictionary<string, ReplayTrack> _tracks = new();
        private readonly Dictionary<string, List<PoseFrame>> _frames = new();

        Dictionary<string, List<BoolFrame>> _boolTracks = new();
        public float RecordingTime { get; private set; }

        private ReplaySessionHeader _header;

        public void RegisterTrack(ReplayTrack track)
        {
            if (track == null) return;
            var id = track.FullId;
            _tracks[id] = track;

            if (!_frames.ContainsKey(id))
                _frames[id] = new List<PoseFrame>(capacity: 4096);
        }

        public void ClearTracks()
        {
            _tracks.Clear();
            _frames.Clear();
        }

        public void StartRecording(string sessionId = null)
        {
            if (IsRecording) return;

            if (string.IsNullOrWhiteSpace(sessionId))
                sessionId = Guid.NewGuid().ToString("N");

            _header = new ReplaySessionHeader
            {
                sessionId = sessionId,
                createdUtc = DateTime.UtcNow.ToString("o"),
                sampleInterval = sampleInterval,
                trackFullIds = new List<string>(_tracks.Keys)
            };

            _startTime = Time.time;
            _nextSampleTime = Time.time;

            // clear previous data
            foreach (var k in new List<string>(_frames.Keys))
                _frames[k].Clear();

            IsRecording = true;
            Debug.Log($"[ReplayRecorder] Recording started: {sessionId} tracks={_tracks.Count}");
        }

        public string StopAndSave()
        {
            if (!IsRecording) return null;
            IsRecording = false;

            var folder = Path.Combine(Application.persistentDataPath, "ReplaySessions", _header.sessionId);
            Directory.CreateDirectory(folder);

            var headerPath = Path.Combine(folder, "header.json");
            var dataPath = Path.Combine(folder, "poses.bin");

            File.WriteAllText(headerPath, JsonUtility.ToJson(_header, prettyPrint: true));
            WriteBinary(dataPath);

            Debug.Log($"[ReplayRecorder] Saved replay to:\n{folder}");
            return folder;
        }

        private void Update()
        {
            if (!IsRecording) return;

            if (Time.time < _nextSampleTime) return;
            _nextSampleTime += sampleInterval;
            RecordingTime += UnityEngine.Time.deltaTime; // approximate
            float t = Time.time - _startTime;

            foreach (var kv in _tracks)
            {
                var id = kv.Key;
                var tr = kv.Value.transform;
                _frames[id].Add(new PoseFrame(t, tr.position, tr.rotation));
            }
        }


        private readonly System.Collections.Generic.List<ReplayEvent> _events = new();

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

            // only store on change
            if (list.Count > 0 && list[list.Count - 1].value == value)
                return;

            list.Add(new BoolFrame(RecordingTime, value));
        }

        // Binary format:
        // int trackCount
        // for each track:
        //   string trackId
        //   int frameCount
        //   for each frame:
        //     float t, float px,py,pz, float qx,qy,qz,qw
        private void WriteBinary(string path)
        {
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs);

            bw.Write(_header.trackFullIds.Count);

            foreach (var trackId in _header.trackFullIds)
            {
                bw.Write(trackId);

                var list = _frames.TryGetValue(trackId, out var framesList)
                    ? framesList
                    : new List<PoseFrame>();

                bw.Write(list.Count);

                for (int i = 0; i < list.Count; i++)
                {
                    var f = list[i];
                    bw.Write(f.t);

                    bw.Write(f.pos.x); bw.Write(f.pos.y); bw.Write(f.pos.z);

                    bw.Write(f.rot.x); bw.Write(f.rot.y); bw.Write(f.rot.z); bw.Write(f.rot.w);
                }
            }
        }
    }
}
