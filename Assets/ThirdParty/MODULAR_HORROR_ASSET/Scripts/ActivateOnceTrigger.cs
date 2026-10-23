using UnityEngine;

public class ActivateOnceTrigger : MonoBehaviour
{
    public GameObject target;
    private bool activated;

    void OnTriggerEnter(Collider other)
    {
        if (activated) return;
        if (!target) return;

        target.SetActive(true);
        activated = true;
    }
}