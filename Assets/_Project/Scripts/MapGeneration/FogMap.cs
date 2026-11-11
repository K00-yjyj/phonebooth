using UnityEngine;

namespace FactoryEscape.MapGeneration
{
    // 안개 맵(MapLayout.Fog)의 GeneratedMap에 TempMapGenerator가 붙인다. 짙은 안개로 몇 m 앞만 보이게 한다.
    // 모든 피어가 같은 시드로 맵을 만들므로 안개도 모두에게 똑같이 깔린다. 맵이 사라지면 원래 값으로 돌린다.
    public sealed class FogMap : MonoBehaviour
    {
        // 이 거리까지는 선명하고, FogEnd에서 완전히 안개색이 된다.
        private const float FogStart = 1f;
        private const float FogEnd = 11f;

        // 너무 밝으면 공포감이 없고, 너무 어두우면 DistanceDarkness의 어둠과 구분이 안 된다.
        private static readonly Color _fogColor = new Color(0.36f, 0.37f, 0.35f);

        private RenderSettingsSnapshot _saved;

        private void Awake()
        {
            _saved = RenderSettingsSnapshot.Capture();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
        }

        private void OnDestroy()
        {
            _saved?.Restore();
        }
    }
}
