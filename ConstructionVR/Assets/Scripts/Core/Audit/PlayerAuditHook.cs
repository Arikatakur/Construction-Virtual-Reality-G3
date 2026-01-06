using UnityEngine;

public class PlayerAuditHook : MonoBehaviour
{
    private string userId;

    private void Start()
    {
        userId = SystemInfo.deviceUniqueIdentifier;
        FindObjectOfType<AuditLogger>()
            ?.LogEvent("[AUDIT] JOIN_MEETING | User:" + userId);
    }

    private void OnDestroy()
    {
        FindObjectOfType<AuditLogger>()
            ?.LogEvent("[AUDIT] LEAVE_MEETING | User:" + userId);
    }
}