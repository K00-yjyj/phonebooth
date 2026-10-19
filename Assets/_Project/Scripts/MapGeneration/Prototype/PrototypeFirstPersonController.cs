using System.Collections;
using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PrototypeFirstPersonController : MonoBehaviour
    {
        [SerializeField]
        private Camera _viewCamera;

        [SerializeField]
        [Min(0.1f)]
        private float _moveSpeed = 5f;

        [SerializeField]
        [Min(1f)]
        private float _lookSensitivity = 2f;

        [SerializeField]
        private float _gravity = -20f;

        private CharacterController _controller;
        private float _pitch;
        private float _verticalVelocity;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (_viewCamera == null)
            {
                _viewCamera = GetComponentInChildren<Camera>();
            }
        }

        private IEnumerator Start()
        {
            yield return null;
            FaceElevatorExit();
        }

        private void OnEnable()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            UpdateLook();
            UpdateMovement();

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void UpdateLook()
        {
            float yaw = Input.GetAxis("Mouse X") * _lookSensitivity;
            float pitchDelta = Input.GetAxis("Mouse Y") * _lookSensitivity;
            transform.Rotate(0f, yaw, 0f);

            _pitch = Mathf.Clamp(_pitch - pitchDelta, -85f, 85f);
            if (_viewCamera != null)
            {
                _viewCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void UpdateMovement()
        {
            Vector3 horizontal =
                transform.right * Input.GetAxisRaw("Horizontal")
                + transform.forward * Input.GetAxisRaw("Vertical");
            horizontal = Vector3.ClampMagnitude(horizontal, 1f) * _moveSpeed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            _verticalVelocity += _gravity * Time.deltaTime;
            Vector3 velocity = horizontal + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);
        }

        private void FaceElevatorExit()
        {
            RoomDefinition[] rooms = FindObjectsByType<RoomDefinition>(FindObjectsSortMode.None);
            foreach (RoomDefinition room in rooms)
            {
                if (room.RoomType != RoomType.ElevatorStart)
                {
                    continue;
                }

                SpawnPointMarker playerSpawn = room.GetSpawnPoint(SpawnPointType.Player);
                if (playerSpawn != null)
                {
                    _controller.enabled = false;
                    transform.position = playerSpawn.transform.position + Vector3.up * 0.08f;
                    _controller.enabled = true;
                }

                foreach (DoorPoint doorPoint in room.DoorPoints)
                {
                    if (!doorPoint.IsConnected)
                    {
                        continue;
                    }

                    Vector3 direction = doorPoint.transform.position - transform.position;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.01f)
                    {
                        transform.rotation = Quaternion.LookRotation(direction.normalized);
                    }

                    return;
                }
            }
        }
    }
}
