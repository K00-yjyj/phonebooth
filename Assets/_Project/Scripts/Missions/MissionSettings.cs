using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 기본값은 docs/design/game-design.md의 미션 표다. 난이도와 수치는 이 에셋의 Inspector에서 조정한다.
    // 새 미션은 Missions 목록에 프리팹을 추가하면 판마다 무작위 배치에 섞여 나온다(docs/development/missions.md).
    [CreateAssetMenu(menuName = "FactoryEscape/Mission Settings", fileName = "MissionSettings")]
    public sealed class MissionSettings : ScriptableObject
    {
        // 스테이지(난이도 단계) 하나. 밸런스는 이 두 숫자로 맞춘다.
        [Serializable]
        private sealed class Level
        {
            // 판마다 맵의 미션 자리에서 무작위로 골라 배치할 최대 미션 수. 자리가 모자라면 있는 만큼만 놓는다.
            [Min(1)]
            public int MaxMissions = 7;

            // 이만큼 완료하면 탈출할 수 있다. 배치된 미션이 이보다 적은 판에서만 배치 수로 줄인다.
            [Min(1)]
            public int EscapeTarget = 4;
        }

        // 판마다 배치 후보가 되는 미션 하나.
        [Serializable]
        public sealed class Entry
        {
            // Mission을 상속한 컴포넌트가 붙은 네트워크 프리팹. DefaultNetworkPrefabs에도 등록해야 스폰된다.
            public NetworkObject Prefab;

            // 다른 미션과 비교한 뽑힐 확률. 0이면 나오지 않는다.
            [Min(0f)]
            public float Weight = 1f;

            // 한 판에 나올 수 있는 최대 개수. 0이면 제한 없음.
            [Min(0)]
            public int MaxPerGame;

            // 이 인원 이상일 때만 나온다(협동 미션은 2).
            [Min(1)]
            public int MinPlayers = 1;

            // 이 단계(MissionDirector.Difficulty)부터 나온다. 어려운 미션을 뒤 단계에 풀어 차근차근 익히게 한다.
            [Min(1)]
            public int MinStage = 1;
        }

        // 시작 스테이지. 1이 가장 쉽다. 탈출할 때마다 1씩 오르고 상한은 없다.
        // Levels보다 큰 단계는 미션 수치만 마지막 단계 값을 쓰고, 괴물은 MonsterSettings의 단계별 강화로 계속 세진다.
        [SerializeField, Min(1)]
        private int _difficulty = 1;

        [SerializeField]
        private Level[] _levels =
        {
            new Level { MaxMissions = 9, EscapeTarget = 4 },
            new Level { MaxMissions = 9, EscapeTarget = 4 },
            new Level { MaxMissions = 9, EscapeTarget = 4 },
            new Level { MaxMissions = 10, EscapeTarget = 5 },
            new Level { MaxMissions = 10, EscapeTarget = 5 },
            new Level { MaxMissions = 10, EscapeTarget = 6 },
        };

        [SerializeField]
        private Entry[] _missions = Array.Empty<Entry>();

        // 일반 수리: E를 누르고 있어야 하는 시간.
        [SerializeField, Min(0.5f)]
        private float _repairHoldSeconds = 6f;

        // 고장난 전화부스에 누적 투입해야 하는 기존 배터리 수.
        [SerializeField, Min(1)]
        private int _telephoneRequiredBatteries = 1;

        [SerializeField, Min(0.1f)]
        private float _machineNoiseInterval = 1.5f;

        // 시간제한 미션의 유효 시간 배율. 수리가 진행될수록(완료/목표) 시작 배율에서 끝 배율로 줄어 촉박해진다.
        [SerializeField, Min(0.1f)]
        private float _timeLimitStartScale = 1f;

        [SerializeField, Min(0.1f)]
        private float _timeLimitEndScale = 0.6f;

        // 정보 교환형(정보 위치와 실행 위치가 다른 층): 정보가 바뀌는 주기 = (이동 시간 + 통화 여유) × 인원 계수 × 시간제한 배율.
        [SerializeField, Min(0f)]
        private float _infoCallSeconds = 20f;

        // 이동 시간 = NavMesh 경로 길이 ÷ 이 속도(m/s).
        [SerializeField, Min(0.1f)]
        private float _infoTravelSpeed = 3f;

        // 인원 수별 계수. 인덱스가 인원 수라 0번은 쓰지 않는다.
        [SerializeField]
        private float[] _infoPlayerFactors = { 0f, 3f, 1.2f, 1f, 0.9f };

        // 정보 교환형 실패(오입력) 시 조작이 막히는 시간. 경보 소음(NoiseType.Alarm)도 함께 난다.
        [SerializeField, Min(0f)]
        private float _infoFailLockSeconds = 10f;

        // 미션 오입력 경보음. 보안 코드·밸브·정보 교환이 모두 이 클립을 쓴다.
        // 비어 있으면 MissionTones가 만드는 임시 삑삑 소리로 되돌아간다.
        [SerializeField]
        private AudioClip _wrongInputAlarm;

        // 투명 미로가 길 밖을 밟았을 때 반복 재생하는 사이렌.
        [SerializeField]
        private AudioClip _sirenLoop;

        // 일반 수리가 절반을 넘을 때 기계가 크게 돌아가는 소리.
        [SerializeField]
        private AudioClip _repairHalfAlarm;

        // 일반 수리가 끝날 때 증기가 터지는 소리. 실패처럼 들리지 않게 사이렌 대신 쓴다.
        [SerializeField]
        private AudioClip _repairCompleteSound;

        public int Difficulty => _difficulty;
        public int MaxMissions => MaxMissionsFor(_difficulty);

        // 계약서에 적는 목표. 실제 목표는 EscapeTarget(placed)다.
        public int PlannedEscapeTarget => PlannedEscapeTargetFor(_difficulty);
        public IReadOnlyList<Entry> Missions => _missions;
        public float RepairHoldSeconds => _repairHoldSeconds;
        public int TelephoneRequiredBatteries => Mathf.Max(_telephoneRequiredBatteries, 1);
        public float MachineNoiseInterval => _machineNoiseInterval;

        // 단계는 끝없이 오른다. 미션 수치는 LevelFor가 마지막 단계로 묶는다.
        public int DifficultyForRound(int completedRounds)
        {
            return Mathf.Max(_difficulty + completedRounds, 1);
        }

        // 미션 수치가 따로 정의된 단계 수. 그보다 큰 단계는 마지막 값을 쓴다.
        public int LevelCount => _levels.Length;

        public int MaxMissionsFor(int difficulty)
        {
            return LevelFor(difficulty).MaxMissions;
        }

        public int PlannedEscapeTargetFor(int difficulty)
        {
            var level = LevelFor(difficulty);
            return Mathf.Min(level.EscapeTarget, level.MaxMissions);
        }

        private Level LevelFor(int difficulty)
        {
            return _levels[Mathf.Clamp(difficulty, 1, _levels.Length) - 1];
        }

        // 이번 판의 탈출 목표. 맵 자리가 모자라 목표보다 적게 배치됐으면 배치 수만큼만 요구한다.
        public int EscapeTarget(int placed)
        {
            return EscapeTarget(placed, _difficulty);
        }

        public int EscapeTarget(int placed, int difficulty)
        {
            return Mathf.Clamp(PlannedEscapeTargetFor(difficulty), 0, Mathf.Max(placed, 0));
        }

        // completion은 완료/목표(0~1)다.
        public float TimeLimitScale(float completion)
        {
            return Mathf.Lerp(_timeLimitStartScale, _timeLimitEndScale, Mathf.Clamp01(completion));
        }

        public float InfoFailLockSeconds => _infoFailLockSeconds;
        public AudioClip WrongInputAlarm => _wrongInputAlarm;
        public AudioClip SirenLoop => _sirenLoop;
        public AudioClip RepairHalfAlarm => _repairHalfAlarm;
        public AudioClip RepairCompleteSound => _repairCompleteSound;

        // travelMeters는 1인이면 정보 → 실행 위치, 2인 이상이면 실행 위치 → 가장 가까운 전화부스 경로 길이다.
        public float InfoPeriod(float travelMeters, int playerCount, float timeLimitScale)
        {
            float factor =
                _infoPlayerFactors.Length > 0
                    ? _infoPlayerFactors[Mathf.Clamp(playerCount, 0, _infoPlayerFactors.Length - 1)]
                    : 1f;
            return (travelMeters / _infoTravelSpeed + _infoCallSeconds)
                * Mathf.Max(factor, 0.1f)
                * timeLimitScale;
        }
    }
}
