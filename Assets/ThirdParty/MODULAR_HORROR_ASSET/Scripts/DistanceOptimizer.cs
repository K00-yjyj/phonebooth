using UnityEngine;

public class DistanceOptimizer : MonoBehaviour
{
    public Transform player;
    public float activationDistance = 20f;
    public MonoBehaviour[] scriptsToDisable;
    public Animator[] animatorsToDisable;
    public float checkInterval = 0.5f;

    private bool isActive = true;
    private float timer;

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = checkInterval;

        if (!player) return;

        float dist = Vector3.Distance(player.position, transform.position);
        bool shouldBeActive = dist <= activationDistance;

        if (shouldBeActive != isActive)
        {
            isActive = shouldBeActive;

            foreach (var s in scriptsToDisable)
                if (s) s.enabled = isActive;

            foreach (var a in animatorsToDisable)
                if (a) a.enabled = isActive;
        }
    }
}
