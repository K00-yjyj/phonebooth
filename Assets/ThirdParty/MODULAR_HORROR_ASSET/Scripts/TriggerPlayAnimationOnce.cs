using UnityEngine;

public class TriggerPlayAnimationOnce : MonoBehaviour
{
    public Animator targetAnimator;
    public string animationName = "AnimName"; //animation
    public AudioSource audioSource;
    public AudioClip soundClip;
    private bool triggered;

    void OnTriggerEnter(Collider other)
    {
        if (triggered) return;
        if (!other.CompareTag("Player")) return;

        triggered = true;

        if (targetAnimator && !string.IsNullOrEmpty(animationName))
            targetAnimator.Play(animationName, 0, 0f);

        if (audioSource && soundClip)
        {
            audioSource.clip = soundClip;
            audioSource.Play();
        }
    }
}
