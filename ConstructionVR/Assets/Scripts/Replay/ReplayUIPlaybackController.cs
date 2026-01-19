using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Replay
{
    public class ReplayUIPlaybackController : MonoBehaviour
    {
        public TMP_Text playbackStatusText;
        public TMP_Text speedValueText;
        public Slider speedSlider;

        private ReplayPlayback _playback;
        private bool _paused;

        private void Start()
        {
            _playback = FindFirstObjectByType<ReplayPlayback>();
            if (_playback == null)
            {
                SetStatus("ReplayPlayback missing");
                return;
            }

            if (speedSlider != null)
            {
                speedSlider.minValue = ReplayPlayback.MIN_SPEED;
                speedSlider.maxValue = ReplayPlayback.MAX_SPEED;

                speedSlider.value = ReplayPlayback.DEFAULT_SPEED;
                _playback.playbackSpeed = ReplayPlayback.DEFAULT_SPEED;

                UpdateSpeedText(ReplayPlayback.DEFAULT_SPEED);
            }

            SetStatus("Idle");
        }

        public void PlayLatest()
        {
            if (!Ensure()) return;
            _paused = false;
            _playback.LoadLatestAndPlay();
            SetStatus("Playing");
        }

        public void PauseResume(bool pause)
        {
            if (!Ensure()) return;

            _paused = pause;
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
            if (!Ensure()) return;
            _paused = false;
            _playback.Stop();
            SetStatus("Idle");
        }

        public void ClearGhosts()
        {
            if (!Ensure()) return;
            _playback.ClearGhosts();
            SetStatus("Idle");
        }

        public void SetSpeed(float speed)
        {
            if (!Ensure()) return;

            speed = Mathf.Clamp(speed, ReplayPlayback.MIN_SPEED, ReplayPlayback.MAX_SPEED);
            _playback.playbackSpeed = speed;
            UpdateSpeedText(speed);
        }

        private bool Ensure()
        {
            if (_playback != null) return true;
            _playback = FindFirstObjectByType<ReplayPlayback>();
            return _playback != null;
        }

        private void SetStatus(string s)
        {
            if (playbackStatusText) playbackStatusText.text = s;
        }

        private void UpdateSpeedText(float v)
        {
            if (speedValueText) speedValueText.text = $"{v:0.00}x";
        }
    }
}
