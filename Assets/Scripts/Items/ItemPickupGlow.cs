using UnityEngine;

[DisallowMultipleComponent]
public class ItemPickupGlow : MonoBehaviour
{
    [Tooltip("Particle system prefab to spawn as a child of this pickup.")]
    [SerializeField] private ParticleSystem glowPrefab;
    [Tooltip("Position of the glow relative to this item.")]
    [SerializeField] private Vector3 localOffset;
    [SerializeField] private Vector3 localRotation;
    [SerializeField] private Vector3 localScale = Vector3.one;

    private ParticleSystem glowInstance;

    private void Start()
    {
        if (glowPrefab == null)
        {
            Debug.LogWarning("Assign a Glow Prefab to ItemPickupGlow.", this);
            return;
        }

        // Create after Awake so the pickup's highlight setup only caches item renderers.
        glowInstance = Instantiate(glowPrefab, transform, false);
        glowInstance.transform.localPosition = localOffset;
        glowInstance.transform.localRotation = Quaternion.Euler(localRotation);
        glowInstance.transform.localScale = localScale;
        glowInstance.gameObject.SetActive(true);
        glowInstance.Play(true);
    }

    private void OnEnable()
    {
        if (glowInstance != null)
            glowInstance.Play(true);
    }

    private void OnDisable()
    {
        if (glowInstance != null)
            glowInstance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnDestroy()
    {
        if (glowInstance != null)
            Destroy(glowInstance.gameObject);
    }
}
