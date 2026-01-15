using System.Collections.Generic;
using UnityEngine;

public class AuditLogger : MonoBehaviour
{
    public static AuditLogger Instance { get; private set; }

    private readonly List<AuditEvent> auditEvents = new List<AuditEvent>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void LogEvent(AuditEvent auditEvent)
    {
        if (auditEvent == null)
            return;

        // Do not log until username is known
        if (string.IsNullOrEmpty(AuditUserContext.CurrentUserName))
            return;

        auditEvents.Add(auditEvent);

        if (AuditStatsAggregator.Instance != null)
        {
            AuditStatsAggregator.Instance.ProcessEvent(auditEvent);
        }
    }

    public IReadOnlyList<AuditEvent> GetAllEvents()
    {
        return auditEvents.AsReadOnly();
    }
}
