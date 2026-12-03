using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

public class RestartCutscene : MonoBehaviour
{
    public VideoPlayer videoPlayer;
    public RawImage rawImage;
    public RenderTexture renderTexture;
    public event System.Action Finished;

    void Awake()
    {
        videoPlayer.playOnAwake = false;
        videoPlayer.sendFrameReadyEvents = true;
    }

    void OnEnable()
    {
        videoPlayer.frameReady += OnFirstFrame;
        videoPlayer.loopPointReached += OnFinished;
    }

    void OnDisable()
    {
        videoPlayer.frameReady -= OnFirstFrame;
        videoPlayer.loopPointReached -= OnFinished;
    }

    public void Play()
    {
        ClearTexture();
        rawImage.enabled = false;   // hide until a fresh frame exists
        videoPlayer.Play();
    }

    void OnFirstFrame(VideoPlayer vp, long frameIdx)
    {
        rawImage.enabled = true;    // first new frame is ready, so show it
    }

    void OnFinished(VideoPlayer vp)
    {
        vp.Stop();
        StartCoroutine(Extend());
        Finished?.Invoke();
    }

    void ClearTexture()
    {
        var prev = RenderTexture.active;
        RenderTexture.active = renderTexture;
        GL.Clear(true, true, Color.clear);
        RenderTexture.active = prev;
    }

    private IEnumerator Extend()
    {
        yield return new WaitForSeconds(5f);
        ClearTexture();
        rawImage.enabled = false;
    }
}
