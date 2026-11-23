using UnityEngine;
using UnityEngine.UI;

public class UISlideshow : MonoBehaviour
{
    [SerializeField] private Image displayImage;
    [SerializeField] private Sprite[] slides;
    [SerializeField] private float slideDuration = 3f;

    private int currentIndex = 0;
    private float timer = 0f;

    private void OnValidate()
    {
        if (displayImage != null && slides != null && slides.Length > 0 && slides[0] != null)
        {
            displayImage.sprite = slides[0];
        }
    }

    private void Start()
    {
        if (displayImage == null || slides == null || slides.Length == 0) return;
        displayImage.sprite = slides[0];
    }

    private void Update()
    {
        if (slides == null || slides.Length <= 1) return;

        timer += Time.deltaTime;
        if (timer >= slideDuration)
        {
            timer = 0f;
            currentIndex = (currentIndex + 1) % slides.Length;
            displayImage.sprite = slides[currentIndex];
        }
    }
}
