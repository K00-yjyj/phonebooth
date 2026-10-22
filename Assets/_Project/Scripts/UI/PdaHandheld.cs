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

        private Camera _camera;
        private bool _raised;
        private float _amount;

        public Transform ScreenMount => _screenMount;
        public Transform Grip => _grip;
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
            float distance = Mathf.Max(0.35f, 0.51f / (2f * extent * _camera.aspect * 0.9f));
            distance = Mathf.Max(distance, 0.35f / (2f * extent * 0.82f));
            float blend = Mathf.SmoothStep(0f, 1f, _amount);
            transform.localPosition = new Vector3(0.02f, -(1f - blend) * 0.48f, distance);
            transform.localRotation = Quaternion.Slerp(
                Quaternion.Euler(40f, -12f, -12f),
                Quaternion.Euler(3f, -4f, -1f),
                blend
            );
        }
    }
}
