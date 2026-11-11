using FactoryEscape.Escape;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.MapGeneration
{
    // 정전 맵(MapLayout.Blackout)의 GeneratedMap에 TempMapGenerator가 방을 다 놓은 뒤 붙인다.
    // 방 조명을 끄고 몇 개만 희미한 붉은 비상등으로 남긴다. 엘리베이터는 출발·도착 지점이라 밝은 채로 둔다. 손전등은 플레이어에 달려 있어 그대로 쓴다.
    // 괴물은 손전등 켠 플레이어를 더 멀리서 보므로(MonsterSettings.FlashlightReach) 켤지 말지가 고민거리가 된다.
    // 모든 피어가 같은 시드로 같은 순서의 방을 만들므로 남는 비상등도 같다. 맵이 사라지면 환경광을 돌린다.
    public sealed class BlackoutMap : MonoBehaviour
    {
        // 조명 이만큼마다 하나를 비상등으로 남긴다. 완전한 암흑이면 길을 못 찾아 손전등을 끌 이유가 없다.
        private const int EmergencyEvery = 6;
        private const float EmergencyIntensityScale = 0.25f;

        private static readonly Color _emergencyColor = new Color(1f, 0.12f, 0.08f);
        private static readonly Color _ambientColor = new Color(0.01f, 0.01f, 0.012f);

        private RenderSettingsSnapshot _saved;

        private void Awake()
        {
            _saved = RenderSettingsSnapshot.Capture();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = _ambientColor;

            var lights = GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                var light = lights[i];
                if (
                    light.GetComponentInParent<ElevatorEntrySequence>(true) != null
                    || light.GetComponentInParent<ElevatorShaft>(true) != null
                )
                {
                    continue;
                }

                if (i % EmergencyEvery != 0)
                {
                    light.enabled = false;
                    continue;
                }

                light.color = _emergencyColor;
                light.intensity *= EmergencyIntensityScale;
                light.shadows = LightShadows.None;
            }
        }

        private void OnDestroy()
        {
            _saved?.Restore();
        }
    }
}
