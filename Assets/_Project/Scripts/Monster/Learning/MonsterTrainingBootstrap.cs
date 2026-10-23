using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster.Learning
{
    // 괴물 학습 씬 진행자. 네트워크 없이 맵을 만들고 괴물을 놓고, 한 판이 끝나면 지우고 새 맵으로 다시 한다.
    public sealed class MonsterTrainingBootstrap : MonoBehaviour
    {
        private const string MapRootName = "GeneratedMap";
        private const string MonsterSpotName = "MonsterSpawnPoint";

        // 0이면 판마다 다른 맵. 같은 맵을 다시 보고 싶으면 숫자를 넣는다.
        [SerializeField]
        private int _fixedSeed;

        [SerializeField]
        private GameObject _monsterPrefab;

        // 환풍구 배치기는 맵이 생긴 다음 프레임부터 환풍구를 놓는다. 그때까지 괴물을 꺼내지 않는다.
        [SerializeField]
        private float _ventWaitSeconds = 5f;

        // 한 판 길이. 학습 기준은 600초, 씬을 확인할 때는 짧게 둔다.
        [SerializeField]
        private float _episodeSeconds = 600f;

        private GameObject _monster;
        private int _episode;

        private IEnumerator Start()
        {
            while (true)
            {
                yield return BeginEpisode();
                yield return new WaitForSeconds(_episodeSeconds);
                EndEpisode();

                // Destroy는 프레임이 끝날 때 지운다. 한 프레임 쉬지 않으면 옛 맵이 남은 채로 새 맵이 생기고,
                // 이름으로 맵·괴물 자리를 찾는 코드가 옛 것을 집는다.
                yield return null;
            }
        }

        private IEnumerator BeginEpisode()
        {
            _episode++;
            int seed = _fixedSeed != 0 ? _fixedSeed : Random.Range(1, int.MaxValue);
            Debug.Log($"[MonsterTraining] {_episode}판 시작, seed={seed}");
            TempMapGenerator.Generate(seed, true);

            float deadline = Time.time + _ventWaitSeconds;
            while (MonsterVent.Active.Count == 0 && Time.time < deadline)
            {
                yield return null;
            }

            SpawnMonster();
        }

        private void EndEpisode()
        {
            if (_monster != null)
            {
                Destroy(_monster);
            }

            GameObject map = GameObject.Find(MapRootName);
            if (map != null)
            {
                Destroy(map);
            }
        }

        private void SpawnMonster()
        {
            GameObject spot = GameObject.Find(MonsterSpotName);
            if (
                spot == null
                || !NavMesh.SamplePosition(
                    spot.transform.position,
                    out NavMeshHit ground,
                    2f,
                    NavMesh.AllAreas
                )
            )
            {
                Debug.LogError("[MonsterTraining] 괴물 자리나 그 근처 NavMesh가 없습니다.");
                return;
            }

            _monster = Instantiate(_monsterPrefab, ground.position, Quaternion.identity);
        }
    }
}
