using FactoryEscape.Audio;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 소음 이벤트 중 괴물 위치에서 들리는 소리를 조사 대상으로 넘긴다.
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class MonsterHearing : MonoBehaviour
    {
        [SerializeField]
        private NoiseSettings _noiseSettings;

        private MonsterBrain _brain;

        // 괴물이 실제로 들은 소리. 학습 에이전트가 "미션에서 작업 소리가 났다"를 판단할 때 쓴다(서버에서만 발생).
        public event System.Action<NoiseEvent> Heard;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
        }

        private void OnEnable()
        {
            NoiseEvents.Emitted += OnNoise;
        }

        private void OnDisable()
        {
            NoiseEvents.Emitted -= OnNoise;
        }

        private void OnNoise(NoiseEvent noise)
        {
            // 클라이언트에서는 MonsterBrain이 꺼지므로 청각 판정도 서버에서만 한다.
            if (_brain.enabled && _noiseSettings.CanHear(noise, transform.position, _brain.Floor))
            {
                _brain.HearNoise(noise.Position);
                if (!_brain.IsInVent)
                {
                    Heard?.Invoke(noise);
                }
            }
        }
    }
}
