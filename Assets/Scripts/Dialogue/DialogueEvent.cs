/*
 * Author: Brian Delaney
 * Created: 9/3/2026
 */

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class DialogueEvent : MonoBehaviour
{
    public enum TriggerMode { Collider, UnityEvent }

    [Serializable]
    public class SpeakerVoice
    {
        public AudioSource audioSource;

        [Tooltip("Use the first voice clip for every line spoken by this speaker.")]
        public bool useSameClipForEveryLine = false;

        public AudioClip[] voiceClips;
    }

    [Header("Dialogue Settings")]
    [Tooltip("Choose whether dialogue starts when the tagged object enters the trigger collider or when a Unity Event calls TriggerDialogue.")]
    [SerializeField] private TriggerMode triggerMode = TriggerMode.Collider;
    [SerializeField] List<string> speakerNames = new();
    [SerializeField] TextAsset dialogueFile;
    [SerializeField] DialogueSystem dialogueSystem;
    [SerializeField] private string triggerTag = "Player";
    [SerializeField] private bool eventTriggered = false;
    [SerializeField] private bool movementEnabled = true;

    [Tooltip("Use the Line Hold Duration configured on the Dialogue System.")]
    [SerializeField] private bool useSystemLineHoldDuration = true;

    [Tooltip("Used when Use System Line Hold Duration is disabled. Seconds to wait after each line finishes appearing before automatically advancing. Set to 0 to require the advance input.")]
    [Min(0f)]
    [SerializeField] private float autoAdvanceDelay = 0f;

    [Header("Dialogue Audio")]
    [SerializeField] private SpeakerVoice playerVoice;

    [Tooltip("Voice settings corresponding to each speaker in Speaker Names.")]
    [SerializeField] private List<SpeakerVoice> speakerVoices = new();

    [Header("Events")]
    [Tooltip("Invoked after the final line of this dialogue advances and player movement is restored.")]
    [SerializeField] private UnityEvent onDialogueEnded = new UnityEvent();

    private string playerName;
    private bool dialogueActive;
    private readonly List<List<string>> script = new();

    void OnTriggerEnter(Collider other)
    {
        if (triggerMode == TriggerMode.Collider &&
            !eventTriggered &&
            other.CompareTag(triggerTag))
        {
            BeginDialogue();
        }
    }

    // Select this method in a Unity Event when Trigger Mode is UnityEvent.
    public void TriggerDialogue()
    {
        if (triggerMode == TriggerMode.UnityEvent)
            BeginDialogue();
    }

    private void BeginDialogue()
    {
        if (eventTriggered || !isActiveAndEnabled)
            return;

        if (dialogueSystem == null || dialogueFile == null)
        {
            Debug.LogWarning(
                "Assign a Dialogue System and Dialogue File before triggering dialogue.",
                this
            );

            return;
        }

        playerName = dialogueSystem.GetPlayerName();
        eventTriggered = true;
        dialogueActive = true;

        ProcessText();
    }

    void ProcessText()
    {
        // Prevent duplicate lines when restarting the dialogue.
        script.Clear();

        List<DialogueSystem.LineVoice> lineVoices = new();

        int playerLineIndex = 0;
        int[] speakerLineIndices = new int[speakerNames.Count];

        string[] lines = dialogueFile.text.Split(
            new[] { "\r\n", "\r", "\n" },
            StringSplitOptions.RemoveEmptyEntries
        );

        foreach (string line in lines)
        {
            if (line.Length < 2)
                continue;

            string speaker;
            char speakerIndicator = line[0];

            SpeakerVoice voice = null;
            int voiceIndex = 0;

            // Determine the speaker and their corresponding voice settings.
            if (speakerIndicator == 'P')
            {
                speaker = playerName;
                voice = playerVoice;
                voiceIndex = playerLineIndex++;
            }
            else if (char.IsDigit(speakerIndicator) &&
                     (int)char.GetNumericValue(speakerIndicator) < speakerNames.Count)
            {
                int speakerIndex = (int)char.GetNumericValue(speakerIndicator);

                speaker = speakerNames[speakerIndex];
                voiceIndex = speakerLineIndices[speakerIndex]++;

                if (speakerIndex < speakerVoices.Count)
                    voice = speakerVoices[speakerIndex];
            }
            else
            {
                speaker = "ERROR";
            }

            List<string> attributedLine = new()
            {
                speaker + ": ",
                line.Substring(2)
            };

            script.Add(attributedLine);

            // Retrieve either the shared voice clip or the individual line's clip.
            AudioClip clip = null;

            if (voice != null &&
                voice.voiceClips != null &&
                voice.voiceClips.Length > 0)
            {
                int clipIndex = voice.useSameClipForEveryLine ? 0 : voiceIndex;

                if (clipIndex < voice.voiceClips.Length)
                    clip = voice.voiceClips[clipIndex];
            }

            lineVoices.Add(new DialogueSystem.LineVoice
            {
                Source = voice?.audioSource,
                Clip = clip
            });
        }

        if (script.Count == 0)
        {
            eventTriggered = false;
            dialogueActive = false;
            return;
        }

        dialogueSystem.StartDialogue(
            script,
            HandleDialogueEnded,
            useSystemLineHoldDuration ? dialogueSystem.DefaultAutoAdvanceDelay : autoAdvanceDelay,
            movementEnabled,
            lineVoices
        );
    }

    // Cancels this dialogue and allows it to be triggered again.
    public void StopAndResetDialogue()
    {
        if (dialogueActive)
        {
            dialogueActive = false;

            if (dialogueSystem != null)
                dialogueSystem.StopDialogue(HandleDialogueEnded);
        }

        eventTriggered = false;
        script.Clear();
    }

    private void HandleDialogueEnded()
    {
        if (this == null || !dialogueActive)
            return;

        dialogueActive = false;
        onDialogueEnded?.Invoke();
    }
}
