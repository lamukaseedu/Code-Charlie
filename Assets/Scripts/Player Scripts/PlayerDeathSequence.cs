using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

[RequireComponent(typeof(Health))]
public class PlayerDeathSequence : MonoBehaviour
{
    [Header("Fall")]
    [SerializeField, Min(0f)] private float fallDuration = 1.1f;
    [SerializeField, Range(-100f, 100f)] private float sidewaysRoll = 85f;
    [SerializeField, Min(0.05f)] private float fallenEyeHeight = 0.25f;
    [SerializeField, Min(0f)] private float sidewaysDistance = 0.3f;
    [Header("Fade")]
    [SerializeField, Min(0f)] private float fadeDuration = 1f;
    [SerializeField, Min(0f)] private float blackHoldDuration = 0.25f;
    [SerializeField] private string gameOverScene = "Game Over";

    private bool dying;

    // Connected to the player's Health On Death event in the Player prefab.
    public void BeginDeath()
    {
        if (dying) return;
        dying = true;
        StartCoroutine(Die());
    }

    private IEnumerator Die()
    {
        Camera view = Camera.main;
        if (view != null)
        {
            CinemachineBrain brain = view.GetComponent<CinemachineBrain>();
            if (brain != null) brain.enabled = false;
        }

        // Cancel transitions that would otherwise restore controls or switch cameras later.
        foreach (MinigameInteractable minigame in FindObjectsByType<MinigameInteractable>(FindObjectsSortMode.None))
        {
            if (!minigame.IsActive && !minigame.IsTransitioning) continue;
            minigame.StopAllCoroutines();
            minigame.enabled = false;
        }
        foreach (OpeningCutscene opening in FindObjectsByType<OpeningCutscene>(FindObjectsSortMode.None))
        {
            opening.StopAllCoroutines();
            opening.enabled = false;
        }
        foreach (TriggerCutscene cutscene in FindObjectsByType<TriggerCutscene>(FindObjectsSortMode.None))
            cutscene.enabled = false;
        foreach (DialogueSystem dialogue in FindObjectsByType<DialogueSystem>(FindObjectsSortMode.None))
            dialogue.enabled = false;
        foreach (PauseMenu menu in FindObjectsByType<PauseMenu>(FindObjectsSortMode.None))
            menu.enabled = false;
        foreach (WatchControl watch in GetComponentsInChildren<WatchControl>(true))
            watch.enabled = false;
        foreach (PlayerCamera look in GetComponentsInChildren<PlayerCamera>(true))
            look.enabled = false;
        foreach (PlayerViewBobbing bobbing in GetComponentsInChildren<PlayerViewBobbing>(true))
            bobbing.enabled = false;
        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.SetMovementEnabled(false);
            movement.enabled = false;
        }
        PlayerInteraction interaction = GetComponent<PlayerInteraction>();
        if (interaction != null) interaction.enabled = false;
        PlayerInventory inventory = GetComponent<PlayerInventory>();
        if (inventory != null) inventory.enabled = false;
        PlayerInput input = GetComponent<PlayerInput>();
        if (input != null) input.actions.Disable();
        PlayerMinigameContext context = GetComponent<PlayerMinigameContext>();
        if (context != null) context.SetPlayerVisible(false);

        CharacterController controller = GetComponent<CharacterController>();
        float floorHeight = controller != null ? controller.bounds.min.y : transform.position.y;
        if (controller != null) controller.enabled = false;
        Time.timeScale = 1f;

        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            canvas.enabled = false;
        Image fade = CreateFadeOverlay();

        if (view != null)
        {
            Vector3 startPosition = view.transform.position;
            Quaternion startRotation = view.transform.rotation;
            Vector3 side = Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized;
            Vector3 endPosition = startPosition + side * (Mathf.Sign(sidewaysRoll) * sidewaysDistance);
            endPosition.y = Mathf.Min(startPosition.y, floorHeight + fallenEyeHeight);
            Quaternion endRotation = startRotation * Quaternion.Euler(10f, 0f, sidewaysRoll);
            float elapsed = 0f;
            while (elapsed < fallDuration)
            {
                float t = elapsed / Mathf.Max(0.001f, fallDuration);
                view.transform.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, endPosition, t * t),
                    Quaternion.Slerp(startRotation, endRotation, Mathf.SmoothStep(0f, 1f, t)));
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            view.transform.SetPositionAndRotation(endPosition, endRotation);
        }

        float fadeElapsed = 0f;
        while (fadeElapsed < fadeDuration)
        {
            fade.color = new Color(0f, 0f, 0f, fadeElapsed / Mathf.Max(0.001f, fadeDuration));
            fadeElapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        fade.color = Color.black;
        // Render at least one fully black frame before changing scenes.
        yield return null;
        yield return new WaitForSecondsRealtime(blackHoldDuration);

        if (!Application.CanStreamedLevelBeLoaded(gameOverScene))
        {
            Debug.LogError($"Death scene '{gameOverScene}' is missing from the build scene list.", this);
            yield break;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        UnitySceneManager.LoadScene(gameOverScene);
    }

    private Image CreateFadeOverlay()
    {
        GameObject overlay = new GameObject("Death Fade", typeof(RectTransform), typeof(Canvas));
        overlay.transform.SetParent(transform, false);
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        SortingLayer[] layers = SortingLayer.layers;
        if (layers.Length > 0) canvas.sortingLayerID = layers[layers.Length - 1].id;
        canvas.sortingOrder = short.MaxValue;

        GameObject imageObject = new GameObject("Black", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(overlay.transform, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = imageObject.GetComponent<Image>();
        image.color = Color.clear;
        return image;
    }
}
