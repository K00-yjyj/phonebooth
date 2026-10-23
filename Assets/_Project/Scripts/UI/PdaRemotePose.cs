using UnityEngine;

namespace FactoryEscape.UI
{
    public sealed class PdaRemotePose : MonoBehaviour
    {
        private const float TransitionDuration = 0.28f;
        private Vector3 _shownPosition;
        private Quaternion _shownRotation;
        private bool _raised;
        private float _amount;

        public bool IsRaised => _raised;

        public void Bind(bool useBodyPose)
        {
            _shownPosition = useBodyPose ? new Vector3(-0.3f, 1.25f, 0.4f) : Vector3.zero;
            _shownRotation = useBodyPose ? Quaternion.Euler(15f, 0f, 0f) : Quaternion.identity;
            HideImmediately();
        }

        public void SetRaised(bool raised)
        {
            _raised = raised;
            if (raised)
            {
                gameObject.SetActive(true);
            }
        }

        public void HideImmediately()
        {
            _raised = false;
            _amount = 0f;
            ApplyPose();
            gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            _amount = Mathf.MoveTowards(
                _amount,
                _raised ? 1f : 0f,
                Time.unscaledDeltaTime / TransitionDuration
            );
            ApplyPose();
            if (!_raised && _amount <= 0f)
            {
                gameObject.SetActive(false);
            }
        }

        private void ApplyPose()
        {
            float blend = Mathf.SmoothStep(0f, 1f, _amount);
            var stowedPosition = _shownPosition + new Vector3(0.1f, -0.47f, -0.37f);
            var stowedRotation = _shownRotation * Quaternion.Euler(45f, -10f, 15f);
            transform.localPosition = Vector3.Lerp(stowedPosition, _shownPosition, blend);
            transform.localRotation = Quaternion.Slerp(stowedRotation, _shownRotation, blend);
        }
    }
}
