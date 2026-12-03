/*
 * Author: Lam Nguyen
 * Created: 9/17/2026
 */

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class WatchControl : MonoBehaviour
{
    [SerializeField, Tooltip("Objects to hide while the watch is open.")]
    private GameObject[] objectsToHideWhileOpen;
    [SerializeField] private CanvasGroup watchCanvasGroup;

    private readonly Dictionary<GameObject, bool> hiddenObjectStates = new Dictionary<GameObject, bool>();
    private PlayerInput playerInput;
    private PlayerMovement playerMovement;
    private Animator watchAnimator;
    private static readonly int ToggleTrigger = Animator.StringToHash("Toggle");
    private InputAction toggleAction;
    private InputAction lookAction;
    private bool watchEnabled = false;
    private PlayerInventory playerInventory;
    private PlayerInteraction playerInteraction;
    private bool opening;
    private bool closing;
    private bool interactionsSuspended;
    private bool interactionWasEnabled;

    public bool IsOpenOrTransitioning => watchEnabled || opening || closing;
    public bool IsOpen => watchEnabled && !closing;

    private void Awake()
    {
        playerInput = GetComponentInParent<PlayerInput>();
        playerMovement = GetComponentInParent<PlayerMovement>();
        playerInventory = GetComponentInParent<PlayerInventory>();
        playerInteraction = GetComponentInParent<PlayerInteraction>();
        watchAnimator = GetComponent<Animator>();
        toggleAction = playerInput.actions.FindAction("Watch/Toggle");
        lookAction = playerInput.actions["Look"];
        if (watchCanvasGroup == null)
            watchCanvasGroup = GetComponentInChildren<CanvasGroup>(true);
        UpdateInventoryInteraction();
    }

    private void OnEnable()
    {
        toggleAction?.Enable();
    }

    private void OnDisable()
    {
        if (watchCanvasGroup != null)
        {
            watchCanvasGroup.interactable = false;
            watchCanvasGroup.blocksRaycasts = false;
        }
        toggleAction?.Disable();
        if (IsOpenOrTransitioning)
        {
            DisableWatch();
        }
    }

    private void Update()
    {
        if (Time.timeScale == 0f || toggleAction == null || opening || closing)
            return;

        if (toggleAction.WasPressedThisFrame())
        {
            if (watchEnabled)
                RequestClose();
            else if (Cursor.lockState == CursorLockMode.Locked)
            {
                SuspendWorldInteractions();
                opening = true;
                watchAnimator.SetTrigger(ToggleTrigger);
            }
        }
    }

    private void LateUpdate()
    {
        UpdateInventoryInteraction();
    }

    private void UpdateInventoryInteraction()
    {
        if (watchCanvasGroup == null) return;
        bool canInteract = isActiveAndEnabled && IsOpen && Time.timeScale > 0f;
        watchCanvasGroup.interactable = canInteract;
        watchCanvasGroup.blocksRaycasts = canInteract;
    }

    public void RequestClose()
    {
        if (!watchEnabled || opening || closing || Time.timeScale == 0f)
            return;
        closing = true;
        watchAnimator.SetTrigger(ToggleTrigger);
    }

    public void EnableWatch()
    {
        opening = false;
        watchEnabled = true;
        HideConfiguredObjects();
        playerMovement.SetMovementEnabled(false);
        lookAction.Disable();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (playerInventory != null) playerInventory.SetOpen(true);
    }

    public void DisableWatch()
    {
        opening = false;
        closing = false;
        watchEnabled = false;
        RestoreHiddenObjects();
        if (playerInventory != null) playerInventory.SetOpen(false);
        if (Time.timeScale == 0f)
            return;
        RestorePlayerControls();
    }

    private void HideConfiguredObjects()
    {
        if (objectsToHideWhileOpen == null)
            return;

        foreach (GameObject target in objectsToHideWhileOpen)
        {
            if (target == null || hiddenObjectStates.ContainsKey(target))
                continue;

            // Keep this controller active so it can close the watch and restore objects.
            if (transform.IsChildOf(target.transform))
                continue;

            hiddenObjectStates.Add(target, target.activeSelf);
            target.SetActive(false);
        }
    }

    private void RestoreHiddenObjects()
    {
        foreach (KeyValuePair<GameObject, bool> entry in hiddenObjectStates)
        {
            if (entry.Key != null)
                entry.Key.SetActive(entry.Value);
        }

        hiddenObjectStates.Clear();
    }

    // PauseMenu enables the player map on resume; reapply the watch's restrictions.
    public void RestorePlayerControls()
    {
        if (Time.timeScale == 0f)
            return;

        RestoreWorldInteractions();
        playerMovement.SetMovementEnabled(!watchEnabled);
        if (watchEnabled)
            lookAction.Disable();
        else
            lookAction.Enable();
        Cursor.lockState = watchEnabled ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = watchEnabled;
    }

    private void SuspendWorldInteractions()
    {
        if (interactionsSuspended) return;

        interactionWasEnabled = playerInteraction != null && playerInteraction.enabled;
        interactionsSuspended = true;

        if (playerInteraction != null) playerInteraction.enabled = false;
    }

    private void RestoreWorldInteractions()
    {
        if (!interactionsSuspended) return;

        if (playerInteraction != null) playerInteraction.enabled = interactionWasEnabled;

        interactionsSuspended = false;
    }

}
