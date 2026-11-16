using FactoryEscape.Audio;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // FacilityStalker 전용 미행·돌진 수치. 시야·청각 자체는 이 괴물 전용 MonsterSettings·NoiseSettings 에셋에서 줄이고 늘린다.
    [CreateAssetMenu(menuName = "FactoryEscape/Stalker Settings", fileName = "StalkerSettings")]
    public sealed class StalkerSettings : ScriptableObject
    {
        [Header("표적: 소리 위치에서 이 거리 안의 산 플레이어가 낸 소리로 본다")]
        [SerializeField]
        private float _sourceRadius = 2.5f;

        [Header("미행: 마지막으로 들린 발소리 지점과 이 거리 사이를 유지한다")]
        [SerializeField]
        private float _followNear = 8f;

        [SerializeField]
        private float _followFar = 12f;

        // 플레이어 걷기(3 m/s)보다 빨라야 걸어서 멀어지는 표적에게 다가간다.
        [SerializeField]
        private float _stalkSpeed = 3.5f;

        // 미행이 길어질수록 유지 거리를 이 값까지 좁힌다. 시야(3.5 m) 안에 들면 공격으로 넘어간다.
        [SerializeField]
        private float _closestFollowNear = 3f;

        [SerializeField]
        private float _closeInSeconds = 20f;

        // 표적 소리가 이만큼 끊기면 놓치고 미행을 그만둔다.
        [SerializeField]
        private float _loseSeconds = 10f;

        [Header("돌진: 표적이 이 소리를 이 거리 안에서 내면 멈칫한 뒤 돌진한다")]
        [SerializeField]
        private NoiseType[] _lungeNoises =
        {
            NoiseType.Run,
            NoiseType.PhoneCall,
            NoiseType.Machine,
            NoiseType.Alarm,
        };

        [SerializeField]
        private float _lungeRange = 15f;

        [SerializeField]
        private float _listenSeconds = 0.7f;

        [SerializeField]
        private float _lungeSpeed = 8.5f;

        [SerializeField]
        private float _lungeAcceleration = 40f;

        [SerializeField]
        private float _lungeSeconds = 3.5f;

        [Header("지침: 돌진이 끝나거나 표적을 때린 뒤 이 시간 동안 듣지 못한다")]
        [SerializeField]
        private float _restSeconds = 6f;

        public float SourceRadius => _sourceRadius;
        public float FollowNear => _followNear;
        public float FollowFar => _followFar;
        public float StalkSpeed => _stalkSpeed;
        public float ClosestFollowNear => _closestFollowNear;
        public float CloseInSeconds => _closeInSeconds;
        public float LoseSeconds => _loseSeconds;
        public float LungeRange => _lungeRange;
        public float ListenSeconds => _listenSeconds;
        public float LungeSpeed => _lungeSpeed;
        public float LungeAcceleration => _lungeAcceleration;
        public float LungeSeconds => _lungeSeconds;
        public float RestSeconds => _restSeconds;

        public bool IsLungeNoise(NoiseType type)
        {
            return System.Array.IndexOf(_lungeNoises, type) >= 0;
        }
    }
}
