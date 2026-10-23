using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SimplePlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 3f;
    public float runSpeed = 6f;
    public float jumpForce = 5f;
    public float mouseSensitivity = 2f;

    [Header("Camera")]
    public Transform cameraTransform;
    public float headBobAmount = 0.05f;
    public float headBobSpeed = 8f;

    [Header("Audio")]
    public AudioSource footstepAudio;
    public AudioClip[] footstepClips;
    public float minPitch = 0.9f;
    public float maxPitch = 1.1f;
    public float footstepInterval = 0.5f; // adjustable time between steps

    private Rigidbody rb;
    private float verticalLookRotation;
    private bool isGrounded;
    private float footstepTimer;
    private Vector3 cameraDefaultLocalPos;
    private float bobTimer;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        Cursor.lockState = CursorLockMode.Locked;
        if (cameraTransform) cameraDefaultLocalPos = cameraTransform.localPosition;
    }

    void Update()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        transform.Rotate(Vector3.up * mouseX);
        verticalLookRotation -= mouseY;
        verticalLookRotation = Mathf.Clamp(verticalLookRotation, -80f, 80f);
        cameraTransform.localEulerAngles = Vector3.right * verticalLookRotation;

        if (Input.GetButtonDown("Jump") && isGrounded)
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);

        float speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;
        Vector3 move = (transform.forward * Input.GetAxis("Vertical") + transform.right * Input.GetAxis("Horizontal")).normalized * speed;
        rb.linearVelocity = new Vector3(move.x, rb.linearVelocity.y, move.z);

        HandleFootsteps(speed, move);
        HandleHeadBob(move);
    }

    void HandleFootsteps(float speed, Vector3 move)
    {
        if (isGrounded && move.magnitude > 0.1f)
        {
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f && footstepClips.Length > 0)
            {
                footstepAudio.pitch = Random.Range(minPitch, maxPitch);
                footstepAudio.PlayOneShot(footstepClips[Random.Range(0, footstepClips.Length)]);
                float intervalModifier = Input.GetKey(KeyCode.LeftShift) ? 0.7f : 1f;
                footstepTimer = footstepInterval * intervalModifier;
            }
        }
    }

    void HandleHeadBob(Vector3 move)
    {
        if (!cameraTransform) return;
        if (isGrounded && move.magnitude > 0.1f)
        {
            bobTimer += Time.deltaTime * headBobSpeed;
            float bobOffset = Mathf.Sin(bobTimer) * headBobAmount;
            cameraTransform.localPosition = cameraDefaultLocalPos + new Vector3(0, bobOffset, 0);
        }
        else
        {
            bobTimer = 0f;
            cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, cameraDefaultLocalPos, Time.deltaTime * 5f);
        }
    }

    void FixedUpdate()
    {
        if (rb.linearVelocity.magnitude < 0.1f && !isGrounded)
            rb.AddForce(Vector3.down * 2f, ForceMode.Acceleration);
    }

    void OnCollisionStay(Collision collision)
    {
        if (collision.contacts.Length > 0)
            isGrounded = Vector3.Dot(collision.contacts[0].normal, Vector3.up) > 0.5f;
    }

    void OnCollisionExit(Collision collision)
    {
        isGrounded = false;
    }
}
