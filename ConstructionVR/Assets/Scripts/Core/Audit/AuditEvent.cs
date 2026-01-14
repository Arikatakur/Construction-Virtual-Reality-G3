using System;
using UnityEngine;

public enum AuditEventType
{
    Join,
    Leave,
    StartSpeaking,
    StopSpeaking,
    Teleport
}

[Serializable]
public class AuditEvent
{
    public string userId;
    public AuditEventType eventType;
    public float timestamp;

    public AuditEvent(string userId, AuditEventType eventType)
    {
        this.userId = userId;
        this.eventType = eventType;
        this.timestamp = Time.time;
    }
}
