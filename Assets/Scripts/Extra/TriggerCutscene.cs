using UnityEngine;
using UnityEngine.Playables;

public class TriggerCutscene : MonoBehaviour
{
    public PlayableDirector timeline;

    [SerializeField] public PlayerFlashlight flashlight;

    void OnTriggerEnter(Collider other)
    {
        timeline.gameObject.SetActive(true);
        flashlight.ShutOff();
    }
}
