using UnityEngine;

namespace FactoryEscape.Monster
{
    // 추격이 시작될 때마다 서버에서 추격 모션 하나를 고른다. 고른 모션은 그 추격이 끝날 때까지 유지된다.
    // 괴물 단계(MonsterBrain.Stage)가 _firstVariantStage 미만이면 늘 기존 달리기(Run)다.
    // 고른 결과는 각 모션 컴포넌트(MonsterHandCrawl·MonsterCreepyCrawl)가 NetworkVariable로 클라이언트에 보낸다.
    [RequireComponent(typeof(MonsterBrain), typeof(MonsterHandCrawl), typeof(MonsterCreepyCrawl))]
    public sealed class MonsterChasePicker : MonoBehaviour
    {
        public enum ChaseMotion
        {
            Run,
            CreepyCrawl,
            FastCreepyCrawl,
            HandCrawl,
        }

        [SerializeField, Min(1)]
        private int _firstVariantStage = 3;

        // 3단계 이상에서 각 모션을 고를 비율. 합이 100이 아니어도 비율로 나눈다.
        [SerializeField, Min(0f)]
        private float _runWeight = 40f;

        [SerializeField, Min(0f)]
        private float _creepyCrawlWeight = 20f;

        [SerializeField, Min(0f)]
        private float _fastCreepyCrawlWeight = 20f;

        [SerializeField, Min(0f)]
        private float _handCrawlWeight = 20f;

        private MonsterBrain _brain;
        private MonsterHandCrawl _handCrawl;
        private MonsterCreepyCrawl _creepyCrawl;

        // 마지막으로 고른 모션(서버). 확인·로그용.
        public ChaseMotion LastChoice { get; private set; }

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _handCrawl = GetComponent<MonsterHandCrawl>();
            _creepyCrawl = GetComponent<MonsterCreepyCrawl>();
        }

        // ChaseStarted는 서버의 MonsterBrain에서만 발생한다.
        private void OnEnable()
        {
            _brain.ChaseStarted += OnChaseStarted;
        }

        private void OnDisable()
        {
            _brain.ChaseStarted -= OnChaseStarted;
        }

        private void OnChaseStarted()
        {
            LastChoice = _brain.Stage >= _firstVariantStage ? Roll() : ChaseMotion.Run;
            switch (LastChoice)
            {
                case ChaseMotion.CreepyCrawl:
                    _creepyCrawl.ServerBegin(false);
                    break;
                case ChaseMotion.FastCreepyCrawl:
                    _creepyCrawl.ServerBegin(true);
                    break;
                case ChaseMotion.HandCrawl:
                    _handCrawl.ServerBegin();
                    break;
            }
        }

        private ChaseMotion Roll()
        {
            float total =
                _runWeight + _creepyCrawlWeight + _fastCreepyCrawlWeight + _handCrawlWeight;
            if (total <= 0f)
            {
                return ChaseMotion.Run;
            }

            float pick = Random.value * total;
            if ((pick -= _creepyCrawlWeight) < 0f)
            {
                return ChaseMotion.CreepyCrawl;
            }

            if ((pick -= _fastCreepyCrawlWeight) < 0f)
            {
                return ChaseMotion.FastCreepyCrawl;
            }

            if ((pick -= _handCrawlWeight) < 0f)
            {
                return ChaseMotion.HandCrawl;
            }

            return ChaseMotion.Run;
        }
    }
}
