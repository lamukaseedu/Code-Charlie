/*
 * Author: Brian Delaney
 * Created: 10/22/2026
 * Edited By: Andres Rondon-Villarmosa
 * Edited: 12/02/2026
 */

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public class SlidingDoor : MonoBehaviour, IInteractable
{
    private enum DoorMode
    {
        Automatic,
        ManualStartsOpen,
        FuseLocked
    }

    [Header("Door Movement")]
    [SerializeField] private DoorMode doorMode;
    [SerializeField] private Transform door;
    [SerializeField] private float speed = 200f;
    [SerializeField] private float openHeight = 300f;

    [Tooltip("Seconds for a fuse-controlled door to lift from fully closed to fully open.")]
    [Min(0.1f)]
    [SerializeField] private float fuseLiftDuration = 2f;

    [Header("Enemy Navigation")]
    [Tooltip("Obstacle covering the doorway. Auto-found on the door panel when unassigned. Enabled until fully open. Exclude the moving door panel from the NavMesh bake.")]
    [SerializeField] private NavMeshObstacle doorwayObstacle;

    [Header("Keycard Lock")]
    [Tooltip("0 allows players and enemies to open the door without a keycard. Otherwise, only a player with a sufficient inventory keycard can unlock it.")]
    [Min(0)]
    [SerializeField] private int id = 0;

    [Header("Fuse Lock")]
    [SerializeField] private Item requiredFuse;
    [SerializeField] private string fusePrompt = "FUSE REQUIRED";

    [Header("Interaction Prompt")]
    [SerializeField] private string interactionPrompt = "KEYCARD REQUIRED";

    [Header("Hover Highlight")]
    [Tooltip("Renderers highlighted while looking at a locked door. Defaults to the moving door's child renderers.")]
    [SerializeField] private Renderer[] highlightRenderers;
    [SerializeField] private Color canUnlockColor = Color.green;
    [SerializeField] private Color cannotUnlockColor = Color.red;

    [Tooltip("Append the Hover Material while hovered instead of tinting the original materials.")]
    [SerializeField] private bool useHoverMaterial = false;

    [Tooltip("Optional transparent or additive highlight material. Extra material slots draw over the mesh's last submesh.")]
    [SerializeField] private Material hoverMaterial;

    [Header("Audio")]
    [SerializeField] private AudioSource keycardAudioSource;
    [SerializeField] private AudioClip accessDeniedClip;
    [SerializeField] private AudioClip unlockedClip;

    [Tooltip("Plays when a manual door starts closing from fully open.")]
    [SerializeField] private AudioClip shutClip;

    [Tooltip("Use a dedicated AudioSource for the lift sound. The clip plays once when the door opens from fully closed.")]
    [SerializeField] private AudioSource liftAudioSource;
    [SerializeField] private AudioClip liftClip;

    [Header("Events")]
    [Tooltip("Invoked when a keycard unlocks the door or a fuse is successfully installed.")]
    [SerializeField] private UnityEvent onUnlocked = new UnityEvent();

    private readonly HashSet<Collider> occupants = new HashSet<Collider>();

    private bool unlocked;
    private bool openedSinceUnlock;
    private bool manualDoorOpen = true;
    private bool fuseInstalled;

    private Vector3 closedPosition;
    private Vector3 openPosition;

    private bool isHovered;
    private bool isHighlighted;
    private Color currentHighlightColor;

    private PlayerInventory playerInventory;
    private Material hoverMaterialInstance;

    private readonly Dictionary<Renderer, Material[]> originalMaterials =
        new Dictionary<Renderer, Material[]>();

    private static readonly int BaseColorId =
        Shader.PropertyToID("_BaseColor");

    private static readonly int ColorId =
        Shader.PropertyToID("_Color");

    public int Id => id;

    private bool IsFuseLocked => doorMode == DoorMode.FuseLocked;

    private bool IsManual => doorMode != DoorMode.Automatic;

    public bool IsUnlocked => IsFuseLocked
        ? fuseInstalled
        : id == 0 || unlocked;

    private bool CanUseKeycard => !IsManual && !IsUnlocked;

    private bool CanUseFuse => IsFuseLocked && !fuseInstalled;

    public string InteractionPrompt => CanUseFuse
        ? fusePrompt
        : CanUseKeycard ? interactionPrompt : string.Empty;

    private void Awake()
    {
        manualDoorOpen = doorMode == DoorMode.ManualStartsOpen;

        if (doorwayObstacle == null && door != null)
            doorwayObstacle = door.GetComponentInChildren<NavMeshObstacle>(true);

        if (doorwayObstacle != null)
        {
            doorwayObstacle.carving = true;
            // Panel-mounted obstacles must update their cut while the door moves.
            doorwayObstacle.carveOnlyStationary = false;
        }

        if (highlightRenderers == null || highlightRenderers.Length == 0)
        {
            highlightRenderers = door != null
                ? door.GetComponentsInChildren<Renderer>(true)
                : GetComponentsInChildren<Renderer>(true);
        }
    }

    void Start()
    {
        closedPosition = door.localPosition;

        openPosition = closedPosition +
                       new Vector3(0, openHeight, 0);

        // Only doors configured to start open should snap to the open position.
        if (doorMode == DoorMode.ManualStartsOpen && manualDoorOpen)
            door.localPosition = openPosition;

        RefreshDoorwayObstacle();
    }

    void OnTriggerEnter(Collider other)
    {
        if (IsManual)
            return;

        // Track enemies even while locked.
        // Occupancy keeps unlocked doors open but never grants access.
        GameObject actor = other.attachedRigidbody != null
            ? other.attachedRigidbody.gameObject
            : other.gameObject;

        if (other.CompareTag("Player") ||
            other.CompareTag("Enemy") ||
            actor.CompareTag("Player") ||
            actor.CompareTag("Enemy"))
        {
            occupants.Add(other);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        occupants.Remove(other);
    }

    private void OnDisable()
    {
        Unhover();

        occupants.Clear();

        unlocked = false;
        openedSinceUnlock = false;
    }

    public void Hover()
    {
        isHovered = true;
        RefreshHighlight();
    }

    public void Unhover()
    {
        isHovered = false;
        RefreshHighlight();
    }

    private void RefreshHighlight()
    {
        bool highlighted = isHovered &&
                           isActiveAndEnabled &&
                           (CanUseKeycard || CanUseFuse);

        Color highlightColor = cannotUnlockColor;

        if (highlighted)
        {
            if (playerInventory == null)
                playerInventory = FindFirstObjectByType<PlayerInventory>();

            if (playerInventory != null)
            {
                bool hasRequiredItem = IsFuseLocked
                    ? requiredFuse != null &&
                      playerInventory.GetItemCount(requiredFuse) > 0
                    : playerInventory.HasKeycard(id);

                if (hasRequiredItem)
                    highlightColor = canUnlockColor;
            }
        }

        if (highlighted == isHighlighted &&
            (!highlighted || highlightColor == currentHighlightColor))
        {
            return;
        }

        isHighlighted = highlighted;
        currentHighlightColor = highlightColor;

        RestoreOriginalMaterials();

        if (highlightRenderers == null)
            return;

        if (useHoverMaterial && hoverMaterial != null)
        {
            if (!highlighted)
                return;

            // Keep tint changes local to this door.
            if (hoverMaterialInstance == null)
                hoverMaterialInstance = new Material(hoverMaterial);

            if (hoverMaterialInstance.HasProperty(BaseColorId))
                hoverMaterialInstance.SetColor(BaseColorId, highlightColor);
            else if (hoverMaterialInstance.HasProperty(ColorId))
                hoverMaterialInstance.SetColor(ColorId, highlightColor);

            if (hoverMaterialInstance.HasProperty("_EmissionColor"))
            {
                hoverMaterialInstance.SetColor(
                    "_EmissionColor",
                    highlightColor * 3f
                );
            }

            foreach (Renderer renderer in highlightRenderers)
            {
                if (renderer == null ||
                    originalMaterials.ContainsKey(renderer))
                {
                    continue;
                }

                Material[] materials = renderer.sharedMaterials;

                originalMaterials.Add(renderer, materials);

                Material[] highlightedMaterials =
                    new Material[materials.Length + 1];

                System.Array.Copy(
                    materials,
                    highlightedMaterials,
                    materials.Length
                );

                highlightedMaterials[materials.Length] =
                    hoverMaterialInstance;

                renderer.sharedMaterials = highlightedMaterials;
            }

            return;
        }

        var block = new MaterialPropertyBlock();

        foreach (Renderer renderer in highlightRenderers)
        {
            if (renderer == null)
                continue;

            Material[] materials = renderer.sharedMaterials;

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];

                if (material == null)
                    continue;

                int colorId = material.HasProperty(BaseColorId)
                    ? BaseColorId
                    : material.HasProperty(ColorId) ? ColorId : 0;

                if (colorId == 0)
                    continue;

                renderer.GetPropertyBlock(block, i);

                block.SetColor(
                    colorId,
                    highlighted
                        ? highlightColor
                        : material.GetColor(colorId)
                );

                if (material.HasProperty("_EmissionColor"))
                {
                    block.SetColor(
                        "_EmissionColor",
                        highlighted
                            ? highlightColor * 3f
                            : material.GetColor("_EmissionColor")
                    );
                }

                renderer.SetPropertyBlock(block, i);
            }
        }
    }

    private void RestoreOriginalMaterials()
    {
        foreach (KeyValuePair<Renderer, Material[]> entry in originalMaterials)
        {
            if (entry.Key != null)
                entry.Key.sharedMaterials = entry.Value;
        }

        originalMaterials.Clear();
    }

    private void OnDestroy()
    {
        RestoreOriginalMaterials();

        if (hoverMaterialInstance != null)
            Destroy(hoverMaterialInstance);
    }

    // Closes a manually controlled door.
    public void ShutDoor()
    {
        if (!IsManual || !manualDoorOpen)
            return;

        manualDoorOpen = false;

        if (door.localPosition.Equals(openPosition))
            PlayDoorSound(shutClip);
    }

    // Opens a manually controlled door.
    public void OpenDoor()
    {
        if (IsManual)
            manualDoorOpen = true;
    }

    private void RefreshInteractionFeedback()
    {
        RefreshHighlight();

        FindFirstObjectByType<PlayerInteraction>()?.RefreshPrompt(this);
    }

    public void Interact()
    {
        if (!CanUseKeycard && !CanUseFuse)
            return;

        PlayerInventory inventory =
            FindFirstObjectByType<PlayerInventory>();

        if (IsFuseLocked)
        {
            TryInstallFuse(inventory);
            return;
        }

        TryUnlock(inventory);
    }

    // Validates the player's keycard.
    public bool TryUnlock(PlayerInventory inventory)
    {
        if (IsFuseLocked)
            return TryInstallFuse(inventory);

        if (!isActiveAndEnabled || !CanUseKeycard)
            return false;

        if (inventory != null &&
            (!inventory.isActiveAndEnabled || inventory.IsOpen))
        {
            return false;
        }

        if (inventory == null || !inventory.HasKeycard(id))
        {
            PlayDoorSound(accessDeniedClip);
            return false;
        }

        // Prevent repeated use until this opening cycle is complete.
        unlocked = true;
        openedSinceUnlock = false;

        RefreshInteractionFeedback();

        PlayDoorSound(unlockedClip);

        onUnlocked?.Invoke();

        return true;
    }

    // Validates and consumes the required fuse.
    public bool TryInstallFuse(PlayerInventory inventory)
    {
        if (!isActiveAndEnabled || !CanUseFuse)
            return false;

        if (inventory != null &&
            (!inventory.isActiveAndEnabled || inventory.IsOpen))
        {
            return false;
        }

        if (requiredFuse == null)
        {
            Debug.LogWarning("Assign a required fuse to the door.", this);
            return false;
        }

        if (inventory == null ||
            inventory.GetItemCount(requiredFuse) < 1)
        {
            PlayDoorSound(accessDeniedClip);
            return false;
        }

        // Prevent repeated installation while the inventory updates.
        fuseInstalled = true;

        if (!inventory.TryConsumeItem(requiredFuse, 1))
        {
            fuseInstalled = false;

            PlayDoorSound(accessDeniedClip);

            return false;
        }

        // Restore power and permanently unlock normal fuse interaction.
        OpenDoor();

        RefreshInteractionFeedback();

        PlayDoorSound(unlockedClip);

        onUnlocked?.Invoke();

        return true;
    }

    void Update()
    {
        if (IsManual)
        {
            MoveDoor(
                manualDoorOpen,
                playLiftAudio: IsFuseLocked
            );

            RefreshHighlight();

            return;
        }

        // Destroyed or disabled colliders may not send OnTriggerExit.
        occupants.RemoveWhere(occupant =>
            occupant == null ||
            !occupant.enabled ||
            !occupant.gameObject.activeInHierarchy
        );

        bool shouldOpen = IsUnlocked && occupants.Count > 0;

        if (shouldOpen && unlocked)
            openedSinceUnlock = true;

        MoveDoor(shouldOpen, playLiftAudio: true);

        // Consume keycard access after everyone leaves
        // and the door finishes closing.
        if (unlocked &&
            openedSinceUnlock &&
            occupants.Count == 0 &&
            door.localPosition == closedPosition)
        {
            unlocked = false;
            openedSinceUnlock = false;

            FindFirstObjectByType<PlayerInteraction>()?.RefreshPrompt(this);
        }

        RefreshHighlight();
    }

    private void MoveDoor(bool shouldOpen, bool playLiftAudio)
    {
        Vector3 previousPosition = door.localPosition;

        Vector3 doorPosition = shouldOpen
            ? openPosition
            : closedPosition;

        float moveSpeed = speed;

        // Give the fuse door a predictable opening duration in local space.
        if (IsFuseLocked && shouldOpen)
        {
            moveSpeed = Vector3.Distance(closedPosition, openPosition) /
                        Mathf.Max(0.1f, fuseLiftDuration);
        }

        door.localPosition = Vector3.MoveTowards(
            previousPosition,
            doorPosition,
            moveSpeed * Time.deltaTime
        );

        bool moved = !door.localPosition.Equals(previousPosition);

        if (playLiftAudio &&
            shouldOpen &&
            moved &&
            previousPosition.Equals(closedPosition))
        {
            PlayLiftAudio();
        }

        RefreshDoorwayObstacle();
    }

    private void PlayDoorSound(AudioClip clip)
    {
        if (clip != null &&
            keycardAudioSource != null &&
            keycardAudioSource.isActiveAndEnabled)
        {
            keycardAudioSource.PlayOneShot(clip);
        }
    }

    private void PlayLiftAudio()
    {
        if (liftClip != null &&
            liftAudioSource != null &&
            liftAudioSource.isActiveAndEnabled &&
            (!liftAudioSource.isPlaying ||
             (IsFuseLocked && liftAudioSource == keycardAudioSource)))
        {
            // The power-on sound may already be playing on the same source.
            liftAudioSource.PlayOneShot(liftClip);
        }
    }

    private void RefreshDoorwayObstacle()
    {
        if (doorwayObstacle != null)
        {
            doorwayObstacle.enabled =
                door.localPosition != openPosition;
        }
    }
}
