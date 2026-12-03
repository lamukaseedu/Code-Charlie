/*
 * Author: Savio Xavier
 * Created: 10/20/2026
 */

using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class EnemyAudio : MonoBehaviour
{
    [SerializeField] private AudioClip[] attackClips;
    [SerializeField] private AudioClip[] damageClips;
    [Header("Player Spotted")]
    [SerializeField] private AudioClip[] spottedClips;
    [Range(0f, 1f)]
    [SerializeField] private float spottedVolume = 0.7f;
    [Tooltip("Seconds before any enemy can play another spotting sound. The enemy that plays the sound sets the shared cooldown.")]
    [Min(0f)]
    [SerializeField] private float globalSpottedCooldown = 10f;
    [Header("Audio Range")]
    [SerializeField] private float spatialBlend = 1f;
    [SerializeField] private float minDistance = 1f;
    [SerializeField] private float maxDistance = 20f;

    private AudioSource audioSource;
    private Health health;
    private EnemyAwareness awareness;
    private EnemyAwareness.AwarenessState previousAwarenessState;
    private static double nextGlobalSpottedTime = double.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSpottedCooldown()
    {
        nextGlobalSpottedTime = double.NegativeInfinity;
    }

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = spatialBlend;
        audioSource.minDistance = minDistance;
        audioSource.maxDistance = maxDistance;
        audioSource.rolloffMode = AudioRolloffMode.Linear;

        health = GetComponent<Health>();
        awareness = GetComponent<EnemyAwareness>();
    }

    private void OnEnable()
    {
        if (health != null)
            health.OnDamaged.AddListener(PlayDamage);
        if (awareness != null)
        {
            previousAwarenessState = awareness.State;
            awareness.StateChanged += OnAwarenessChanged;
        }
    }

    private void OnDisable()
    {
        if (health != null)
            health.OnDamaged.RemoveListener(PlayDamage);
        if (awareness != null)
            awareness.StateChanged -= OnAwarenessChanged;
    }

    private void OnAwarenessChanged(EnemyAwareness.AwarenessState state)
    {
        bool firstAlert = previousAwarenessState == EnemyAwareness.AwarenessState.Unaware &&
                          state == EnemyAwareness.AwarenessState.Alert;
        previousAwarenessState = state;

        if (firstAlert ||
            (state == EnemyAwareness.AwarenessState.Active && awareness.HasLineOfSightToPlayer))
            PlaySpotted();
    }

    private void PlaySpotted()
    {
        if (!isActiveAndEnabled || audioSource == null || !audioSource.isActiveAndEnabled ||
            (health != null && health.IsDead) || Time.timeAsDouble < nextGlobalSpottedTime ||
            spottedClips == null || spottedClips.Length == 0)
            return;

        // Empty Inspector slots must not consume the shared cooldown.
        int validCount = 0;
        foreach (AudioClip clip in spottedClips)
        {
            if (clip != null) validCount++;
        }
        if (validCount == 0) return;

        int selected = Random.Range(0, validCount);
        foreach (AudioClip clip in spottedClips)
        {
            if (clip == null) continue;
            if (selected-- != 0) continue;

            // Reserve before playback so enemies spotting together cannot overlap.
            // Also protect clips that are longer than the configured cooldown.
            float duration = clip.length / Mathf.Max(0.01f, Mathf.Abs(audioSource.pitch));
            nextGlobalSpottedTime = Time.timeAsDouble + Mathf.Max(globalSpottedCooldown, duration);
            audioSource.PlayOneShot(clip, Mathf.Clamp01(spottedVolume) * GameSettings.GetSoundVolume());
            return;
        }
    }

    public void PlayAttack()
    {
        if (!isActiveAndEnabled) return;
        GameAudio.PlayRandomOneShot(audioSource, attackClips);
    }

    private void PlayDamage()
    {
        GameAudio.PlayRandomOneShot(audioSource, damageClips);
    }
}
