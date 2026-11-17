using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Monster;
using FactoryEscape.Telemetry;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Networking
{
    // 게임 씬에 하나 둔다. 모든 피어가 맵을 만든 뒤 서버가 맵 생성기가 고른 괴물 자리에 괴물을 스폰한다.
    // 괴물 AI는 서버에서만 돌고, 클라이언트는 NetworkTransform으로 위치만 받는다.
    // 기획의 등장 시점(문 열림 10초 뒤)은 엘리베이터 대기 흐름(S15P31E107-109)이 생기면 그쪽에서 부르게 바꾼다.
    public class MonsterSpawner : NetworkBehaviour
    {
        // 맵 생성기가 고른 괴물 자리 표시(빨간 캡슐)의 이름.
        private const string SpawnMarkerName = "MonsterSpawnPoint";

        // 표시는 바닥보다 높이 떠 있으므로 이 거리 안에서 걸을 수 있는 바닥을 찾는다.
        private const float NavMeshSearchDistance = 3f;

        // 라운드 비율표(Resources/MonsterRoster)가 없을 때 쓰는 기본 괴물.
        [SerializeField]
        private NetworkObject _monsterPrefab;

        // 판 시작 뒤 괴물이 나오기까지 기다리는 시간. 시작하자마자 괴물이 1층으로 달려와 붐비지 않게 한다.
        [SerializeField, Min(0f)]
        private float _spawnDelaySeconds = 15f;

        private static readonly System.Random _random = new();

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted += SpawnMonster;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= SpawnMonster;
            }
        }

        private void SpawnMonster(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut
        )
        {
            if (sceneName != gameObject.scene.name)
            {
                return;
            }

            StartCoroutine(SpawnAfterDelay());
        }

        private IEnumerator SpawnAfterDelay()
        {
            yield return new WaitForSeconds(_spawnDelaySeconds);
            if (!IsSpawned)
            {
                yield break;
            }

            var marker = GameObject.Find(SpawnMarkerName);
            if (
                marker == null
                || !NavMesh.SamplePosition(
                    marker.transform.position,
                    out var ground,
                    NavMeshSearchDistance,
                    NavMesh.AllAreas
                )
            )
            {
                Debug.LogError(
                    "[MonsterSpawner] 괴물 자리나 그 근처 NavMesh가 없어 괴물을 스폰하지 못했습니다."
                );
                yield break;
            }

            var monster = Instantiate(PickMonster(), ground.position, Quaternion.identity);
            monster.Spawn(destroyWithScene: true);
            MatchRecorder.Begin(monster.GetComponent<MonsterBrain>());
        }

        // 라운드 시작(씬 로드 완료) 때 서버가 한 번만 고른다. 라운드가 끝날 때까지 다시 고르지 않는다.
        // 맵 생성이 UnityEngine.Random 시드를 정하므로 맵과 엮이지 않게 따로 둔 난수를 쓴다.
        private NetworkObject PickMonster()
        {
            var roster = MonsterRoster.Load();
            int completedRounds = RoundContinuation.CompletedRounds;
            int index =
                roster != null ? roster.PickIndex(completedRounds, _random.NextDouble()) : -1;
            if (index < 0)
            {
                return _monsterPrefab;
            }

            var prefab = roster[index].Prefab;
            Debug.Log($"[MonsterSpawner] {completedRounds + 1}라운드 괴물: {prefab.name}");
            return prefab;
        }
    }
}
