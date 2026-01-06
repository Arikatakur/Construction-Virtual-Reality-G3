using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class AuditLogger : MonoBehaviour
{
    public static AuditLogger Instance { get; private set; }

    private List<string> auditTrail = new List<string>();
    private string filePath;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        filePath = Path.Combine(Application.persistentDataPath, "audit_log.json");
    }

    // 🔹 נקרא מכל ה-Hooks
    public void LogEvent(string auditEvent)
    {
        auditTrail.Add(auditEvent);
        SaveAuditToFile();
    }

    // 🔹 נדרש ע"י AuditTrailViewer
    public List<string> GetAuditTrail()
    {
        return new List<string>(auditTrail);
    }

    // 🔹 נדרש ע"י AuditTrailViewer
    public void SaveAuditToFile()
    {
        string json = JsonUtility.ToJson(
            new AuditWrapper { logs = auditTrail }, true);

        File.WriteAllText(filePath, json);
    }

    [System.Serializable]
    private class AuditWrapper
    {
        public List<string> logs;
    }
}