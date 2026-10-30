using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 정보 교환형 미션의 정보 단말기. 실행 위치와 다른 층에 서서 정보(목표 압력, 보안 코드 등)와
    // 다음 변경까지 남은 시간(막대)을 보여 준다. 조작은 없고 짝인 미션(IInfoSource)의 값을 그리기만 한다.
    public sealed class InfoTerminal : NetworkBehaviour
    {
        // 필드 이름은 밸브 단말기 시절 그대로 둔다(프리팹 직렬화 유지).
        [SerializeField]
        private TMP_Text _targetText;

        // 왼쪽 끝이 기준점이라 X 크기가 남은 시간 비율이다.
        [SerializeField]
        private Transform _timeBar;

        // 밸브 단말기처럼 정보가 숫자인 단말기만 쓴다. 비워 두면 바늘 없이 글자만 보인다.
        [SerializeField]
        private Transform _targetNeedle;

        // 바늘 끝 눈금. 짝인 압력계(ValveMission._maxPressure)와 같은 값이어야 같은 위치를 가리킨다.
        [SerializeField, Min(1f)]
        private float _needleMax = 100f;

        private readonly NetworkVariable<NetworkBehaviourReference> _mission =
            new NetworkVariable<NetworkBehaviourReference>();

        public InfoExchangeMission SourceMission =>
            IsSpawned && _mission.Value.TryGet(out InfoExchangeMission mission) ? mission : null;

        // 서버에서 스폰 직후에 부른다. 스폰 전에 쓰면 NetworkVariable 경고가 난다.
        public void Bind(InfoExchangeMission mission)
        {
            _mission.Value = mission;
        }

        private void Update()
        {
            if (
                !_mission.Value.TryGet(out NetworkBehaviour behaviour)
                || behaviour is not IInfoSource source
            )
            {
                return;
            }

            Vector3 scale = _timeBar.localScale;
            if (source.IsCompleted)
            {
                _targetText.text = "OK";
                scale.x = 0f;
            }
            else
            {
                _targetText.text = source.InfoText;
                PointNeedle(source.InfoText);
                double left = source.NextChange - NetworkManager.ServerTime.Time;
                scale.x = source.Period > 0f ? Mathf.Clamp01((float)(left / source.Period)) : 0f;
            }

            _timeBar.localScale = scale;
        }

        // 밸브 압력계처럼 앞에서 볼 때 왼쪽 아래 0에서 시계 방향으로 270도 돈다.
        // 단말기 앞면은 -Z라 밸브(앞면 +Z)와 각도 부호가 반대다.
        private void PointNeedle(string info)
        {
            if (_targetNeedle == null || !float.TryParse(info, out float value))
            {
                return;
            }

            _targetNeedle.localRotation = Quaternion.Euler(
                0f,
                0f,
                Mathf.Lerp(135f, -135f, Mathf.Clamp01(value / _needleMax))
            );
        }
    }
}
