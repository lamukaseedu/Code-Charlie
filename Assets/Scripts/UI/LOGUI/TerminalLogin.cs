using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TerminalLogin : MonoBehaviour
{
    /*
     * Author: Andres Rondon-Villarmosa
     * Created: 10/20/2026
     */

    [Header("Login Fields")]
    [SerializeField] private TMP_InputField employeeIDInput;
    [SerializeField] private TMP_InputField accessKeyInput;
    [SerializeField] private Button loginButton;
    [SerializeField] private TerminalLoginButton loginButtonVisuals;
    [SerializeField] private TMP_Text statusText;

    [Header("Credentials")]
    [SerializeField] private string correctEmployeeID = "PX-0427";
    [SerializeField] private string correctAccessKey = "ORPHEUS";

    [Header("Credential Field Options")]
    [SerializeField] private bool prefillEmployeeID = false;
    [SerializeField] private bool lockEmployeeID = false;

    [SerializeField] private bool prefillAccessKey = false;
    [SerializeField] private bool lockAccessKey = false;

    [Header("Login Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip loginSuccessSound;
    [SerializeField] private AudioClip loginFailureSound;

    [Header("Status Messages")]
    [SerializeField] private string defaultMessage = "LOGIN";
    [SerializeField] private string successMessage = "ACCESS GRANTED";
    [SerializeField] private string failureMessage = "ACCESS DENIED";

    [Header("Timing")]
    [SerializeField] private float failureDisplayDuration = 1.5f;

    [Header("Login Events")]
    [SerializeField] private UnityEvent onLoginSuccess;
    [SerializeField] private UnityEvent onLoginFailure;

    [Header("Keyboard Shortcut Options")]
    [SerializeField] private InputActionReference navigateLoginAction;
    [SerializeField] private InputActionReference submitLoginAction;

    private bool loginInteractionActive;
    private bool isLoggingIn;
    private Coroutine failureCoroutine;

    private void Awake()
    {
        SetLoginControlsInteractable(false);
    }

    private void OnEnable()
    {
        if (navigateLoginAction != null && navigateLoginAction.action != null)
            navigateLoginAction.action.performed += OnNavigateLogin;

        if (submitLoginAction != null && submitLoginAction.action != null)
            submitLoginAction.action.performed += OnSubmitLogin;
    }

    private void OnDisable()
    {
        if (navigateLoginAction != null && navigateLoginAction.action != null)
            navigateLoginAction.action.performed -= OnNavigateLogin;

        if (submitLoginAction != null && submitLoginAction.action != null)
            submitLoginAction.action.performed -= OnSubmitLogin;

        EndLoginInteraction();
    }

    private void Start()
    {
        InitializeLoginFields();
        ResetStatus();
        loginButton.onClick.AddListener(AttemptLogin);
    }

    private void InitializeLoginFields()
    {
        if (prefillEmployeeID)
            employeeIDInput.SetTextWithoutNotify(correctEmployeeID);

        if (prefillAccessKey)
            accessKeyInput.SetTextWithoutNotify(correctAccessKey);

        employeeIDInput.readOnly = lockEmployeeID;
        accessKeyInput.readOnly = lockAccessKey;
    }

    public void BeginLoginInteraction()
    {
        if (!isActiveAndEnabled || isLoggingIn)
            return;

        loginInteractionActive = true;
        SetLoginControlsInteractable(true);
    }

    public void EndLoginInteraction()
    {
        loginInteractionActive = false;
        SetLoginControlsInteractable(false);
        ReleaseLoginFocus();
    }

    private void SetLoginControlsInteractable(bool interactable)
    {
        if (employeeIDInput != null)
            employeeIDInput.interactable = interactable;

        if (accessKeyInput != null)
            accessKeyInput.interactable = interactable;

        if (loginButton != null)
            loginButton.interactable = interactable;
    }

    public void ReleaseLoginFocus()
    {
        if (employeeIDInput != null)
            employeeIDInput.DeactivateInputField();

        if (accessKeyInput != null)
            accessKeyInput.DeactivateInputField();

        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || eventSystem.currentSelectedGameObject == null)
            return;

        GameObject selected = eventSystem.currentSelectedGameObject;
        if (selected == employeeIDInput?.gameObject ||
            selected == accessKeyInput?.gameObject ||
            selected == loginButton?.gameObject)
        {
            eventSystem.SetSelectedGameObject(null);
        }
    }

    public void AttemptLogin()
    {
        if (!loginInteractionActive || isLoggingIn)
            return;

        string employeeID = employeeIDInput.text.Trim();
        string accessKey = accessKeyInput.text;

        if (employeeID == correctEmployeeID && accessKey == correctAccessKey)
        {
            if (failureCoroutine != null)
            {
                StopCoroutine(failureCoroutine);
                failureCoroutine = null;
            }

            isLoggingIn = true;
            statusText.text = successMessage;
            loginButtonVisuals.ShowLoginResult(true);

            EndLoginInteraction();
            PlayLoginSound(loginSuccessSound);
            onLoginSuccess?.Invoke();
        }
        else
        {
            if (failureCoroutine != null)
                StopCoroutine(failureCoroutine);

            failureCoroutine = StartCoroutine(ShowLoginFailure());
        }
    }

    private void OnNavigateLogin(InputAction.CallbackContext context)
    {
        if (!loginInteractionActive || isLoggingIn)
            return;

        bool canEditID = !employeeIDInput.readOnly && employeeIDInput.IsInteractable();
        bool canEditKey = !accessKeyInput.readOnly && accessKeyInput.IsInteractable();

        if (canEditKey && (!canEditID || employeeIDInput.isFocused))
        {
            accessKeyInput.Select();
            accessKeyInput.ActivateInputField();
        }
        else if (canEditID)
        {
            employeeIDInput.Select();
            employeeIDInput.ActivateInputField();
        }
    }

    private void OnSubmitLogin(InputAction.CallbackContext context)
    {
        AttemptLogin();
    }

    private IEnumerator ShowLoginFailure()
    {
        statusText.text = failureMessage;
        loginButtonVisuals.ShowLoginResult(false);

        PlayLoginSound(loginFailureSound);
        onLoginFailure?.Invoke();

        yield return new WaitForSeconds(failureDisplayDuration);

        ResetStatus();
        failureCoroutine = null;
    }

    private void PlayLoginSound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            GameAudio.PlayOneShot(audioSource, clip);
    }

    private void ResetStatus()
    {
        statusText.text = defaultMessage;
        loginButtonVisuals.ClearLoginResult();
    }

    private void OnDestroy()
    {
        if (loginButton != null)
            loginButton.onClick.RemoveListener(AttemptLogin);
    }
}
