using UnityEngine;

public class UITextTrigger : MonoBehaviour
{
    public UITextFade textFade;
    [TextArea] public string message;
    private bool triggered;

    void OnTriggerEnter(Collider other)
    {
        if (triggered) return;
        if (!other.CompareTag("Player")) return;

        triggered = true;
        if (textFade)
            textFade.ShowText(message);
    }
}
