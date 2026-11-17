using FactoryEscape.Hiding;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 이 오브젝트 자리의 실제 숨는 캐비닛(HidingCabinet)을 정해진 시각에 괴물이 연 것처럼 연다. 시각은 컷이 켜진 순간부터 잰 초다.
    // 캐비닛은 서버가 스폰하므로 컷이 켜질 때 가장 가까운 것을 찾는다. 트레일러는 로컬 호스트라 서버 쪽 열기를 그대로 쓴다.
    public sealed class TrailerCabinetOpen : MonoBehaviour
    {
        // 이 거리(m) 안에 캐비닛이 없으면 경고만 남긴다. 다른 시드 맵에서는 자리가 다르다.
        private const float SearchRadius = 1.5f;

        [SerializeField, Min(0f)]
        private float _openAt;

        private HidingCabinet _cabinet;
        private float _enabledAt;
        private bool _opened;

        private void OnEnable()
        {
            _enabledAt = Time.time;
            _opened = false;
            _cabinet = null;
            float best = SearchRadius;
            foreach (var cabinet in HidingCabinet.All)
            {
                float distance = Vector3.Distance(cabinet.transform.position, transform.position);
                if (distance < best)
                {
                    best = distance;
                    _cabinet = cabinet;
                }
            }

            if (_cabinet == null)
            {
                Debug.LogWarning($"[Trailer] {name} 자리 {SearchRadius}m 안에 캐비닛이 없습니다.");
            }
        }

        private void Update()
        {
            if (_opened || _cabinet == null || Time.time - _enabledAt < _openAt)
            {
                return;
            }

            _opened = true;
            _cabinet.OpenByMonster();
        }
    }
}
