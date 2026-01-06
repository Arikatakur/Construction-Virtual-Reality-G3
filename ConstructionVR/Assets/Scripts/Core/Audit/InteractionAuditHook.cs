using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class InteractionAuditHook : MonoBehaviour
{
    private string userId;

    private void Start()
    {
        userId = SystemInfo.deviceUniqueIdentifier;
    }

    public void OnSelectEnter(SelectEnterEventArgs args)
    {
        FindObjectOfType<AuditLogger>()
         ?.LogEvent("[AUDIT] INTERACTION | Teleport");

    }
}