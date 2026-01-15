using UnityEngine;
using Unity.Services.Vivox;

public class VoiceAuditHook : MonoBehaviour
{
    private VivoxParticipant selfParticipant;

    private bool lastSpeechState = false;
    private float pollInterval = 0.2f;
    private float nextPollTime = 0f;

    private void Start()
    {
        Debug.Log("[VOICE AUDIT] VoiceAuditHook started");

        VivoxService.Instance.ParticipantAddedToChannel += OnParticipantAdded;
        VivoxService.Instance.ParticipantRemovedFromChannel += OnParticipantRemoved;
    }

    private void OnDestroy()
    {
        VivoxService.Instance.ParticipantAddedToChannel -= OnParticipantAdded;
        VivoxService.Instance.ParticipantRemovedFromChannel -= OnParticipantRemoved;

        if (lastSpeechState)
        {
            Debug.Log("[VOICE AUDIT] Destroy while speaking → forcing StopSpeaking");
            EmitStopSpeaking();
        }
    }

    private void OnParticipantAdded(VivoxParticipant participant)
    {
        if (!participant.IsSelf)
            return;

        selfParticipant = participant;
        lastSpeechState = participant.SpeechDetected;

        Debug.Log($"[VOICE AUDIT] Self participant added | Initial SpeechDetected = {lastSpeechState}");
    }

    private void OnParticipantRemoved(VivoxParticipant participant)
    {
        if (!participant.IsSelf)
            return;

        Debug.Log("[VOICE AUDIT] Self participant removed from channel");

        if (lastSpeechState)
        {
            Debug.Log("[VOICE AUDIT] Participant removed while speaking → StopSpeaking");
            EmitStopSpeaking();
        }

        selfParticipant = null;
    }

    private void Update()
    {
        if (selfParticipant == null)
            return;

        if (Time.time < nextPollTime)
            return;

        nextPollTime = Time.time + pollInterval;

        bool currentSpeechState = selfParticipant.SpeechDetected;

        if (currentSpeechState != lastSpeechState)
        {
            string user = AuditUserContext.CurrentUserName;
            Debug.Log(
                $"[VOICE AUDIT] SpeechDetected changed → {currentSpeechState} | User = {user}"
            );

            if (currentSpeechState)
            {
                EmitStartSpeaking();
            }
            else
            {
                EmitStopSpeaking();
            }

            lastSpeechState = currentSpeechState;
        }
    }

    private void EmitStartSpeaking()
    {
        string user = AuditUserContext.CurrentUserName;
        if (string.IsNullOrEmpty(user))
        {
            Debug.LogWarning("[VOICE AUDIT] StartSpeaking ignored (no user identity yet)");
            return;
        }

        Debug.Log($"[VOICE AUDIT] START_SPEAKING emitted | User = {user}");

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(user, AuditEventType.StartSpeaking)
        );
    }

    private void EmitStopSpeaking()
    {
        string user = AuditUserContext.CurrentUserName;
        if (string.IsNullOrEmpty(user))
        {
            Debug.LogWarning("[VOICE AUDIT] StopSpeaking ignored (no user identity yet)");
            return;
        }

        Debug.Log($"[VOICE AUDIT] STOP_SPEAKING emitted | User = {user}");

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(user, AuditEventType.StopSpeaking)
        );
    }
}
