using FactoryEscape.Audio;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 플레이어가 말하는 동안 일정 간격으로 음성 소음을 낸다. 서버 쪽 플레이어 오브젝트에서 동작한다.
    [RequireComponent(typeof(MonsterTarget))]
    public sealed class VoiceNoiseEmitter : MonoBehaviour
    {
        // 층 계산 기준을 괴물과 맞추기 위해 같은 설정을 쓴다.
        [SerializeField]
        private MonsterSettings _monsterSettings;

        [SerializeField]
        private float _interval = 0.5f;

        private MonsterTarget _target;
        private float _untilNext;

        // 음성 기능이 말하기 시작·끝을 알려 준다.
        public bool IsSpeaking { get; set; }

        // 최근 목소리 크기(dBFS). NoiseSettings가 이 값으로 반경을 정한다.
        public float VoiceLevelDb { get; set; }

        private void Awake()
        {
            _target = GetComponent<MonsterTarget>();
        }

        private void Update()
        {
            // 사망자는 사망자 채널로만 말하므로 괴물을 부르지 않는다.
            if (!IsSpeaking || !_target.IsAlive)
            {
                _untilNext = 0f;
                return;
            }

            _untilNext -= Time.deltaTime;
            if (_untilNext > 0f)
            {
                return;
            }

            _untilNext += _interval;
            Vector3 position = transform.position;
            NoiseEvents.Emit(
                NoiseType.Voice,
                position,
                _monsterSettings.FloorOf(position),
                VoiceLevelDb
            );
        }
    }
}
