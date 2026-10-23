using UnityEngine;

public class ParticleTrigger : MonoBehaviour
{
    public ParticleSystem particleSystem;
    public AudioSource audioSource;
    public AudioClip soundClip;
    public float destroyDelay = 3f;
    private bool hasPlayed;

    void OnTriggerEnter(Collider other)
    {
        if (hasPlayed) return;
        if (!other.CompareTag("Player")) return;
        if (!particleSystem) return;

        hasPlayed = true;
        particleSystem.Play();

        if (audioSource && soundClip)
        {
            audioSource.clip = soundClip;
            audioSource.Play();
        }

        Destroy(particleSystem.gameObject, destroyDelay);
    }
}
