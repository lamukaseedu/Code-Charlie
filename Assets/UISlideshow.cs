using UnityEngine;
using UnityEngine.UI;

public class UISlideshow : MonoBehaviour
{
    [Header("UI References")]
    public Image displayImage;

    [Header("Credits Images")]
    public Sprite[] creditPages;

    private int currentIndex = 0;

    void Start()
    {
        ShowImage();
    }

    public void NextImage()
    {
        currentIndex++;

        if (currentIndex >= creditPages.Length)
            currentIndex = 0;

        ShowImage();
    }

    public void PreviousImage()
    {
        currentIndex--;

        if (currentIndex < 0)
            currentIndex = creditPages.Length - 1;

        ShowImage();
    }

    private void ShowImage()
    {
        displayImage.sprite = creditPages[currentIndex];
    }
}