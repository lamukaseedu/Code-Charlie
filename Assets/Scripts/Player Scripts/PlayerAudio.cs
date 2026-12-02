/*
 * Author: Savio Xavier
 * Created: 10/20/2026
 * Edited By: Savio Xavier
 * Edited: 11/12/2026
 */

using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(AudioSource))]
public class PlayerAudio : MonoBehaviour
{
    [Header("Clips")]
    [Tooltip("One step per clip. Plays in list order, then starts again. Empty entries are skipped.")]
    [SerializeField] private List<AudioClip> footstepClips = new List<AudioClip>();
    [SerializeField] private AudioClip damageClip;

    [Header("Footsteps")]
    [Tooltip("Automatically found on a child camera when left empty.")]
    [SerializeField] private PlayerViewBobbing viewBobbing;
    [SerializeField] private float walkPitch = 1f;
    [SerializeField] private float sprintPitch = 1.2f;
    [Tooltip("Crouching footstep volume relative to walking. 0.5 means 50%.")]
    [SerializeField, Range(0f, 1f)] private float crouchVolumeMultiplier = 0.5f;

    [SerializeField, Min(0f)] private float footstepFadeOutTime = 0.15f;
    private float footstepGain;

    private AudioSource oneShotSource;
    private AudioSource footstepSource;
    private PlayerMovement movement;
    private CharacterController controller;
    private Health health;
    private int nextFootstepIndex;

    private void Awake()
    {
        oneShotSource = GetComponent<AudioSource>();
        oneShotSource.playOnAwake = false;
        oneShotSource.spatialBlend = 0f;
        oneShotSource.loop = false;

        footstepSource = gameObject.AddComponent<AudioSource>();
        footstepSource.playOnAwake = false;
        footstepSource.spatialBlend = 0f;
        footstepSource.loop = false;
        footstepSource.outputAudioMixerGroup = oneShotSource.outputAudioMixerGroup;

        movement = GetComponent<PlayerMovement>();
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        if (viewBobbing == null)
            viewBobbing = GetComponentInChildren<PlayerViewBobbing>(true);
        if (viewBobbing == null)
            Debug.LogWarning("PlayerAudio needs PlayerViewBobbing on a child camera for footsteps.", this);
        ApplySoundVolume();
    }

    private void OnEnable()
    {
        GameSettings.VolumesChanged += ApplySoundVolume;
        ApplySoundVolume();

        if (viewBobbing != null)
            viewBobbing.Stepped += PlayFootstep;

        if (health != null)
            health.OnDamaged.AddListener(PlayDamage);
    }

    private void OnDisable()
    {
        GameSettings.VolumesChanged -= ApplySoundVolume;
        if (viewBobbing != null)
            viewBobbing.Stepped -= PlayFootstep;

        if (health != null)
            health.OnDamaged.RemoveListener(PlayDamage);

        if (footstepSource != null)
            footstepSource.Stop();
        footstepGain = 0f;
    }

    private void Update()
    {
        bool gamePaused = Time.timeScale <= 0f;
        bool shouldPlay =
            !gamePaused &&
            movement != null &&
            movement.isActiveAndEnabled &&
            movement.CheckMovement() &&
            controller != null &&
            controller.isGrounded &&
            new Vector2(controller.velocity.x, controller.velocity.z).sqrMagnitude > 0.01f;

        if (shouldPlay)
        {
            footstepGain = 1f;
            footstepSource.pitch = movement.IsSprinting ? sprintPitch : walkPitch;
        }
        else if (gamePaused || footstepFadeOutTime <= 0f)
        {
            footstepGain = 0f;
        }
        else
        {
            footstepGain = Mathf.MoveTowards(
                footstepGain, 0f, Time.deltaTime / footstepFadeOutTime);
        }

        ApplyFootstepVolume();

        if (footstepGain <= 0f && footstepSource.isPlaying)
            footstepSource.Stop();
    }

    private void PlayFootstep()
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f) return;

        AudioClip clip = null;
        for (int i = 0; i < footstepClips.Count; i++)
        {
            nextFootstepIndex %= footstepClips.Count;
            clip = footstepClips[nextFootstepIndex];
            nextFootstepIndex = (nextFootstepIndex + 1) % footstepClips.Count;
            if (clip != null) break;
        }
        if (clip == null) return;

        footstepGain = 1f;
        footstepSource.pitch = movement != null && movement.IsSprinting ? sprintPitch : walkPitch;
        ApplyFootstepVolume();
        footstepSource.PlayOneShot(clip);
    }

    private void PlayDamage()
    {
        GameAudio.PlayOneShot(oneShotSource, damageClip);
    }

    private void ApplySoundVolume()
    {
        float soundVolume = GameSettings.GetSoundVolume();
        ApplyFootstepVolume();
        if (oneShotSource != null)
            oneShotSource.volume = soundVolume;
    }

    private void ApplyFootstepVolume()
    {
        if (footstepSource == null) return;
        float multiplier = movement != null && movement.IsCrouching
            ? Mathf.Clamp01(crouchVolumeMultiplier) : 1f;
        footstepSource.volume = GameSettings.GetSoundVolume() * multiplier * footstepGain;
    }
}
