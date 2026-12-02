/*
 * Author: Savio Xavier
 * Created: 8/30/2026
 * Edited By: Andres Rondon-Villarmosa
 * Edited: 9/10/2026
 * Edited By: Savio Xavier
 * Edited: 10/20/2026
 * Edited By: Shelton Joseph
 * Edited 11/19/2026
 */

using System;
using UnityEngine;
<<<<<<< HEAD
using System.Runtime.CompilerServices;
using System.Collections;
=======
using UnityEngine.Events;
>>>>>>> main

public interface IDamageable
{
    void TakeDamage(float amount);
}

public class Health : MonoBehaviour, IDamageable
{
    [SerializeField] float maxHealth = 10f;
    [SerializeField] bool destroyOnDeath = true;

    [Header("Health Events")]
    [SerializeField] private UnityEvent onDamaged;
    [SerializeField] private UnityEvent onDeath;
    [SerializeField] private UnityEvent<float> onHealthChanged;

<<<<<<< HEAD
    [SerializeField] private Animator medkit;
=======
    [Header("Damage Audio")]
    [SerializeField] private AudioSource damageAudioSource;
    [SerializeField] private AudioClip[] damageGrunts = new AudioClip[3];

>>>>>>> main
    private float currentHealth;
    private bool isDead;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public float HealthPercent => maxHealth <= 0f ? 0f : currentHealth / maxHealth;
    public bool IsDead => isDead;
    public UnityEvent OnDamaged => onDamaged;
    public UnityEvent<float> OnHealthChanged => onHealthChanged;
    public event System.Action<GameObject> DamagedBy;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    // Subtracts damage and destroys the object at 0 health
    public void TakeDamage(float amount)
    {
        TakeDamage(amount, null);
    }

    // Weapon hits supply their owner; environmental damage can continue using the original overload.
    public void TakeDamage(float amount, GameObject source)
    {
        if (isDead || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        PlayDamageGrunt();
        onDamaged?.Invoke();
        onHealthChanged?.Invoke(HealthPercent);

        if (currentHealth <= 0f)
        {
            Die();
        }
        else if (!isDead)
        {
            DamagedBy?.Invoke(source);
        }
    }

    private void PlayDamageGrunt()
    {
        if (damageAudioSource == null || damageGrunts == null || damageGrunts.Length == 0)
            return;

        int index = UnityEngine.Random.Range(0, damageGrunts.Length);
        AudioClip clip = damageGrunts[index];

        if (clip != null)
            GameAudio.PlayOneShot(damageAudioSource, clip);
    }

    public void Heal(float amount)
    {
        if (isDead || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        onHealthChanged?.Invoke(HealthPercent);
        if (medkit != null)
        {
            medkit.SetTrigger("heal");
        }
        StartCoroutine(HealCooldown());
    }

    private IEnumerator HealCooldown()
    {
        yield return new WaitForSeconds(1.5f);
    }


    private void Die()
    {
        isDead = true;
        onDeath?.Invoke();

        if (destroyOnDeath)
        {
            Destroy(gameObject);
        }
    }

    [ContextMenu("Debug Take Damage")]
    private void DebugTakeDamage()
    {
        TakeDamage(10f);
    }

    [ContextMenu("Debug Heal")]
    private void DebugHeal()
    {
        Heal(10f);
    }
}
