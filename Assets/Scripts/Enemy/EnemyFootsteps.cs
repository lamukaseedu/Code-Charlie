using System;
using UnityEngine;

public class EnemyFootsteps : MonoBehaviour
{
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] footstepClips = new AudioClip[0];

    // Preserve the original clip on prefabs that have not set up the array yet.
    [SerializeField, HideInInspector] private AudioClip footstepClip;

    private AudioClip lastPlayedClip;

    public void PlayFootstep()
    {
        if (!isActiveAndEnabled || audioSource == null)
            return;

        AudioClip clip = SelectFootstepClip();
        if (clip == null)
            return;

        GameAudio.PlayOneShot(audioSource, clip);
        lastPlayedClip = clip;
    }

    private AudioClip SelectFootstepClip()
    {
        AudioClip selectedClip = null;
        AudioClip fallbackClip = footstepClip;
        int eligibleCount = 0;

        foreach (AudioClip clip in footstepClips)
        {
            if (clip == null)
                continue;

            fallbackClip = clip;
            if (clip == lastPlayedClip)
                continue;

            // Give each eligible array entry an equal chance without a temporary list.
            eligibleCount++;
            if (UnityEngine.Random.Range(0, eligibleCount) == 0)
                selectedClip = clip;
        }

        return selectedClip != null ? selectedClip : fallbackClip;
    }
}
