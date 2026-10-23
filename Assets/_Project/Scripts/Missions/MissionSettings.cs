using System;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 기본값은 docs/design/game-design.md의 미션 표다. 난이도와 수치는 이 에셋의 Inspector에서 조정한다.
    [CreateAssetMenu(menuName = "FactoryEscape/Mission Settings", fileName = "MissionSettings")]
    public sealed class MissionSettings : ScriptableObject
    {
        [Serializable]
        private sealed class Level
        {
            // 인원 수별 수리 목표. 인덱스가 인원 수라 0번은 쓰지 않는다.
            public int[] RepairTargets = { 0, 3, 4, 4, 5 };
        }

        // 1이 가장 쉽다. 단계는 Levels에 추가해 늘리고, 그보다 큰 값은 마지막 단계로 본다.
        [SerializeField, Min(1)]
        private int _difficulty = 2;

        [SerializeField]
        private Level[] _levels =
        {
            new Level { RepairTargets = new[] { 0, 2, 3, 3, 4 } },
            new Level { RepairTargets = new[] { 0, 3, 4, 4, 5 } },
            new Level { RepairTargets = new[] { 0, 4, 5, 6, 7 } },
        };

        // 일반 수리: E를 누르고 있어야 하는 시간.
        [SerializeField, Min(0.5f)]
        private float _repairHoldSeconds = 6f;

        [SerializeField, Min(0.1f)]
        private float _machineNoiseInterval = 1.5f;

        // 시간제한 미션의 유효 시간 배율. 수리가 진행될수록(완료/목표) 시작 배율에서 끝 배율로 줄어 촉박해진다.
        [SerializeField, Min(0.1f)]
        private float _timeLimitStartScale = 1f;

        [SerializeField, Min(0.1f)]
        private float _timeLimitEndScale = 0.6f;

        public int Difficulty => _difficulty;
        public float RepairHoldSeconds => _repairHoldSeconds;
        public float MachineNoiseInterval => _machineNoiseInterval;

        public int RepairTarget(int playerCount)
        {
            int[] targets = _levels[Mathf.Clamp(_difficulty, 1, _levels.Length) - 1].RepairTargets;
            return targets[Mathf.Clamp(playerCount, 0, targets.Length - 1)];
        }

        // completion은 완료/목표(0~1)다.
        public float TimeLimitScale(float completion)
        {
            return Mathf.Lerp(_timeLimitStartScale, _timeLimitEndScale, Mathf.Clamp01(completion));
        }
    }
}
