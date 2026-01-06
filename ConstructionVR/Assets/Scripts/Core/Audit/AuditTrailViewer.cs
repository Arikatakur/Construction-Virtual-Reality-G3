using TMPro;
using UnityEngine;
using System.Text;

public class AuditTrailViewer : MonoBehaviour
{
    public TextMeshProUGUI auditText;
    public float refreshInterval = 1f;

    void Start()
    {
        InvokeRepeating(nameof(UpdateAuditTrail), 1f, refreshInterval);
    }

    void UpdateAuditTrail()
    {
        if (AuditLogger.Instance == null || auditText == null)
            return;

        var logs = AuditLogger.Instance.GetAuditTrail();

        StringBuilder sb = new StringBuilder();
        foreach (var log in logs)
        {
            sb.AppendLine(log);
        }

        auditText.text = sb.ToString();
    }
}