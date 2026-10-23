using UnityEngine;

public class SoundTrigger : MonoBehaviour
{
    public AudioSource audioSource;
    public bool playOnce = true;
    private bool hasPlayed;

    void OnTriggerEnter(Collider other)
    {
        if (!audioSource) return;
        if (playOnce && hasPlayed) return;

        audioSource.Play();
        hasPlayed = true;
    }
}