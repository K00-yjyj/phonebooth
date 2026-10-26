using UnityEngine;

namespace FactoryEscape.Telephone
{
    // 전화기 근접 시에만 잘림 거리를 줄이고, 부스를 떠나면 기존 카메라 값으로 복구한다.
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(1000)]
    public sealed class TelephoneCameraClipping : MonoBehaviour
    {
        private const float PhoneDistance = 0.55f;
        private const float NearPlane = 0.05f;

        private Camera _camera;
        private float _originalNearPlane;
        private bool _adjusted;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void LateUpdate()
        {
            bool nearPhone = false;
            if (_camera.isActiveAndEnabled)
            {
                foreach (var booth in TelephoneBooth.All)
                {
                    if (booth == null || !booth.IsSpawned || !booth.isActiveAndEnabled)
                    {
                        continue;
                    }

                    var body = booth.GetComponent<BoxCollider>();
                    Vector3 point = body.ClosestPoint(_camera.transform.position);
                    if (
                        (point - _camera.transform.position).sqrMagnitude
                        <= PhoneDistance * PhoneDistance
                    )
                    {
                        nearPhone = true;
                        break;
                    }
                }
            }

            if (nearPhone == _adjusted)
            {
                return;
            }

            if (nearPhone)
            {
                _originalNearPlane = _camera.nearClipPlane;
                _camera.nearClipPlane = Mathf.Min(_originalNearPlane, NearPlane);
                _adjusted = true;
            }
            else
            {
                Restore();
            }
        }

        private void OnDisable()
        {
            Restore();
        }

        private void Restore()
        {
            if (_adjusted && _camera != null)
            {
                _camera.nearClipPlane = _originalNearPlane;
            }

            _adjusted = false;
        }
    }
}
