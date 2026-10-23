using UnityEngine;

public class CameraZoom : MonoBehaviour
{
    public Camera playerCamera;
    public float zoomFOV = 30f;
    public float normalFOV = 60f;
    public float zoomSpeed = 10f;
    public KeyCode zoomKey = KeyCode.Mouse1;

    void Update()
    {
        bool isZooming = Input.GetKey(zoomKey);
        float targetFOV = isZooming ? zoomFOV : normalFOV;
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * zoomSpeed);
    }
}
