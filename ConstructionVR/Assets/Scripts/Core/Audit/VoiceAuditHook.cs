using UnityEngine;

public class VoiceAuditHook : MonoBehaviour
{
    private bool isSpeaking = false;
    private string userId;

    private void Start()
    {
        userId = SystemInfo.deviceUniqueIdentifier;

    }

    public void OnStartSpeaking()
    {
        if (isSpeaking) return;

        isSpeaking = true;
        FindObjectOfType<AuditLogger>()
            ?.LogEvent("[AUDIT] START_SPEAKING");
    }

    public void OnStopSpeaking()
    {
        if (!isSpeaking) return;

        isSpeaking = false;
        FindObjectOfType<AuditLogger>()
            ?.LogEvent("[AUDIT] STOP_SPEAKING");
    }
}