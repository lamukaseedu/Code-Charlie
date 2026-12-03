using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Health))]
[DisallowMultipleComponent]
public class EnemyDeathSequence : MonoBehaviour
{
    [Header("Death Animation")]
    [SerializeField] private Animator animator;
    [SerializeField, Min(0f)] private float deathPoseDuration = 0.75f;
    [Tooltip("Vertical sprite offset while dead, in world units. Positive raises it; negative lowers it. Does not move the body collider.")]
    [SerializeField] private float spriteHeightOffset = 0f;
    [Header("Sprite Fade")]
    [SerializeField, Min(0f)] private float darkenDuration = 0.6f;
    [SerializeField, Min(0f)] private float fadeDuration = 1.2f;
    [Header("Corpse Collisions")]
    [Tooltip("Layers the dead enemy can collide with. Defaults to Environment only.")]
    [SerializeField] private LayerMask environmentLayers = 1 << 6;

    private Health health;
    private SpriteRenderer[] sprites;
    private Color[] originalColors;
    private Vector3[] appliedSpriteOffsets;
    private bool dying;
    private float darkness;
    private float transparency;
    private static readonly int DeadParameter = Animator.StringToHash("Dead");

    private void Awake()
    {
        health = GetComponent<Health>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        sprites = GetComponentsInChildren<SpriteRenderer>(true);
        originalColors = new Color[sprites.Length];
        appliedSpriteOffsets = new Vector3[sprites.Length];
    }

    private void OnEnable() => health.OnDamaged?.AddListener(CheckForDeath);
    private void OnDisable()
    {
        health.OnDamaged?.RemoveListener(CheckForDeath);
        RemoveSpriteOffsets();
    }

    private void CheckForDeath()
    {
        // Health updates CurrentHealth before notifying damage listeners.
        if (health.CurrentHealth <= 0f) BeginDeath();
    }

    private void Update()
    {
        // Remove last frame's offset before animation updates the sprite transforms.
        RemoveSpriteOffsets();
        if (health.IsDead) BeginDeath();
    }

    public void BeginDeath()
    {
        if (dying) return;
        dying = true;

        // Stop the motor before setting animation parameters: its shutdown resets Walk.
        foreach (MonoBehaviour behaviour in GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour is EnemyMovement || behaviour is EnemyAwareness ||
                behaviour is EnemyAttack || behaviour is EnemyDetection ||
                behaviour is EnemyKnockback || behaviour is EnemyWalkDemo ||
                behaviour is EnemyAudio || behaviour is EnemyFootsteps ||
                behaviour is AngleEnemyTowardsPlayer || behaviour is HealthZone)
            {
                behaviour.StopAllCoroutines();
                behaviour.enabled = false;
            }
        }

        if (animator != null)
        {
            animator.speed = 1f;
            animator.SetBool(DeadParameter, true);
        }

        foreach (Collider body in GetComponentsInChildren<Collider>(true))
        {
            if (body.isTrigger)
            {
                body.enabled = false;
                continue;
            }
            // Per-collider filtering leaves all living enemies' collision rules untouched.
            body.includeLayers = 0;
            body.excludeLayers = ~environmentLayers.value;
            body.layerOverridePriority = 100;
        }
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.constraints |= RigidbodyConstraints.FreezeRotation;
        }
        for (int i = 0; i < sprites.Length; i++)
        {
            if (sprites[i] != null) originalColors[i] = sprites[i].color;
        }
        StartCoroutine(FadeAndDestroy());
    }

    private IEnumerator FadeAndDestroy()
    {
        yield return new WaitForSeconds(deathPoseDuration);
        float elapsed = 0f;
        while (elapsed < darkenDuration)
        {
            darkness = elapsed / Mathf.Max(0.001f, darkenDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        darkness = 1f;

        elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            transparency = elapsed / Mathf.Max(0.001f, fadeDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        transparency = 1f;
        Destroy(gameObject);
    }

    private void LateUpdate()
    {
        if (!dying) return;
        // Apply after animation so animated sprite colors cannot undo the fade.
        for (int i = 0; i < sprites.Length; i++)
        {
            if (sprites[i] == null) continue;
            Color color = Color.Lerp(originalColors[i], Color.black, darkness);
            color.a = originalColors[i].a * (1f - transparency);
            sprites[i].color = color;
            if (sprites[i].transform != transform)
            {
                appliedSpriteOffsets[i] = Vector3.up * spriteHeightOffset;
                sprites[i].transform.position += appliedSpriteOffsets[i];
            }
        }
    }

    private void RemoveSpriteOffsets()
    {
        if (appliedSpriteOffsets == null) return;
        for (int i = 0; i < sprites.Length; i++)
        {
            if (sprites[i] != null)
                sprites[i].transform.position -= appliedSpriteOffsets[i];
            appliedSpriteOffsets[i] = Vector3.zero;
        }
    }
}
