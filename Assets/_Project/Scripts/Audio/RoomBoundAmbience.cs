using UnityEngine;

namespace FactoryEscape.Audio
{
    // 방 안에서만 들리는 환경음.
    //
    // Unity 3D 오디오는 벽이 소리를 막지 않아서 반경만으로는 방 밖으로 새는 걸 막을 수 없다.
    // 12x12 방이면 중앙에서 모서리까지 8.5m 라 그만큼 반경을 키워야 하는데, 벽까지는 6m 뿐이라
    // 최소 2.5m 는 밖으로 새어 나간다. 실제로 배관실 증기음이 옆 엘리베이터까지 들렸다.
    //
    // 그래서 듣는 사람이 방 안인지 직접 보고 소리를 여닫는다. 방 경계를 벗어나면
    // FadeDistance 만큼에 걸쳐 0 이 된다.
    [RequireComponent(typeof(AudioVolumeBinding))]
    public sealed class RoomBoundAmbience : MonoBehaviour
    {
        // 이 오브젝트 기준으로 본 방 중심. 소스가 방 중앙에 있지 않아도 되게 오프셋으로 받는다.
        [SerializeField]
        private Vector3 _centerOffset;

        [SerializeField]
        private Vector3 _halfExtents = new Vector3(6f, 4.5f, 6f);

        // 경계 밖 이 거리까지 서서히 줄어든다. 문턱을 넘자마자 뚝 끊기면 어색하다.
        [SerializeField]
        private float _fadeDistance = 1.5f;

        [SerializeField]
        private float _fadeSpeed = 6f;

        private const float ListenerSearchSeconds = 0.5f;

        private AudioVolumeBinding _binding;
        private AudioListener _listener;
        private float _nextListenerSearch;
        private float _current;

        private void Awake()
        {
            _binding = GetComponent<AudioVolumeBinding>();
            _current = 0f;
            _binding.ExternalMultiplier = 0f;
        }

        private void Update()
        {
            // 플레이어가 늦게 스폰되고, 죽으면 관전 카메라로 듣는 쪽이 바뀌므로 꺼지면 다시 찾는다.
            // 방마다 붙어 있어 매 프레임 전체 검색은 하지 않는다.
            if (_listener == null || !_listener.isActiveAndEnabled)
            {
                if (Time.unscaledTime < _nextListenerSearch)
                {
                    return;
                }

                _nextListenerSearch = Time.unscaledTime + ListenerSearchSeconds;
                _listener = ActiveAudioListener.Find();
                if (_listener == null)
                {
                    return;
                }
            }

            float target = TargetMultiplier(_listener.transform.position);
            _current = Mathf.MoveTowards(_current, target, _fadeSpeed * Time.deltaTime);
            _binding.ExternalMultiplier = _current;
        }

        // 방 상자 밖으로 얼마나 떨어졌는지 재서 0~1 로 바꾼다. 상자 안이면 1 이다.
        private float TargetMultiplier(Vector3 listenerPosition)
        {
            Vector3 local = transform.InverseTransformPoint(listenerPosition) - _centerOffset;
            var outside = new Vector3(
                Mathf.Max(0f, Mathf.Abs(local.x) - _halfExtents.x),
                Mathf.Max(0f, Mathf.Abs(local.y) - _halfExtents.y),
                Mathf.Max(0f, Mathf.Abs(local.z) - _halfExtents.z)
            );
            float distance = outside.magnitude;
            if (distance <= 0f)
            {
                return 1f;
            }

            if (_fadeDistance <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(1f - (distance / _fadeDistance));
        }

        public void Setup(Vector3 centerOffset, Vector3 halfExtents)
        {
            _centerOffset = centerOffset;
            _halfExtents = halfExtents;
        }
    }
}
