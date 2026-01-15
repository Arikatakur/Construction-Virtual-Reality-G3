using UnityEngine;

public class PlayerAuditHook : MonoBehaviour
{
    private void Start()
    {
        string user = AuditUserContext.CurrentUserName;
        if (string.IsNullOrEmpty(user))
            return;

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(user, AuditEventType.Join)
        );
    }

    private void OnDestroy()
    {
        string user = AuditUserContext.CurrentUserName;
        if (string.IsNullOrEmpty(user))
            return;

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(user, AuditEventType.Leave)
        );
    }
}
