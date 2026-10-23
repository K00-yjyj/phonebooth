using UnityEngine;
using TMPro;
using UnityEngine.UI;


public class UITextFade : MonoBehaviour
{
    public TextMeshProUGUI textElement;
    public float fadeDuration = 1.5f;
    private CanvasGroup canvasGroup;
    private bool active;

    void Start()
    {
        canvasGroup = textElement.GetComponent<CanvasGroup>();
        if (!canvasGroup)
        {
            canvasGroup = textElement.gameObject.AddComponent<CanvasGroup>();
        }
        canvasGroup.alpha = 0f;
    }

    public void ShowText(string message)
    {
        textElement.text = message;
        StopAllCoroutines();
        StartCoroutine(FadeRoutine());
    }

    System.Collections.IEnumerator FadeRoutine()
    {
        active = true;
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(0f, 1f, t / fadeDuration);
            yield return null;
        }

        yield return new WaitForSeconds(2f);

        t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(1f, 0f, t / fadeDuration);
            yield return null;
        }

        active = false;
    }
}






