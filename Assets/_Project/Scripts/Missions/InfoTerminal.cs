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

        private readonly NetworkVariable<NetworkBehaviourReference> _mission =
            new NetworkVariable<NetworkBehaviourReference>();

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
                double left = source.NextChange - NetworkManager.ServerTime.Time;
                scale.x = source.Period > 0f ? Mathf.Clamp01((float)(left / source.Period)) : 0f;
            }

            _timeBar.localScale = scale;
        }
    }
}
