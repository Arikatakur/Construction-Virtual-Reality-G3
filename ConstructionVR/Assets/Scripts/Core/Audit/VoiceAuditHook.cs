using UnityEngine;
using Unity.Services.Vivox;

public class VoiceAuditHook : MonoBehaviour
{
    private VivoxParticipant selfParticipant;

    private bool isSpeaking = false;

    // Tune these if needed
    private const float SPEECH_START_THRESHOLD = 0.02f;
    private const float SPEECH_STOP_THRESHOLD = 0.01f;
    private const float POLL_INTERVAL = 0.15f;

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

        if (isSpeaking)
        {
            EmitStopSpeaking();
        }
    }

    private void OnParticipantAdded(VivoxParticipant participant)
    {
        if (!participant.IsSelf)
            return;

        selfParticipant = participant;
        Debug.Log("[VOICE AUDIT] Self participant added");
    }

    private void OnParticipantRemoved(VivoxParticipant participant)
    {
        if (!participant.IsSelf)
            return;

        if (isSpeaking)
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

        nextPollTime = Time.time + POLL_INTERVAL;

        float energy = (float)selfParticipant.AudioEnergy;

        if (!isSpeaking && energy > SPEECH_START_THRESHOLD)
        {
            Debug.Log($"[VOICE AUDIT] START speaking (energy={energy:F3})");
            isSpeaking = true;
            EmitStartSpeaking();
        }
        else if (isSpeaking && energy < SPEECH_STOP_THRESHOLD)
        {
            Debug.Log($"[VOICE AUDIT] STOP speaking (energy={energy:F3})");
            isSpeaking = false;
            EmitStopSpeaking();
        }
    }

    private void EmitStartSpeaking()
    {
        string user = AuditUserContext.CurrentUserName;
        if (string.IsNullOrEmpty(user))
            return;

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(user, AuditEventType.StartSpeaking)
        );
    }

    private void EmitStopSpeaking()
    {
        string user = AuditUserContext.CurrentUserName;
        if (string.IsNullOrEmpty(user))
            return;

        AuditLogger.Instance?.LogEvent(
            new AuditEvent(user, AuditEventType.StopSpeaking)
        );
    }
}
