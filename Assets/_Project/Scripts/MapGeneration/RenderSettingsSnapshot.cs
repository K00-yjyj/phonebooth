using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.MapGeneration
{
    // 특수 맵(백룸·안개)이 바꾼 환경광·안개 값. 맵이 사라질 때 씬 원래 값으로 돌린다.
    internal sealed class RenderSettingsSnapshot
    {
        private AmbientMode _ambientMode;
        private Color _ambientLight;
        private bool _fog;
        private FogMode _fogMode;
        private Color _fogColor;
        private float _fogStart;
        private float _fogEnd;

        public static RenderSettingsSnapshot Capture() =>
            new RenderSettingsSnapshot
            {
                _ambientMode = RenderSettings.ambientMode,
                _ambientLight = RenderSettings.ambientLight,
                _fog = RenderSettings.fog,
                _fogMode = RenderSettings.fogMode,
                _fogColor = RenderSettings.fogColor,
                _fogStart = RenderSettings.fogStartDistance,
                _fogEnd = RenderSettings.fogEndDistance,
            };

        public void Restore()
        {
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientLight = _ambientLight;
            RenderSettings.fog = _fog;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;
        }
    }
}
