using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Missions;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster.Learning
{
    // 괴물 학습 씬 진행자. 네트워크 없이 맵을 만들고 괴물을 놓고, 한 판이 끝나면 지우고 새 맵으로 다시 한다.
    public sealed class MonsterTrainingBootstrap : MonoBehaviour
    {
        private const string MapRootName = "GeneratedMap";
        private const string MonsterSpotName = "MonsterSpawnPoint";
        private const string PlayerStartPath = "GeneratedMap/PlayerStart";

        // 0이면 판마다 다른 맵. 같은 맵을 다시 보고 싶으면 숫자를 넣는다.
        [SerializeField]
        private int _fixedSeed;

        [SerializeField]
        private GameObject _monsterPrefab;

        // 엘리베이터 안 시작 자리(Spot_1~4)에 놓는다. 자리 수보다 많이 놓지 않는다.
        [SerializeField]
        private GameObject _botPrefab;

        // 환풍구 배치기는 맵이 생긴 다음 프레임부터 환풍구를 놓는다. 그때까지 괴물을 꺼내지 않는다.
        [SerializeField]
        private float _ventWaitSeconds = 5f;

        // 한 판 길이. 학습 기준은 600초, 씬을 확인할 때는 짧게 둔다. 봇이 모두 죽으면 일찍 끝난다.
        [SerializeField]
        private float _episodeSeconds = 600f;

        // 실제 게임과 같은 미션 배치·탈출 목표. Gameplay의 MissionDirector가 쓰는 에셋을 그대로 연결한다.
        [SerializeField]
        private MissionSettings _missionSettings;

        private readonly List<MonsterTarget> _bots = new List<MonsterTarget>();
        private readonly List<PlayerBot> _playerBots = new List<PlayerBot>();
        private readonly List<Vector3> _boarding = new List<Vector3>();
        private GameObject _monster;
        private TrainingMatch _match;
        private int _episode;

        private IEnumerator Start()
        {
            // 서버에서 특정 판을 재현할 때: MonsterTraining.x86_64 --seed 652301636
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--seed" && int.TryParse(args[i + 1], out int seed))
                {
                    _fixedSeed = seed;
                }
            }

            while (true)
            {
                yield return BeginEpisode();
                float startedAt = Time.time;
                float endsAt = startedAt + _episodeSeconds;
                yield return new WaitUntil(() =>
                    Time.time >= endsAt || AllBotsDead() || _match.Departed
                );
                LogEpisodeEnd(Time.time - startedAt);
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

            Debug.Log($"[MonsterTraining] 환풍구 대기 끝, 환풍구 {MonsterVent.Active.Count}개");
            SpawnBots();
            Debug.Log($"[MonsterTraining] 봇 {_playerBots.Count}명 스폰");
            SpawnMonster();
            Debug.Log("[MonsterTraining] 괴물 스폰");

            // 맵과 수명을 같이한다. 봇이 생긴 뒤에 만들어야 인원 조건으로 미션을 고를 수 있다.
            _match = GameObject.Find(MapRootName).AddComponent<TrainingMatch>();
            _match.Setup(_missionSettings, _playerBots, _boarding);
        }

        // 학습 설정을 정할 때 판 길이와 결정 수를 보는 근거. 서버 학습 로그에서도 같은 줄을 센다.
        private void LogEpisodeEnd(float elapsed)
        {
            string reason = "시간 종료";
            if (_match.Departed)
            {
                reason = "탈출";
            }
            else if (AllBotsDead())
            {
                reason = "전원 사망";
            }

            string monster = "";
            if (_monster != null && _monster.TryGetComponent(out MonsterAgent agent))
            {
                monster =
                    $"결정 {agent.DecisionCount}회, 추격 {agent.ChaseCount}회, 타격 {agent.HitCount}회, "
                    + $"처치 {agent.KillCount}명, 미션 패널티 {agent.MissionPenaltyCount}회, "
                    + $"매복 {agent.AmbushCount}회, 흉내 {agent.MimicCount}회, 환풍구 선택 {agent.VentChoiceCount}회, "
                    + $"걷기 선택 {agent.WalkChoiceCount}회, 누적 보상 {agent.GetCumulativeReward():F2}, ";
            }

            Debug.Log(
                $"[MonsterTraining] {_episode}판 끝, {reason}, {elapsed:F0}초, {monster}"
                    + $"미션 {_match.CompletedCount}/{_match.Target}, 탈출 {_match.EscapedCount}명, {_match.Stats}"
            );
        }

        private void EndEpisode()
        {
            // 괴물을 지우기 전에 학습 에피소드를 닫는다. 탈출·전원 사망은 끝, 시간 종료는 중간에 끊긴 것으로 알린다.
            if (_monster != null && _monster.TryGetComponent(out MonsterAgent agent))
            {
                if (_match.Departed || AllBotsDead())
                {
                    agent.OnBotsEscaped(_match.EscapedCount);
                    agent.EndEpisode();
                }
                else
                {
                    agent.EpisodeInterrupted();
                }
            }

            foreach (MonsterTarget bot in _bots)
            {
                if (bot != null)
                {
                    Destroy(bot.gameObject);
                }
            }

            _bots.Clear();
            _playerBots.Clear();
            _boarding.Clear();
            _match = null;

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

        private bool AllBotsDead()
        {
            if (_bots.Count == 0)
            {
                return false;
            }

            foreach (MonsterTarget bot in _bots)
            {
                if (bot.IsAlive)
                {
                    return false;
                }
            }

            return true;
        }

        private void SpawnBots()
        {
            GameObject start = GameObject.Find(PlayerStartPath);
            if (start == null)
            {
                Debug.LogError("[MonsterTraining] 플레이어 시작 자리가 없습니다.");
                return;
            }

            foreach (Transform spot in start.transform)
            {
                if (
                    !NavMesh.SamplePosition(
                        spot.position,
                        out NavMeshHit ground,
                        2f,
                        NavMesh.AllAreas
                    )
                )
                {
                    continue;
                }

                GameObject bot = Instantiate(_botPrefab, ground.position, spot.rotation);
                _bots.Add(bot.GetComponent<MonsterTarget>());
                _playerBots.Add(bot.GetComponent<PlayerBot>());
                _boarding.Add(ground.position);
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
