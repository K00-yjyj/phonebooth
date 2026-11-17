using FactoryEscape.Monster;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Testing
{
    // SpiderCrab 기믹 전용 테스트 씬(S15P31E107-582). 메인 에디터를 호스트로 시작하고 씬의 SpiderCrab을 스폰한다.
    // 벽·천장 이동, 몸 시야, 공격 보류, 다리 소리, 거미줄 설치·소멸을 플레이어 없이 확인한다(밟기·스태미나는 Gameplay에서 확인).
    // 표면 상태가 바뀔 때와 벽·천장에 있는 동안 공격이 시작되면 로그를 남긴다.
    [DefaultExecutionOrder(-100)]
    public sealed class SpiderCrabGimmicksTestHarness : MonoBehaviour
    {
        [SerializeField]
        private NetworkManager _network;

        [SerializeField]
        private MonsterBrain _monster;

        private SpiderCrabSurfaceCrawl _crawl;
        private SpiderCrabSurfaceCrawl.Mode _lastMode;

        // 확인용: 벽·천장에 있는 동안 시작된 공격 수(0이어야 한다)와 표면 상태 전환 수.
        public int OffFloorAttacks { get; private set; }
        public int ModeChanges { get; private set; }

        private void Awake()
        {
            _crawl = _monster.GetComponent<SpiderCrabSurfaceCrawl>();
            _monster.AttackStarted += OnAttackStarted;
        }

        private void Start()
        {
            if (_network != null && !_network.IsListening)
            {
                Debug.Log($"[SpiderCrabTest] StartHost {_network.StartHost()}");
            }

            NetworkObject monsterObject = _monster.GetComponent<NetworkObject>();
            if (_network != null && _network.IsServer && !monsterObject.IsSpawned)
            {
                monsterObject.Spawn();
            }
        }

        private void OnDestroy()
        {
            if (_monster != null)
            {
                _monster.AttackStarted -= OnAttackStarted;
            }
        }

        private void Update()
        {
            if (_crawl.CurrentMode != _lastMode)
            {
                Debug.Log(
                    $"[SpiderCrabTest] t={Time.timeSinceLevelLoad:F2} {_lastMode} -> {_crawl.CurrentMode} root={_monster.transform.position} body={_crawl.BodyOrigin}"
                );
                _lastMode = _crawl.CurrentMode;
                ModeChanges++;
            }
        }

        private void OnAttackStarted()
        {
            if (_crawl.IsOffFloor)
            {
                OffFloorAttacks++;
                Debug.LogError($"[SpiderCrabTest] 벽·천장({_crawl.CurrentMode})에서 공격이 시작됨");
            }
        }
    }
}
