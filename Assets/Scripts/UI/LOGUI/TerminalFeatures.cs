using UnityEngine;

public class TerminalFeatures : MonoBehaviour
{
    [Header("Available Features")]
    [SerializeField] private bool hasCircuitMinigame = false;

    [Header("Circuit UI")]
    [SerializeField] private GameObject circuitButton;
    [SerializeField] private GameObject circuitsPanel;
    [SerializeField] private GameObject loginPage;
    [SerializeField] private GameObject loginLogo;
    [SerializeField] private GameObject mainPage;

    [Header("Circuit Controller")]
    [SerializeField] private CircuitPuzzleManager circuitPuzzleManager;

    private void Start()
    {
        if (circuitButton != null)
            circuitButton.SetActive(hasCircuitMinigame);

        if (circuitsPanel != null)
            circuitsPanel.SetActive(false);

        if (hasCircuitMinigame)
        {
            TerminalLogin login = GetComponent<TerminalLogin>();
            if (login != null)
            {
                login.EndLoginInteraction();
                login.enabled = false;
            }

            if (loginPage != null)
                loginPage.SetActive(false);
            if (loginLogo != null)
                loginLogo.SetActive(false);

            ShowPageImmediately(mainPage);
            OpenCircuitMinigame();
        }
    }


    public void OpenCircuitMinigame()
    {
        if (!hasCircuitMinigame || circuitsPanel == null)
            return;

        ShowPageImmediately(circuitsPanel);

        if (circuitPuzzleManager != null)
            circuitPuzzleManager.RefreshBeamOnOpen();
    }

    private static void ShowPageImmediately(GameObject page)
    {
        if (page == null) return;
        page.SetActive(true);

        // Login transitions must not animate the bypassed page back to invisible.
        Animator animator = page.GetComponent<Animator>();
        if (animator != null)
            animator.enabled = false;

        CanvasGroup group = page.GetComponent<CanvasGroup>();
        if (group != null)
        {
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
        }
    }


    public void CloseCircuitMinigame()
    {
        if (circuitsPanel != null)
            circuitsPanel.SetActive(false);
    }
}
