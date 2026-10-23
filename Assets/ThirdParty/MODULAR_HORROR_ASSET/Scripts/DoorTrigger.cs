using UnityEngine;
using TMPro;

public class DoorTrigger : MonoBehaviour
{
    public Animator doorAnimator;
    public string openAnimation = "DoorOpen";
    public string closeAnimation = "DoorClose";
    public AudioSource audioSource;
    public AudioClip openClip;
    public AudioClip closeClip;
    public TextMeshProUGUI hintText;
    public KeyCode interactKey = KeyCode.E;

    private bool playerInside;
    private bool doorOpen;

    void Start()
    {
        if (hintText) hintText.gameObject.SetActive(false);
    }

    void Update()
    {
        if (playerInside && Input.GetKeyDown(interactKey))
        {
            if (!doorOpen)
            {
                doorOpen = true;
                if (doorAnimator && !string.IsNullOrEmpty(openAnimation))
                    doorAnimator.Play(openAnimation, 0, 0f);

                if (audioSource && openClip)
                {
                    audioSource.clip = openClip;
                    audioSource.Play();
                }
            }
            else
            {
                doorOpen = false;
                if (doorAnimator && !string.IsNullOrEmpty(closeAnimation))
                    doorAnimator.Play(closeAnimation, 0, 0f);

                if (audioSource && closeClip)
                {
                    audioSource.clip = closeClip;
                    audioSource.Play();
                }
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = true;
        if (hintText) hintText.gameObject.SetActive(true);
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = false;
        if (hintText) hintText.gameObject.SetActive(false);
    }
}
