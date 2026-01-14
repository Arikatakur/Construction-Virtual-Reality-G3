using UnityEngine;
using Unity.Services.Vivox;

public class VoiceAuditHook : MonoBehaviour
{
    private string userId;
    private VivoxParticipant selfParticipant;

    private bool lastSpeechState = false;
    private float pollInterval = 0.2f;
    private float nextPollTime = 0f;

    private void Start()
    {
        userId = SystemInfo.deviceUniqueIdentifier;

        VivoxService.Instance.ParticipantAddedToChannel += OnParticipantAdded;
        VivoxService.Instance.ParticipantRemovedFromChannel += OnParticipantRemoved;
    }

    private void OnDestroy()
    {
        VivoxService.Instance.ParticipantAddedToChannel -= OnParticipantAdded;
        VivoxService.Instance.ParticipantRemovedFromChannel -= OnParticipantRemoved;

        // Safety: close speaking interval if still open
        if (lastSpeechState)
        {
            EmitStopSpeaking();
        }
    }

    private void OnParticipantAdded(VivoxParticipant participant)
    {
        if (!participant.IsSelf)
            return;

        selfParticipant = participant;
        lastSpeechState = participant.SpeechDetected;
    }

    private void OnParticipantRemoved(VivoxParticipant participant)
    {
        if (!participant.IsSelf)
            return;

        if (lastSpeechState)
        {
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
            Debug.Log($"Vivox SpeechDetected changed: {currentSpeechState}");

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
        AuditLogger.Instance?.LogEvent(
            new AuditEvent(userId, AuditEventType.StartSpeaking)
        );
    }

    private void EmitStopSpeaking()
    {
        AuditLogger.Instance?.LogEvent(
            new AuditEvent(userId, AuditEventType.StopSpeaking)
        );
    }
}
