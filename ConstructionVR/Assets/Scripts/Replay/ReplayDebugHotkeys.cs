using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
/*

Hotkey summary:

R → Start recording

T → Stop recording

P → Play latest replay

Space → Pause / Resume

S → Stop replay (auto clears ghosts)

C → Clear ghosts manually

+ / - → Speed control

*/
namespace Replay
{
    public class ReplayDebugHotkeys : MonoBehaviour
    {
        [Header("Recording")]
        public ReplayManager replayManager;

        [Header("Playback")]
        public ReplayPlayback replayPlayback;

        [Header("Playback Settings")]
        public float speedStep = 0.25f;
        public float minSpeed = 0.25f;
        public float maxSpeed = 3.0f;

        private bool _paused;

        private void Awake()
        {
            if (replayManager == null) replayManager = ReplayManager.Instance;

            // If not manually assigned, try to find it in the scene.
            if (replayPlayback == null) replayPlayback = FindFirstObjectByType<ReplayPlayback>();
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;

            // --- Recording ---
            if (kb.rKey.wasPressedThisFrame)
            {
                Debug.Log("[ReplayHotkeys] R: Start Recording");
                replayManager ??= ReplayManager.Instance;
                replayManager?.StartRecording();
            }

            if (kb.tKey.wasPressedThisFrame)
            {
                Debug.Log("[ReplayHotkeys] T: Stop Recording");
                replayManager ??= ReplayManager.Instance;
                replayManager?.StopRecording();
            }

                // clear ghost
            if (kb.cKey.wasPressedThisFrame)
            {
                replayPlayback ??= FindFirstObjectByType<ReplayPlayback>();
                if (replayPlayback == null) return;

                Debug.Log("[ReplayHotkeys] C: Clear Ghosts");
                replayPlayback.ClearGhosts();
            }

            // --- Playback ---
            if (kb.pKey.wasPressedThisFrame)
            {
                replayPlayback ??= FindFirstObjectByType<ReplayPlayback>();
                if (replayPlayback == null)
                {
                    Debug.LogError("[ReplayHotkeys] No ReplayPlayback found in scene.");
                    return;
                }

                Debug.Log("[ReplayHotkeys] P: Play Latest Replay");
                replayPlayback.LoadLatestAndPlay();
                _paused = false;
            }

            if (kb.spaceKey.wasPressedThisFrame)
            {
                replayPlayback ??= FindFirstObjectByType<ReplayPlayback>();
                if (replayPlayback == null) return;

                _paused = !_paused;
                if (_paused)
                {
                    Debug.Log("[ReplayHotkeys] Space: Pause Replay");
                    replayPlayback.Pause();
                }
                else
                {
                    Debug.Log("[ReplayHotkeys] Space: Resume Replay");
                    replayPlayback.Resume();
                }
            }

            if (kb.sKey.wasPressedThisFrame)
            {
                replayPlayback ??= FindFirstObjectByType<ReplayPlayback>();
                if (replayPlayback == null) return;

                Debug.Log("[ReplayHotkeys] S: Stop Replay");
                replayPlayback.Stop();
                _paused = false;
            }

            // Numpad + / - or main keyboard = / -
            if (kb.numpadPlusKey.wasPressedThisFrame || kb.equalsKey.wasPressedThisFrame)
                AdjustSpeed(+speedStep);

            if (kb.numpadMinusKey.wasPressedThisFrame || kb.minusKey.wasPressedThisFrame)
                AdjustSpeed(-speedStep);

#else
            // If someone enables old input system, you could add a fallback here.
#endif
        }

        private void AdjustSpeed(float delta)
        {
            replayPlayback ??= FindFirstObjectByType<ReplayPlayback>();
            if (replayPlayback == null) return;

            replayPlayback.playbackSpeed = Mathf.Clamp(replayPlayback.playbackSpeed + delta, minSpeed, maxSpeed);
            Debug.Log($"[ReplayHotkeys] Playback speed: x{replayPlayback.playbackSpeed:0.00}");
        }
    }
}
