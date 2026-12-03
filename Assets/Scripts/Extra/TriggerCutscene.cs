using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;

public class TriggerCutscene : MonoBehaviour
{
    public PlayableDirector timeline;
    [SerializeField] private RestartCutscene videoCutscene;

    [SerializeField] public PlayerFlashlight flashlight;

    [SerializeField] private string triggerTag = "Player";
    [SerializeField] private UnityEvent onCutsceneEnd = new UnityEvent();

    public UnityEvent OnCutsceneEnd => onCutsceneEnd;

    private bool hasTriggered;
    private bool isPlaying;
    private PlayerMovement playerMovement;
    private bool movementWasEnabled;
    private readonly Dictionary<Canvas, bool> canvasStates = new Dictionary<Canvas, bool>();
    private readonly Dictionary<PauseMenu, bool> pauseStates = new Dictionary<PauseMenu, bool>();

    void OnTriggerEnter(Collider other)
    {
        if (hasTriggered || !other.CompareTag(triggerTag))
        {
            return;
        }

        if (videoCutscene == null && timeline == null)
        {
            Debug.LogError("Assign a video cutscene or Timeline to this trigger.", this);
            return;
        }

        hasTriggered = true;
        isPlaying = true;
        HideUIAndDisablePausing();
        playerMovement = other.GetComponentInParent<PlayerMovement>();
        if (playerMovement != null)
        {
            movementWasEnabled = playerMovement.enabled;
            playerMovement.enabled = false;
        }
        if (flashlight != null)
            flashlight.ShutOff();

        if (videoCutscene != null)
        {
            videoCutscene.Finished += FinishCutscene;
            videoCutscene.gameObject.SetActive(true);
            videoCutscene.Play();
        }
        else
        {
            timeline.stopped += OnTimelineStopped;
            timeline.gameObject.SetActive(true);
            timeline.enabled = true;
            timeline.time = 0;
            timeline.Play();
        }
    }

    private void LateUpdate()
    {
        if (isPlaying)
            HideUIAndDisablePausing();
    }

    private void HideUIAndDisablePausing()
    {
        // Include inactive objects so UI opened during playback stays hidden too.
        foreach (PauseMenu pauseMenu in FindObjectsByType<PauseMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!pauseStates.ContainsKey(pauseMenu))
            {
                pauseStates.Add(pauseMenu, pauseMenu.enabled);
                if (pauseMenu.isActiveAndEnabled)
                    pauseMenu.Resume();
            }
            pauseMenu.enabled = false;
        }

        Transform cutsceneRoot = videoCutscene != null ? videoCutscene.transform : timeline.transform;
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (canvas.transform.IsChildOf(cutsceneRoot))
                continue;

            if (!canvasStates.ContainsKey(canvas))
                canvasStates.Add(canvas, canvas.enabled);
            canvas.enabled = false;
        }
    }

    private void OnTimelineStopped(PlayableDirector director)
    {
        FinishCutscene();
    }

    private void FinishCutscene()
    {
        if (!isPlaying)
            return;

        RestoreState();
        onCutsceneEnd?.Invoke();
    }

    private void RestoreState()
    {
        isPlaying = false;
        if (playerMovement != null)
        {
            playerMovement.enabled = movementWasEnabled;
            playerMovement = null;
        }
        if (videoCutscene != null)
            videoCutscene.Finished -= FinishCutscene;
        if (timeline != null)
            timeline.stopped -= OnTimelineStopped;

        foreach (var entry in canvasStates)
        {
            if (entry.Key != null)
                entry.Key.enabled = entry.Value;
        }
        canvasStates.Clear();

        foreach (var entry in pauseStates)
        {
            if (entry.Key != null)
                entry.Key.enabled = entry.Value;
        }
        pauseStates.Clear();
    }

    private void OnDisable()
    {
        RestoreState();
    }
}
