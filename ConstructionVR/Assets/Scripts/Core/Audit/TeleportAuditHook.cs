using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class TeleportAuditHook : MonoBehaviour
{
    private static bool nextTeleportIsAuditable = false;

    private string userId;
    private UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationProvider teleportationProvider;

    private void Awake()
    {
        userId = SystemInfo.deviceUniqueIdentifier;

        teleportationProvider = GetComponent<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationProvider>();
        if (teleportationProvider == null)
        {
            Debug.LogError("TeleportAuditHook: TeleportationProvider not found.");
            return;
        }

        teleportationProvider.endLocomotion += OnEndLocomotion;
    }

    private void OnDestroy()
    {
        if (teleportationProvider != null)
        {
            teleportationProvider.endLocomotion -= OnEndLocomotion;
        }
    }

    public static void MarkNextTeleport()
    {
        nextTeleportIsAuditable = true;
    }

    private void OnEndLocomotion(LocomotionSystem locomotionSystem)
    {
        if (!(locomotionSystem is UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationProvider))
            return;

        if (!nextTeleportIsAuditable)
            return;

        nextTeleportIsAuditable = false;

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(userId, AuditEventType.Teleport)
        );
    }
}
