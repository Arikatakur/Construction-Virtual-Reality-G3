using UnityEngine;

namespace Replay
{
    public class ReplayDebugHotkeys : MonoBehaviour
    {
        public ReplayManager manager;

        private void Awake()
        {
            if (manager == null) manager = ReplayManager.Instance;
        }

        private void Update()
        {
            if (manager == null) return;

            // Start Recording
            if (Input.GetKeyDown(KeyCode.R))
            {
                Debug.Log("[ReplayDebug] Start Recording (R)");
                manager.StartRecording();
            }

            // Stop Recording
            if (Input.GetKeyDown(KeyCode.T))
            {
                Debug.Log("[ReplayDebug] Stop Recording (T)");
                manager.StopRecording();
            }
        }
    }
}
