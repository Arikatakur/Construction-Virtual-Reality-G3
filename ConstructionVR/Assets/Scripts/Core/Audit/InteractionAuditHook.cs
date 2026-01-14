using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class InteractionAuditHook : MonoBehaviour
{
    private string userId;

    private void Start()
    {
        userId = SystemInfo.deviceUniqueIdentifier;
    }

    // Hook this to the XR Teleport / Select Enter event
    public void OnSelectEnter(SelectEnterEventArgs args)
    {
        if (AuditLogger.Instance == null)
            return;

        AuditLogger.Instance.LogEvent(
            new AuditEvent(userId, AuditEventType.Teleport)
        );
    }
}
