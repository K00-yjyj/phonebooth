using UnityEngine;
using TMPro;

public class ElevatorTrigger : MonoBehaviour
{
    public Transform elevator;
    public Transform targetPosition;
    public float moveSpeed = 2f;
    public TextMeshProUGUI hintText;
    public KeyCode moveKey = KeyCode.E;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip startSound;
    public AudioClip loopSound;
    public AudioClip stopSound;

    private bool playerInside;
    private bool moving;
    private bool loopPlaying;

    void Start()
    {
        if (hintText) hintText.gameObject.SetActive(false);
    }

    void Update()
    {
        if (playerInside && !moving && Input.GetKeyDown(moveKey))
        {
            moving = true;
            if (hintText) hintText.gameObject.SetActive(false);

            if (audioSource && startSound)
            {
                audioSource.loop = false;
                audioSource.clip = startSound;
                audioSource.Play();
            }
        }

        if (moving)
        {
            if (audioSource && loopSound && !loopPlaying && !audioSource.isPlaying)
            {
                audioSource.loop = true;
                audioSource.clip = loopSound;
                audioSource.Play();
                loopPlaying = true;
            }

            elevator.position = Vector3.MoveTowards(
                elevator.position,
                targetPosition.position,
                moveSpeed * Time.deltaTime
            );

            if (Vector3.Distance(elevator.position, targetPosition.position) < 0.01f)
            {
                moving = false;
                loopPlaying = false;

                if (audioSource)
                {
                    audioSource.loop = false;
                    audioSource.Stop();

                    if (stopSound)
                    {
                        audioSource.clip = stopSound;
                        audioSource.Play();
                    }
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
