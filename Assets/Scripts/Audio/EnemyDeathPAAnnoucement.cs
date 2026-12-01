using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class EnemyDeathPAAnnouncement : MonoBehaviour
{
    [Header("Enemies")]
    [Tooltip("Assign the specific enemy instances in this scene.")]
    [SerializeField] private GameObject[] trackedEnemies = System.Array.Empty<GameObject>();

    [Header("PA Speaker")]
    [Tooltip("Use an AudioSource dedicated to PA announcements.")]
    [SerializeField] private AudioSource speaker;
    [SerializeField] private AudioClip allEnemiesDeadClip;

    private readonly HashSet<GameObject> remainingEnemies = new HashSet<GameObject>();
    private readonly Queue<AudioClip> announcements = new Queue<AudioClip>();

    private void Awake()
    {
        foreach (GameObject enemy in trackedEnemies)
        {
            if (enemy != null)
                remainingEnemies.Add(enemy);
        }
    }

    // Call this from the enemy's death event with its tracked GameObject.
    public void ReportEnemyDeath(GameObject enemy)
    {
        if (enemy == null || !remainingEnemies.Remove(enemy))
            return;

        if (remainingEnemies.Count == 0)
            QueueAnnouncement(allEnemiesDeadClip);
    }

    public void QueueAnnouncement(AudioClip clip)
    {
        if (clip != null)
            announcements.Enqueue(clip);
    }

    private void Update()
    {
        if (announcements.Count == 0 || speaker == null ||
            !speaker.isActiveAndEnabled || speaker.isPlaying)
            return;

        if (AudioListener.pause && !speaker.ignoreListenerPause)
            return;

        speaker.clip = announcements.Dequeue();
        speaker.loop = false;
        speaker.Play();
    }
}
