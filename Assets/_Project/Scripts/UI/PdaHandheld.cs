using UnityEngine;

namespace FactoryEscape.UI
{
    // Local equipment presentation. The full-body player Animator remains owned by the player team.
    public sealed class PdaHandheld : MonoBehaviour
    {
        [SerializeField]
        private Transform _screenMount;

        [SerializeField]
        private Transform _grip;

        [SerializeField]
        private Material _remoteScreenMaterial;

        [SerializeField]
        private Vector2 _screenSize = new Vector2(0.2948f, 0.3752f);

        private Camera _camera;
        private bool _raised;
        private float _amount;

        public Transform ScreenMount => _screenMount;
        public Transform Grip => _grip;
        public Material RemoteScreenMaterial => _remoteScreenMaterial;
        public Vector2 ScreenSize => _screenSize;
        public bool IsHidden => !_raised && _amount <= 0f;

        public void Bind(Camera camera)
        {
            _camera = camera;
            transform.SetParent(camera.transform, false);
            _amount = 0f;
            ApplyPose();
        }

        public void SetRaised(bool raised)
        {
            _raised = raised;
            gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            _amount = Mathf.MoveTowards(_amount, _raised ? 1f : 0f, Time.unscaledDeltaTime / 0.22f);
            ApplyPose();
        }

        private void ApplyPose()
        {
            if (_camera == null)
            {
                return;
            }

            float extent = Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float distance = Mathf.Max(
                0.357f / (2f * extent * _camera.aspect * 0.44f),
                0.49f / (2f * extent * 0.82f)
            );
            distance = Mathf.Max(distance, _camera.nearClipPlane + 0.1f);
            float blend = Mathf.SmoothStep(0f, 1f, _amount);
            // Leave room below the raised PDA for the centered inventory slots.
            transform.localPosition = new Vector3(
                -extent * _camera.aspect * distance * 0.5f,
                2f * extent * distance * 0.075f - 0.01f - (1f - blend) * 0.65f,
                distance
            );
            transform.localRotation = Quaternion.Slerp(
                Quaternion.Euler(40f, -12f, -12f),
                Quaternion.Euler(0f, -5f, 2f),
                blend
            );
        }
    }
}
