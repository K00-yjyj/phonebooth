using System.Collections.Generic;
using FactoryEscape.Missions;
using FactoryEscape.Telephone;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 순찰 지점마다 예측 모델(PatrolPresenceModel)의 입력을 만들어 확률을 낸다(S15P31E107-609).
    // 괴물이 알 수 있는 것만 쓴다: 들은 소리, 자기가 다녀간 곳, 미션·부스 자리, 시간·인원·단계. 플레이어 위치는 쓰지 않는다.
    // 계산식과 상수는 학습 스크립트(patrol_presence_train.py)와 같아야 한다. 한쪽만 바꾸면 모델이 다른 입력을 받는다.
    public sealed class PatrolPresenceTracker
    {
        private const float NearDistance = 10f;
        private const float FloorPenalty = 30f;
        private const float HeardWindowSeconds = 120f;
        private const float NeverVisitedExtraSeconds = 60f;
        private const float VisitCapSeconds = 600f;
        private const float NoFixtureDistance = 99.99f;

        // 매치 로그의 괴물 위치 간격과 같다. 학습 때 "다녀간 곳"을 이 간격의 위치로 쟀다.
        private const float VisitSampleSeconds = 0.5f;

        private readonly PatrolPresenceModel _model;
        private readonly MonsterSettings _settings;
        private readonly float _appearedTime;
        private readonly int _players;
        private readonly int _stage;
        private readonly Dictionary<MonsterWaypoint, float> _heardAt =
            new Dictionary<MonsterWaypoint, float>();
        private readonly Dictionary<MonsterWaypoint, float> _visitedAt =
            new Dictionary<MonsterWaypoint, float>();
        private readonly float[] _features = new float[PatrolPresenceModel.FeatureCount];
        private float _nextVisitSample;

        public PatrolPresenceTracker(
            PatrolPresenceModel model,
            MonsterSettings settings,
            float appearedTime,
            int players,
            int stage
        )
        {
            _model = model;
            _settings = settings;
            _appearedTime = appearedTime;
            _players = players;
            _stage = stage;
        }

        public void Heard(MonsterWaypoint room)
        {
            _heardAt[room] = Time.time;
        }

        // 매 프레임 부른다. 괴물이 가까이 있는 순찰 지점을 "방금 다녀간 곳"으로 남긴다.
        public void Tick(Vector3 monsterPosition)
        {
            if (Time.time < _nextVisitSample)
            {
                return;
            }

            _nextVisitSample = Time.time + VisitSampleSeconds;
            int floor = _settings.FloorOf(monsterPosition);
            foreach (MonsterWaypoint waypoint in MonsterWaypoint.Active)
            {
                if (
                    _settings.FloorOf(waypoint.Position) == floor
                    && FlatDistance(waypoint.Position, monsterPosition) <= NearDistance
                )
                {
                    _visitedAt[waypoint] = Time.time;
                }
            }
        }

        public float Probability(MonsterWaypoint waypoint, Vector3 monsterPosition)
        {
            Fill(waypoint, monsterPosition);
            return _model.Probability(_features);
        }

        // 입력을 채운다. 학습 스크립트의 extract()와 한 줄씩 대응한다.
        private void Fill(MonsterWaypoint waypoint, Vector3 monsterPosition)
        {
            Vector3 position = waypoint.Position;
            int floor = _settings.FloorOf(position);
            float now = Time.time;
            float elapsed = now - _appearedTime;

            float heardAge = HeardWindowSeconds + 1f;
            if (
                _heardAt.TryGetValue(waypoint, out float heard)
                && now - heard <= HeardWindowSeconds
            )
            {
                heardAge = now - heard;
            }

            float visitAge = _visitedAt.TryGetValue(waypoint, out float visited)
                ? now - visited
                : elapsed + NeverVisitedExtraSeconds;

            float mission = NoFixtureDistance;
            foreach (Mission candidate in Mission.All)
            {
                // 전화 배터리 미션은 배치 뒤 부스로 옮겨 가 매치 로그의 위치와 달라서 학습 때도 뺐다. 부스 거리에 잡힌다.
                if (!candidate.IsCompleted && !(candidate is TelephoneBatteryMission))
                {
                    mission = Mathf.Min(
                        mission,
                        FixtureDistance(candidate.transform.position, position, floor)
                    );
                }
            }

            float booth = NoFixtureDistance;
            foreach (TelephoneBooth candidate in TelephoneBooth.All)
            {
                booth = Mathf.Min(
                    booth,
                    FixtureDistance(candidate.transform.position, position, floor)
                );
            }

            _features[(int)PatrolPresenceModel.Feature.FloorGap] = Mathf.Abs(
                _settings.FloorOf(monsterPosition) - floor
            );
            _features[(int)PatrolPresenceModel.Feature.HeardAge] = heardAge;
            _features[(int)PatrolPresenceModel.Feature.VisitAge] = Mathf.Min(
                visitAge,
                VisitCapSeconds
            );
            _features[(int)PatrolPresenceModel.Feature.MissionDistance] = mission;
            _features[(int)PatrolPresenceModel.Feature.BoothDistance] = booth;
            _features[(int)PatrolPresenceModel.Feature.Elapsed] = elapsed;
            _features[(int)PatrolPresenceModel.Feature.Players] = _players;
            _features[(int)PatrolPresenceModel.Feature.Stage] = _stage;
            _features[(int)PatrolPresenceModel.Feature.Floor] = floor;
        }

        // 층이 다르면 층마다 일정 거리를 더한다. 층 사이 실제 길이는 맵마다 달라 학습 때도 이렇게 쟀다.
        private float FixtureDistance(Vector3 fixture, Vector3 waypoint, int waypointFloor)
        {
            return FlatDistance(fixture, waypoint)
                + Mathf.Abs(_settings.FloorOf(fixture) - waypointFloor) * FloorPenalty;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }
    }
}
