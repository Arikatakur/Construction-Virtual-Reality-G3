using UnityEngine;

public class PlayerAuditHook : MonoBehaviour
{
    private string userId;

    private void Start()
    {
        userId = SystemInfo.deviceUniqueIdentifier;

        if (AuditLogger.Instance != null)
        {
            AuditLogger.Instance.LogEvent(
                new AuditEvent(userId, AuditEventType.Join)
            );
        }
    }

    private void OnDestroy()
    {
        if (AuditLogger.Instance != null)
        {
            // Leave implicitly forces StopSpeaking via the aggregator
            AuditLogger.Instance.LogEvent(
                new AuditEvent(userId, AuditEventType.Leave)
            );
        }
    }
}
