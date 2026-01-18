using System;
using System.IO;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace Replay
{
    public class ReplayVoiceRecorder : MonoBehaviour
    {
        [Header("Recording")]
        public int sampleRate = 48000;
        public int channels = 1;
        public int clipLengthSeconds = 10;   // more stable on Android/Quest
        public string micDeviceName = null;  // null/empty = choose first device

        private AudioClip _micClip;
        private int _lastSamplePos;
        private bool _isRunning;

        private FileStream _fs;
        private int _wavDataBytes;
        private string _wavPath;

        public bool IsRecording => _isRunning;

        public void StartVoice(string sessionFolder, string participantId)
        {
#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                Permission.RequestUserPermission(Permission.Microphone);
                Debug.LogWarning("[ReplayVoiceRecorder] Requested Microphone permission. Try again after granting.");
                return;
            }
#endif
            if (_isRunning) return;

            // Pick a device explicitly if possible
            if (Microphone.devices != null && Microphone.devices.Length > 0)
            {
                if (string.IsNullOrEmpty(micDeviceName))
                    micDeviceName = Microphone.devices[0];

                Debug.Log("[ReplayVoiceRecorder] Using mic: " + micDeviceName);
            }
            else
            {
                Debug.LogWarning("[ReplayVoiceRecorder] No Microphone.devices found!");
                micDeviceName = null; // try default anyway
            }

            Directory.CreateDirectory(sessionFolder);

            _wavPath = Path.Combine(sessionFolder, $"voice_{participantId}.wav");
            _fs = new FileStream(_wavPath, FileMode.Create, FileAccess.Write);

            // Write placeholder WAV header (sizes fixed on StopVoice)
            _wavDataBytes = 0;
            WriteWavHeader(_fs, sampleRate, channels, 0);

            // Start mic
            _micClip = Microphone.Start(micDeviceName, true, clipLengthSeconds, sampleRate);

            // Wait until mic starts producing samples
            int safety = 0;
            while (Microphone.GetPosition(micDeviceName) <= 0 && safety < 100)
            {
                safety++;
                System.Threading.Thread.Sleep(10);
            }

            // Start reading from current position to avoid initial silence chunk
            _lastSamplePos = Microphone.GetPosition(micDeviceName);
            _isRunning = true;

            Debug.Log("[ReplayVoiceRecorder] Voice recording started -> " + _wavPath);
        }

        public void StopVoice(string sessionFolder, string participantId)
        {
            if (!_isRunning) return;

            Microphone.End(micDeviceName);
            _isRunning = false;

            if (_fs != null)
            {
                // Fix header sizes
                _fs.Seek(0, SeekOrigin.Begin);
                WriteWavHeader(_fs, sampleRate, channels, _wavDataBytes);

                _fs.Flush();
                _fs.Close();
                _fs = null;
            }

            Debug.Log($"[ReplayVoiceRecorder] Voice recording stopped. bytes={_wavDataBytes}");
        }

        private void Update()
        {
            if (!_isRunning || _micClip == null || _fs == null) return;

            int pos = Microphone.GetPosition(micDeviceName);
            if (pos < 0) return;

            int samplesAvailable;
            if (pos >= _lastSamplePos)
                samplesAvailable = pos - _lastSamplePos;
            else
                samplesAvailable = (_micClip.samples - _lastSamplePos) + pos; // wrapped

            if (samplesAvailable <= 0) return;

            // Part 1: lastPos -> end
            int part1 = Mathf.Min(samplesAvailable, _micClip.samples - _lastSamplePos);
            if (part1 > 0)
            {
                var buf1 = new float[part1 * channels];
                _micClip.GetData(buf1, _lastSamplePos);

                WriteFloatsAs16BitPCM(_fs, buf1);
                _wavDataBytes += buf1.Length * 2;

                LogPeak(buf1);
            }

            // Part 2: 0 -> pos (wrap)
            int remaining = samplesAvailable - part1;
            if (remaining > 0)
            {
                var buf2 = new float[remaining * channels];
                _micClip.GetData(buf2, 0);

                WriteFloatsAs16BitPCM(_fs, buf2);
                _wavDataBytes += buf2.Length * 2;

                LogPeak(buf2);
            }

            _lastSamplePos = pos;
        }

        private static void LogPeak(float[] buffer)
        {
            float peak = 0f;
            for (int i = 0; i < buffer.Length; i++)
                peak = Mathf.Max(peak, Mathf.Abs(buffer[i]));

            //Debug.Log("[Voice REC] peak=" + peak.ToString("0.0000"));
        }

        private static void WriteFloatsAs16BitPCM(Stream s, float[] data)
        {
            byte[] bytes = new byte[data.Length * 2];
            int bi = 0;

            for (int i = 0; i < data.Length; i++)
            {
                float f = Mathf.Clamp(data[i], -1f, 1f);
                short v = (short)Mathf.RoundToInt(f * 32767f);

                bytes[bi++] = (byte)(v & 0xff);
                bytes[bi++] = (byte)((v >> 8) & 0xff);
            }

            s.Write(bytes, 0, bytes.Length);
        }

        private static void WriteWavHeader(Stream s, int hz, int ch, int dataBytes)
        {
            int byteRate = hz * ch * 2;
            int blockAlign = ch * 2;
            int riffSize = 36 + dataBytes;

            void WriteString(string str)
            {
                var b = System.Text.Encoding.ASCII.GetBytes(str);
                s.Write(b, 0, b.Length);
            }

            void WriteInt(int v)
            {
                s.WriteByte((byte)(v & 0xff));
                s.WriteByte((byte)((v >> 8) & 0xff));
                s.WriteByte((byte)((v >> 16) & 0xff));
                s.WriteByte((byte)((v >> 24) & 0xff));
            }

            void WriteShort(short v)
            {
                s.WriteByte((byte)(v & 0xff));
                s.WriteByte((byte)((v >> 8) & 0xff));
            }

            WriteString("RIFF"); WriteInt(riffSize);
            WriteString("WAVE");
            WriteString("fmt "); WriteInt(16);
            WriteShort(1); // PCM
            WriteShort((short)ch);
            WriteInt(hz);
            WriteInt(byteRate);
            WriteShort((short)blockAlign);
            WriteShort(16); // bits
            WriteString("data"); WriteInt(dataBytes);
        }
    }
}
