using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 밸브 미션의 정보 단말기. 밸브와 다른 층에 서서 목표 압력과 다음 변경까지 남은 시간(막대)을 보여 준다.
    // 조작은 없고, 같은 판의 ValveMission 값을 읽어 그리기만 한다.
    public sealed class ValveTerminal : NetworkBehaviour
    {
        [SerializeField]
        private TMP_Text _targetText;

        // 왼쪽 끝이 기준점이라 X 크기가 남은 시간 비율이다.
        [SerializeField]
        private Transform _timeBar;

        private readonly NetworkVariable<NetworkBehaviourReference> _mission =
            new NetworkVariable<NetworkBehaviourReference>();

        // 서버에서 스폰 직전에 부른다.
        public void Bind(ValveMission mission)
        {
            _mission.Value = mission;
        }

        private void Update()
        {
            if (!_mission.Value.TryGet(out ValveMission mission))
            {
                return;
            }

            Vector3 scale = _timeBar.localScale;
            if (mission.IsCompleted)
            {
                _targetText.text = "OK";
                scale.x = 0f;
            }
            else
            {
                _targetText.text = mission.Target.ToString();
                double left = mission.NextChange - NetworkManager.ServerTime.Time;
                scale.x = mission.Period > 0f ? Mathf.Clamp01((float)(left / mission.Period)) : 0f;
            }

            _timeBar.localScale = scale;
        }
    }
}
