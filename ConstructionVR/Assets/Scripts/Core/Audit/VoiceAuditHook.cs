using UnityEngine;
using XRMultiplayer;

public class VoiceAuditHook : MonoBehaviour
{
    private XRINetworkPlayer localPlayer;

    private bool isSpeaking = false;

    // Tune if needed (these work well in practice)
    private const float START_THRESHOLD = 0.02f;
    private const float STOP_THRESHOLD  = 0.01f;

    private const float POLL_INTERVAL = 0.15f;
    private float nextPollTime = 0f;

    private void Update()
    {
        if (Time.time < nextPollTime)
            return;

        nextPollTime = Time.time + POLL_INTERVAL;

        // 1) Get local XRINetworkPlayer
        if (localPlayer == null)
        {
            localPlayer = XRINetworkPlayer.LocalPlayer;
            if (localPlayer == null)
                return;

            Debug.Log("[VOICE AUDIT] Local XRINetworkPlayer acquired");
        }

        // 2) Respect mute state
        if (localPlayer.selfMuted.Value)
        {
            if (isSpeaking)
            {
                isSpeaking = false;
                EmitStopSpeaking();
            }
            return;
        }

        // 3) Read voice amplitude from VRMP (THIS is the fix)
        float amp = localPlayer.playerVoiceAmp;

        // Optional debug (enable temporarily if needed)
        // Debug.Log($"[VOICE AUDIT] amp={amp:F3}");

        if (!isSpeaking && amp > START_THRESHOLD)
        {
            isSpeaking = true;
            Debug.Log($"[VOICE AUDIT] START speaking | amp={amp:F3}");
            EmitStartSpeaking();
        }
        else if (isSpeaking && amp < STOP_THRESHOLD)
        {
            isSpeaking = false;
            Debug.Log($"[VOICE AUDIT] STOP speaking | amp={amp:F3}");
            EmitStopSpeaking();
        }
    }

    private void EmitStartSpeaking()
    {
        string user = AuditUserContext.CurrentUserName;
        if (string.IsNullOrEmpty(user))
            return;

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(user, AuditEventType.StartSpeaking)
        );
    }

    private void EmitStopSpeaking()
    {
        string user = AuditUserContext.CurrentUserName;
        if (string.IsNullOrEmpty(user))
            return;

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(user, AuditEventType.StopSpeaking)
        );
    }
}
