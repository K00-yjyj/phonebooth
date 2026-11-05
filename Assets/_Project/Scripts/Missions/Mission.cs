using System.Collections.Generic;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 구역 미션 하나. 완료는 서버가 정해 모두에게 동기화하고 MissionDirector가 집계한다.
    // 새 기믹은 이 클래스를 상속해 조작만 구현하고, 끝나면 Complete()를 부른다.
    // 배치는 MissionDirector가 MissionSettings 목록에서 무작위로 정한다(docs/development/missions.md).
    public abstract class Mission : NetworkBehaviour
    {
        public const ulong NoClient = ulong.MaxValue;
        public const string SpawnMarkerName = "MissionSpawnPoint";

        private static readonly List<Mission> _all = new List<Mission>();

        private readonly List<Pose> _extraSpots = new List<Pose>();

        // 서버만 채운다. 장치를 조작한 사람은 성공 여부와 관계없이 넣고, 완료 때 모두 1회씩 받는다.
        private readonly List<ulong> _operators = new List<ulong>();

        private readonly NetworkVariable<bool> _completed = new NetworkVariable<bool>();

        public static IReadOnlyList<Mission> All => _all;

        // 서버에서만 발생한다. 매치 로그가 받는다. 한 사람이 그 미션을 처음 조작했을 때 한 번.
        public static event System.Action<Mission, ulong> Touched;

        // 서버에서만 발생한다. 오입력처럼 벌칙이 붙는 실패마다.
        public static event System.Action<Mission> Failed;

        // 서버에서만 발생한다. 검증을 통과한 조작 단계마다(수리 시작·중단·진행, 밸브 돌리기·확정, 키 입력, 전선 연결, 부품·배터리 삽입).
        // 매치 로그가 봇 학습용으로 "작업을 어떻게 했는지"를 남긴다(schema 6). step은 짧은 영문, value는 단계별 정수.
        public static event System.Action<Mission, ulong, string, int> Worked;

        public bool IsCompleted => _completed.Value;

        public int Floor => MissionDirector.Instance.FloorOf(transform.position);

        // 정보 단말기처럼 본체와 떨어진 자리가 더 필요한 미션은 개수를 돌려준다. 자리마다 방 하나를 쓴다.
        // 서버가 프리팹에서 읽으므로 상수처럼 구현한다.
        public virtual int ExtraSpotCount => 0;

        // Existing world fixtures, such as telephone booths, can constrain placement.
        public virtual bool CanPlace(Vector3 position)
        {
            return true;
        }

        // 서버에서만 채워진다. 스폰 직전에 받으므로 OnNetworkSpawn(서버)에서 부품을 스폰하면 된다.
        protected IReadOnlyList<Pose> ExtraSpots => _extraSpots;

        // 추가 자리 후보가 이 미션에 맞는지. 예: 본체와 다른 층만 받기. 프리팹에서 부르므로 필드를 쓰지 않는다.
        public virtual bool AcceptsExtraSpot(Vector3 main, Vector3 candidate)
        {
            return true;
        }

        public override void OnNetworkSpawn()
        {
            _all.Add(this);
            // 쓰지 않은 자리 표시도 보이지 않게 한다. 맵은 피어마다 따로 만들어지므로 모든 피어에서 숨긴다.
            SpawnMarkers.HideAll(SpawnMarkerName);
        }

        public override void OnNetworkDespawn()
        {
            _all.Remove(this);
        }

        internal void AssignExtraSpots(IEnumerable<Pose> spots)
        {
            _extraSpots.Clear();
            _extraSpots.AddRange(spots);
        }

        // 서버에서만 부른다. 두 번 불러도 한 번만 집계된다.
        protected void Complete()
        {
            if (!IsServer || _completed.Value)
            {
                return;
            }

            _completed.Value = true;
            MissionDirector.Instance.ReportCompleted(this, _operators);
        }

        // 서버에서 검증을 통과한 조작마다 부른다. 정보를 불러 준 사람은 장치를 만지지 않으므로 들어가지 않는다.
        internal void Credit(ulong clientId)
        {
            if (IsServer && !IsCompleted && clientId != NoClient && !_operators.Contains(clientId))
            {
                _operators.Add(clientId);
                Touched?.Invoke(this, clientId);
            }
        }

        internal void ReportFailed()
        {
            if (IsServer)
            {
                Failed?.Invoke(this);
            }
        }

        internal void ReportWork(ulong clientId, string step, int value)
        {
            if (IsServer)
            {
                Worked?.Invoke(this, clientId, step, value);
            }
        }

        // 기획서 부스와 같은 기준: 수평 거리와 높이 차 안에 살아 있는 플레이어가 있어야 조작할 수 있다.
        protected bool IsPlayerInRange(ulong clientId, float distance, float height)
        {
            NetworkObject player;
            if (IsServer)
            {
                player = NetworkManager.ConnectedClients.TryGetValue(clientId, out var client)
                    ? client.PlayerObject
                    : null;
            }
            else
            {
                player =
                    clientId == NetworkManager.LocalClientId
                        ? NetworkManager.LocalClient?.PlayerObject
                        : null;
            }

            if (player == null)
            {
                return false;
            }

            var target = player.GetComponent<Monster.MonsterTarget>();
            if (target != null && !target.IsAlive)
            {
                return false;
            }

            Vector3 offset = player.transform.position - transform.position;
            return new Vector2(offset.x, offset.z).sqrMagnitude <= distance * distance
                && Mathf.Abs(offset.y) <= height;
        }
    }
}
