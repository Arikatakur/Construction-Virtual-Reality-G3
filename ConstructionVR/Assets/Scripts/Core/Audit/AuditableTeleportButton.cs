using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class AuditableTeleportButton : MonoBehaviour
{
    // XR Select Exited event (must match signature)
    public void OnTeleportButtonUsed(SelectExitEventArgs args)
    {
        string user = AuditUserContext.CurrentUserName;
        if (string.IsNullOrEmpty(user))
            return;

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(user, AuditEventType.Teleport)
        );
    }
}
