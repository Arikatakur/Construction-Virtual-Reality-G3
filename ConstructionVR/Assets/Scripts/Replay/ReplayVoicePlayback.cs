using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Replay
{
    public class ReplayVoicePlayback : MonoBehaviour
    {
        public AudioSource audioSource;

        public void PlayVoice(string sessionFolder, string participantId)
        {
            string path = Path.Combine(sessionFolder, $"voice_{participantId}.wav");

            if (!File.Exists(path))
            {
                Debug.LogWarning("[ReplayVoicePlayback] Voice file not found: " + path);
                return;
            }

            StartCoroutine(LoadAndPlay(path));
        }

        private System.Collections.IEnumerator LoadAndPlay(string path)
        {
            using var www = UnityWebRequestMultimedia.GetAudioClip(
                "file://" + path,
                AudioType.WAV);

            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("[ReplayVoicePlayback] Failed to load voice: " + www.error);
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(www);
            if (audioSource == null) audioSource = GetComponent<AudioSource>();

            audioSource.clip = clip;

            // DEBUG: check if clip has non-zero samples
            int n = Mathf.Min(clip.samples, 48000); // 1 second max
            var data = new float[n];
            clip.GetData(data, 0);

            float peak = 0f;
            for (int i = 0; i < data.Length; i++)
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));

            Debug.Log($"[ReplayVoicePlayback] Peak sample = {peak:0.0000}");
            
            AudioListener.pause = false;
            AudioListener.volume = 1f;

            audioSource.mute = false;
            audioSource.volume = 1f;
            audioSource.spatialBlend = 0f; // force 2D
            audioSource.loop = false;

            audioSource.Stop();
            audioSource.clip = clip;
            audioSource.Play();

            Debug.Log($"[ReplayVoicePlayback] isPlaying={audioSource.isPlaying} time={audioSource.time:0.00}");

            audioSource.Play();

            Debug.Log("[ReplayVoicePlayback] Voice playback started");
        }

        public void StopVoice()
        {
            if (audioSource != null && audioSource.isPlaying)
                audioSource.Stop();
        }
    }
}
