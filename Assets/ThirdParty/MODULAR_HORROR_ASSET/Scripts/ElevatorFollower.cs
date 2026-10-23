using UnityEngine;

public class ElevatorFollower : MonoBehaviour
{
    public Transform elevator;
    private Transform playerParent;

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerParent = other.transform;
        playerParent.SetParent(elevator);
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerParent.SetParent(null);
        playerParent = null;
    }
}