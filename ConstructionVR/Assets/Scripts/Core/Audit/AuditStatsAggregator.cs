using System.Collections.Generic;
using UnityEngine;

public class AuditStatsAggregator : MonoBehaviour
{
    public static AuditStatsAggregator Instance { get; private set; }

    private class ParticipantStats
    {
        public float joinTime = -1f;
        public float leaveTime = -1f;

        public float totalSpeakingTime = 0f;
        public float speakingStartTime = -1f; // -1 means not currently speaking

        public int interactionCount = 0;
        public float lastActivityTime = -1f;
    }

    private readonly Dictionary<string, ParticipantStats> statsByUser =
        new Dictionary<string, ParticipantStats>();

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

    public void ProcessEvent(AuditEvent auditEvent)
    {
        if (auditEvent == null || string.IsNullOrEmpty(auditEvent.userId))
            return;

        if (!statsByUser.TryGetValue(auditEvent.userId, out var stats))
        {
            stats = new ParticipantStats();
            statsByUser[auditEvent.userId] = stats;
        }

        stats.lastActivityTime = auditEvent.timestamp;

        switch (auditEvent.eventType)
        {
            case AuditEventType.Join:
                stats.joinTime = auditEvent.timestamp;
                break;

            case AuditEventType.Leave:
                ForceStopSpeakingIfNeeded(stats, auditEvent.timestamp);
                stats.leaveTime = auditEvent.timestamp;
                break;

            case AuditEventType.StartSpeaking:
                if (stats.speakingStartTime < 0f)
                {
                    stats.speakingStartTime = auditEvent.timestamp;
                }
                break;

            case AuditEventType.StopSpeaking:
                ForceStopSpeakingIfNeeded(stats, auditEvent.timestamp);
                break;

            case AuditEventType.Teleport:
                stats.interactionCount++;
                break;
        }
    }

    private void ForceStopSpeakingIfNeeded(ParticipantStats stats, float timestamp)
    {
        if (stats.speakingStartTime >= 0f)
        {
            stats.totalSpeakingTime += timestamp - stats.speakingStartTime;
            stats.speakingStartTime = -1f;
        }
    }

    // =======================
    // READ-ONLY API FOR UI
    // =======================

    public IEnumerable<string> GetAllUserIds()
    {
        return statsByUser.Keys;
    }

    public float GetTotalSpeakingTime(string userId)
    {
        return statsByUser.TryGetValue(userId, out var stats)
            ? stats.totalSpeakingTime
            : 0f;
    }

    public float GetJoinTime(string userId)
    {
        return statsByUser.TryGetValue(userId, out var stats)
            ? stats.joinTime
            : -1f;
    }

    public float GetLeaveTime(string userId)
    {
        return statsByUser.TryGetValue(userId, out var stats)
            ? stats.leaveTime
            : -1f;
    }

    public int GetInteractionCount(string userId)
    {
        return statsByUser.TryGetValue(userId, out var stats)
            ? stats.interactionCount
            : 0;
    }

    public float GetLastActivityTime(string userId)
    {
        return statsByUser.TryGetValue(userId, out var stats)
            ? stats.lastActivityTime
            : -1f;
    }
}
