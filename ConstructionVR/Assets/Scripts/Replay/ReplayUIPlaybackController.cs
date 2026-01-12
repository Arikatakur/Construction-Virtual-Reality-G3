using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Replay
{
    public class ReplayUIPlaybackController : MonoBehaviour
    {
        [Header("Optional UI")]
        public TMP_Text playbackStatusText;   // e.g. "Idle / Playing / Paused"
        public TMP_Text speedValueText;       // e.g. "1.00x"
        public Slider speedSlider;            // min 0.25 max 3.0

        private ReplayPlayback _playback;
        private bool _paused;

        private void Start()
        {
            // Find in scene at runtime (works even when this script is inside a prefab)
            _playback = FindFirstObjectByType<ReplayPlayback>();

            if (_playback == null)
            {
                SetStatus("ReplayPlayback missing");
                return;
            }

            // Initialize speed UI
            if (speedSlider != null)
            {
                speedSlider.minValue = 0.25f;
                speedSlider.maxValue = 3.0f;
                speedSlider.value = _playback.playbackSpeed;
                UpdateSpeedText(_playback.playbackSpeed);
            }

            SetStatus("Idle");
        }

        public void PlayLatest()
        {
            if (!EnsurePlayback()) return;
            _paused = false;
            _playback.LoadLatestAndPlay();
            SetStatus("Playing");
        }

        public void PauseResume(bool isPaused)
        {
            if (!EnsurePlayback()) return;

            _paused = isPaused;
            if (_paused)
            {
                _playback.Pause();
                SetStatus("Paused");
            }
            else
            {
                _playback.Resume();
                SetStatus("Playing");
            }
        }

        public void Stop()
        {
            if (!EnsurePlayback()) return;
            _paused = false;
            _playback.Stop();
            SetStatus("Idle");
        }

        public void ClearGhosts()
        {
            if (!EnsurePlayback()) return;
            _playback.ClearGhosts();
            SetStatus("Idle");
        }

        public void SetSpeed(float speed)
        {
            if (!EnsurePlayback()) return;
            _playback.playbackSpeed = speed;
            UpdateSpeedText(speed);
        }

        private bool EnsurePlayback()
        {
            if (_playback != null) return true;

            _playback = FindFirstObjectByType<ReplayPlayback>();
            if (_playback == null)
            {
                SetStatus("ReplayPlayback missing");
                return false;
            }
            return true;
        }

        private void SetStatus(string s)
        {
            if (playbackStatusText != null) playbackStatusText.text = s;
        }

        private void UpdateSpeedText(float v)
        {
            if (speedValueText != null) speedValueText.text = $"{v:0.00}x";
        }
    }
}
