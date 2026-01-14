using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class AuditableTeleportButton : MonoBehaviour
{
    private string userId;

    private void Start()
    {
        userId = SystemInfo.deviceUniqueIdentifier;
    }

    // XR Select Exited event (must match signature)
    public void OnTeleportButtonUsed(SelectExitEventArgs args)
    {
        AuditLogger.Instance?.LogEvent(
            new AuditEvent(userId, AuditEventType.Teleport)
        );
    }
}
