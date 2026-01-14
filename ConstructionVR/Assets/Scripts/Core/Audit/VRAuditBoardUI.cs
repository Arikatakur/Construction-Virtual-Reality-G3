using System.Text;
using TMPro;
using UnityEngine;

public class VRAuditBoardUI : MonoBehaviour
{
    [Header("UI")]
    public TextMeshProUGUI boardText;

    [Header("Refresh")]
    public float refreshInterval = 1.5f;

    private float nextRefreshTime = 0f;

    private void Update()
    {
        if (Time.time >= nextRefreshTime)
        {
            RefreshBoard();
            nextRefreshTime = Time.time + refreshInterval;
        }
    }

    private void RefreshBoard()
    {
        if (boardText == null || AuditStatsAggregator.Instance == null)
            return;

        StringBuilder sb = new StringBuilder();

        sb.AppendLine("AUDIT SUMMARY");
        sb.AppendLine("----------------------------");

        foreach (var userId in AuditStatsAggregator.Instance.GetAllUserIds())
        {
            float speakingTime = AuditStatsAggregator.Instance.GetTotalSpeakingTime(userId);
            float joinTime = AuditStatsAggregator.Instance.GetJoinTime(userId);
            int interactions = AuditStatsAggregator.Instance.GetInteractionCount(userId);
            float lastActivity = AuditStatsAggregator.Instance.GetLastActivityTime(userId);

            sb.AppendLine($"User: {ShortUserId(userId)}");
            sb.AppendLine($"Speaking: {FormatDuration(speakingTime)}");
            sb.AppendLine($"Joined at: {FormatTimestamp(joinTime)}");
            sb.AppendLine($"Interactions: {interactions}");
            sb.AppendLine($"Last activity: {FormatTimestamp(lastActivity)}");
            sb.AppendLine("----------------------------");
        }

        boardText.text = sb.ToString();
    }

    private string FormatDuration(float seconds)
    {
        if (seconds <= 0f)
            return "0s";

        int mins = Mathf.FloorToInt(seconds / 60f);
        int secs = Mathf.FloorToInt(seconds % 60f);

        return $"{mins}m {secs}s";
    }

    private string FormatTimestamp(float time)
    {
        if (time < 0f)
            return "-";

        int mins = Mathf.FloorToInt(time / 60f);
        int secs = Mathf.FloorToInt(time % 60f);

        return $"{mins:D2}:{secs:D2}";
    }

    private string ShortUserId(string userId)
    {
        if (string.IsNullOrEmpty(userId))
            return "Unknown";

        return userId.Length > 6 ? userId.Substring(0, 6) : userId;
    }
}
