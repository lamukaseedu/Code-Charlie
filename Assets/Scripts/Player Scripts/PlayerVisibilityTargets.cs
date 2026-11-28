using UnityEngine;

// Gives Lester three places to check: the player's head, torso, and legs.
// This script only supplies positions; it does not move the player.
[DisallowMultipleComponent]
public class PlayerVisibilityTargets : MonoBehaviour
{
    public enum BodyRegion { Head, Torso, Legs }

    [Header("Optional animated targets")]
    [Tooltip("Optional head bone or marker. Leave empty to use the controller-relative head position.")]
    [SerializeField] private Transform head;
    [Tooltip("Optional torso bone or marker. Leave empty to use the controller-relative torso position.")]
    [SerializeField] private Transform torso;
    [Tooltip("Optional leg bone or marker. Leave empty to use the controller-relative legs position.")]
    [SerializeField] private Transform legs;

    [Header("Controller-relative targets")]
    [Tooltip("Player's existing controller. Auto-found on this object if empty. Its current height includes crouching.")]
    [SerializeField] private CharacterController controller;
    [Tooltip("Fraction of controller height above its center. 0.5 is the top; -0.5 is the bottom.")]
    [Range(-0.5f, 0.5f)] [SerializeField] private float headHeight = 0.4f;
    [Range(-0.5f, 0.5f)] [SerializeField] private float torsoHeight = 0f;
    [Range(-0.5f, 0.5f)] [SerializeField] private float legsHeight = -0.35f;

    [Header("Fallback without a controller")]
    [Tooltip("Local position used only when both the head override and controller are missing.")]
    [SerializeField] private Vector3 headLocalPosition = new Vector3(0f, 0.8f, 0f);
    [SerializeField] private Vector3 torsoLocalPosition = Vector3.zero;
    [SerializeField] private Vector3 legsLocalPosition = new Vector3(0f, -0.7f, 0f);

    private bool controllerResolved;

    private void Awake() => ResolveController();

    private void Reset()
    {
        controller = GetComponent<CharacterController>();
        controllerResolved = true;
    }

    private void ResolveController()
    {
        // Find the player's movement capsule once, then reuse it.
        if (controllerResolved) return;
        if (controller == null) controller = GetComponent<CharacterController>();
        controllerResolved = true;
    }

    public bool TryGetPosition(BodyRegion region, out Vector3 position)
    {
        // Return one body point. False means there is no usable point to check.
        position = default;
        if (!isActiveAndEnabled) return false;
        ResolveController();
        Transform marker;
        float height;
        Vector3 fallback;
        switch (region)
        {
            case BodyRegion.Head: marker = head; height = headHeight; fallback = headLocalPosition; break;
            case BodyRegion.Torso: marker = torso; height = torsoHeight; fallback = torsoLocalPosition; break;
            case BodyRegion.Legs: marker = legs; height = legsHeight; fallback = legsLocalPosition; break;
            default: return false;
        }

        // Use an assigned bone/marker, or calculate this point from the player's body size.
        position = marker != null ? marker.position : GetPosition(transform, controller, height, fallback);
        return IsFinite(position);
    }

    // Older player objects without this script still get three default body points.
    public static bool TryGetFallbackPosition(Transform target, CharacterController controller,
        BodyRegion region, out Vector3 position)
    {
        position = default;
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        float height;
        Vector3 fallback;
        switch (region)
        {
            case BodyRegion.Head: height = 0.4f; fallback = new Vector3(0f, 0.8f, 0f); break;
            case BodyRegion.Torso: height = 0f; fallback = Vector3.zero; break;
            case BodyRegion.Legs: height = -0.35f; fallback = new Vector3(0f, -0.7f, 0f); break;
            default: return false;
        }
        position = GetPosition(target, controller, height, fallback);
        return IsFinite(position);
    }

    private static Vector3 GetPosition(Transform target, CharacterController controller,
        float normalizedHeight, Vector3 localFallback)
    {
        if (controller != null)
        {
            // Adjust the points to match the capsule's standing or crouching height.
            Vector3 local = controller.center + Vector3.up * (controller.height * Mathf.Clamp(normalizedHeight, -0.5f, 0.5f));
            // Convert a position on the player's body into a position in the level.
            return controller.transform.TransformPoint(local);
        }
        // Without a movement capsule, use the backup position relative to the player.
        return target.TransformPoint(localFallback);
    }

    private static bool IsFinite(Vector3 position)
    {
        return !float.IsNaN(position.x) && !float.IsInfinity(position.x) &&
            !float.IsNaN(position.y) && !float.IsInfinity(position.y) &&
            !float.IsNaN(position.z) && !float.IsInfinity(position.z);
    }
}
