using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class AuditLogger : MonoBehaviour
{
    [Serializable]
    private class AuditEventList
    {
        public List<AuditEvent> events;
    }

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

    private void OnApplicationQuit()
    {
        if (auditEvents.Count == 0)
            return;

        string json = JsonUtility.ToJson(new AuditEventList { events = auditEvents }, true);
        string fileName = $"audit_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.json";

        // Project root (parent of the Assets folder) so the file shows up in the project.
        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "AuditLogs");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, fileName);

        File.WriteAllText(path, json);
        Debug.Log($"[AuditLogger] Wrote {auditEvents.Count} events to {path}");
    }
}
