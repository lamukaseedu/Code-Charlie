/*
 * Author: Savio Xavier
 * Created: 8/30/2026
 */

using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerFlashlight : MonoBehaviour
{
    [SerializeField] Light flashlight;

    private InputAction flashlightAction;
    private bool minigameLocked;
    private bool wasOnBeforeMinigame;



    private void Awake()
    {
        PlayerInput playerInput = GetComponentInParent<PlayerInput>();
        flashlightAction = playerInput.actions["Flashlight"];
    }

    private void Start()
    {
        flashlight.enabled = false;
    }

    public void SetMinigameLocked(bool locked)
    {
        if (minigameLocked == locked)
            return;

        if (locked)
            wasOnBeforeMinigame = flashlight.enabled;

        minigameLocked = locked;
        flashlight.enabled = !locked && wasOnBeforeMinigame;
    }

    private void Update()
    {
        if (!minigameLocked && flashlightAction.WasPressedThisFrame())
        {
            flashlight.enabled = !flashlight.enabled;
        }
    }
    public void ShutOff()
    {
        if (flashlight.enabled)
        {
            StartCoroutine(FlickerOff());
        }
    }

    private IEnumerator FlickerOff()
    {
        flashlight.enabled = false;
        yield return new WaitForSeconds(0.2f);
        flashlight.enabled = true;
        yield return new WaitForSeconds(0.2f);
        flashlight.enabled = false;
        yield return new WaitForSeconds(0.1f);
        flashlight.enabled = true;
        yield return new WaitForSeconds(0.1f);
        flashlight.enabled = false;
        yield return new WaitForSeconds(0.1f);
        flashlight.enabled = true;
        yield return new WaitForSeconds(0.1f);
        flashlight.enabled = false;

    }
}
