using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FactoryEscape.Escape;
using FactoryEscape.Monster;
using FactoryEscape.Player;
using FactoryEscape.Telemetry;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Networking
{
    // 게임 씬에 하나 둔다. 엘리베이터는 시드로 각자 만든 맵 안에 있어서 직접 네트워크 오브젝트가 될 수 없으므로,
    // 버튼 요청을 서버가 받아 허락한 것만 모든 피어에서 같은 순서로 실행시킨다.
    // 플레이어 위치는 소유자가 정하므로 탑승자 순간 이동도 각 피어가 자기 플레이어에게 직접 한다.
    public class ElevatorSync : NetworkBehaviour
    {
        // 닫기 버튼 뒤 출발까지(문 닫힘 약 1초 + 열기로 취소할 여유)와 결과 표시 시간.
        private const float DepartureDelaySeconds = 3f;
        private const float ResultSeconds = 7f;

        // 층·호출 버튼을 누를 수 있는 거리. 칸 중심에서 가장 먼 버튼이 4 m, 상호작용 거리 2.75 m에 여유를 더했다.
        private const float ButtonReach = 8f;

        // 전원이 죽은 뒤 사망 시점 연출(2초)을 보고 결과로 넘어가기까지.
        private const float AllDeadDelaySeconds = 3f;

        private Coroutine _departure;
        private bool _roundEnding;
        private bool _awaitingNextRound;
        private float _nextAllDeadCheck;

        [SerializeField]
        private EscapeResultScreen _resultScreenPrefab;

        private EscapeResultScreen _resultScreen;
        private readonly NetworkVariable<double> _departureAt = new NetworkVariable<double>();

        public double DepartureAt => _departureAt.Value;

        // 서버에서 판 결과가 정해질 때 한 번 발생한다. 탈출한 클라이언트 ID와 엘리베이터 출발 여부. 매치 로그가 받는다.
        public event System.Action<ulong[], bool> ResultsShown;

        // 모든 피어에서 결과 화면을 띄울 때 발생한다. 성공(1명 이상 탈출) 여부. 안내 방송이 받는다.
        public event System.Action<bool> ResultsDisplayed;

        // 서버에서 허락한 엘리베이터 요청마다 발생한다. 종류("floor" 층 이동, "depart" 출발, "cancel" 출발 취소),
        // 요청한 clientId, 층(출발·취소는 -1). 매치 로그가 받는다.
        public event System.Action<string, ulong, int> RequestAccepted;

        public static ElevatorSync Instance { get; private set; }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            _resultScreen = Instantiate(_resultScreenPrefab);
            _resultScreen.Initialize(this);
        }

        public override void OnNetworkDespawn()
        {
            StopAllCoroutines();
            if (_resultScreen != null)
            {
                Destroy(_resultScreen.gameObject);
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Request(ElevatorShaft shaft, int floor)
        {
            RequestFloorRpc(IndexOf(shaft), floor);
        }

        [Rpc(SendTo.Server)]
        private void RequestFloorRpc(int shaftIndex, int floor, RpcParams rpcParams = default)
        {
            if (
                !NetworkManager.ConnectedClients.TryGetValue(
                    rpcParams.Receive.SenderClientId,
                    out var client
                )
                || client.PlayerObject == null
            )
            {
                return;
            }

            var target = client.PlayerObject.GetComponent<MonsterTarget>();
            if (target != null && !target.IsAlive)
            {
                return;
            }

            var shaft = ShaftAt(shaftIndex);
            if (
                shaft == null
                || shaft.IsMoving
                || !shaft.IsNear(client.PlayerObject.transform.position, ButtonReach)
            )
            {
                return;
            }

            RequestAccepted?.Invoke("floor", rpcParams.Receive.SenderClientId, floor);
            RunFloorRpc(shaftIndex, floor);
        }

        // 괴물이 문 닫힌 칸에 갇히면 서버의 MonsterBrain이 부른다(S15P31E107-600). 칸 안 버튼을 누른 것처럼
        // 그 층으로 엘리베이터를 불러 문을 연다. 사람 요청과 달리 요청자 거리·생존 검사가 없다.
        public void RequestFloorForMonster(ElevatorShaft shaft, int floor)
        {
            if (IsServer)
            {
                RunFloorRpc(IndexOf(shaft), floor);
            }
        }

        [Rpc(SendTo.Everyone)]
        private void RunFloorRpc(int shaftIndex, int floor)
        {
            var shaft = ShaftAt(shaftIndex);
            if (shaft != null)
            {
                shaft.Run(floor);
            }
        }

        // 시작 엘리베이터는 맵에 하나뿐이다. 전원이 나갔는지는 서버만 판단하고, 문은 모든 피어에서 함께 닫는다.
        public void CloseEntryDoor()
        {
            if (IsServer)
            {
                CloseEntryDoorRpc();
            }
        }

        [Rpc(SendTo.Everyone)]
        private void CloseEntryDoorRpc()
        {
            var entry = FindAnyObjectByType<ElevatorEntrySequence>();
            if (entry != null)
            {
                entry.CloseForGood();
            }
        }

        // 탈출 목표를 채우면 MissionDirector(서버)가 부른다. 닫혀 있던 시작 엘리베이터 문을 모든 피어에서 다시 연다.
        public void ReopenEntryDoor()
        {
            if (IsServer)
            {
                ReopenEntryDoorRpc();
            }
        }

        [Rpc(SendTo.Everyone)]
        private void ReopenEntryDoorRpc()
        {
            var entry = FindAnyObjectByType<ElevatorEntrySequence>();
            if (entry != null)
            {
                entry.Reopen();
            }
        }

        // 시작 엘리베이터 안 닫기 버튼. 안에 있는 산 사람만 누를 수 있고, 문이 닫힌 뒤 잠시 기다렸다 출발한다.
        public void RequestDeparture()
        {
            RequestDepartureRpc();
        }

        // 출발 대기 중 열기 버튼. 닫힘을 취소하고 문을 다시 연다.
        public void RequestCancelDeparture()
        {
            RequestCancelDepartureRpc();
        }

        [Rpc(SendTo.Server)]
        private void RequestDepartureRpc(RpcParams rpcParams = default)
        {
            var entry = FindAnyObjectByType<ElevatorEntrySequence>();
            if (
                _roundEnding
                || entry == null
                || !entry.CanDepart
                || !IsAliveInside(entry, rpcParams.Receive.SenderClientId)
            )
            {
                return;
            }

            _departureAt.Value = NetworkManager.ServerTime.Time + DepartureDelaySeconds;
            RequestAccepted?.Invoke("depart", rpcParams.Receive.SenderClientId, -1);
            BeginDepartureRpc();
            _departure = StartCoroutine(Departure(entry));
        }

        [Rpc(SendTo.Server)]
        private void RequestCancelDepartureRpc(RpcParams rpcParams = default)
        {
            var entry = FindAnyObjectByType<ElevatorEntrySequence>();
            if (
                _roundEnding
                || entry == null
                || !entry.IsDeparting
                || _departure == null
                || !IsAliveInside(entry, rpcParams.Receive.SenderClientId)
            )
            {
                return;
            }

            StopCoroutine(_departure);
            _departure = null;
            _departureAt.Value = 0d;
            RequestAccepted?.Invoke("cancel", rpcParams.Receive.SenderClientId, -1);
            CancelDepartureRpc();
        }

        [Rpc(SendTo.Everyone)]
        private void BeginDepartureRpc()
        {
            var entry = FindAnyObjectByType<ElevatorEntrySequence>();
            if (entry != null)
            {
                entry.BeginDeparture();
            }
        }

        [Rpc(SendTo.Everyone)]
        private void CancelDepartureRpc()
        {
            var entry = FindAnyObjectByType<ElevatorEntrySequence>();
            if (entry != null)
            {
                entry.CancelDeparture();
            }
        }

        // 대기가 끝나고 문이 완전히 닫힌 순간 칸 안에 살아 있던 사람만 탈출로 친다.
        private IEnumerator Departure(ElevatorEntrySequence entry)
        {
            yield return new WaitForSeconds(DepartureDelaySeconds);
            while (!entry.IsDoorClosed)
            {
                yield return null;
            }

            _departure = null;
            if (_roundEnding)
            {
                yield break;
            }

            _roundEnding = true;

            var escaped = new List<ulong>();
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                if (IsAliveInside(entry, client.ClientId))
                {
                    escaped.Add(client.ClientId);
                }
            }

            if (escaped.Count > 0)
            {
                ShowResults(escaped.ToArray(), true);
                yield break;
            }

            ShowResults(System.Array.Empty<ulong>(), true);
            yield return new WaitForSeconds(ResultSeconds);
            NetworkManager.SceneManager.LoadScene(
                NetworkSession.LobbySceneName,
                UnityEngine.SceneManagement.LoadSceneMode.Single
            );
        }

        private void ShowResults(ulong[] escaped, bool departed)
        {
            // 이어하기 상태를 정리하기 전에 이 판이 속한 게임 ID를 잡아 둔다.
            string runId = RoundContinuation.RunId;
            int stage = RoundContinuation.CompletedRounds + 1;
            int elapsedSeconds = Mathf.RoundToInt(Time.timeSinceLevelLoad);
            _awaitingNextRound = escaped.Length > 0;
            if (_awaitingNextRound)
            {
                RoundContinuation.Capture(escaped);
            }
            else
            {
                RoundContinuation.Clear();
            }
            _departureAt.Value = 0d;
            var results = new List<RoundPlayerResult>();
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player == null)
                {
                    continue;
                }

                if (!PlayerSpawner.TryGetMember(client.ClientId, out var member))
                {
                    member = new LobbyMember { ClientId = client.ClientId, Seat = results.Count };
                }

                var outcome = EscapeResultScreen.Outcome.LeftBehind;
                if (System.Array.IndexOf(escaped, client.ClientId) >= 0)
                {
                    outcome = EscapeResultScreen.Outcome.Escaped;
                }
                else if (player.TryGetComponent<PlayerHealth>(out var health) && health.IsDead)
                {
                    outcome = EscapeResultScreen.Outcome.Dead;
                }

                var missions = Missions.MissionDirector.Instance;
                var stats = RoundStats.Of(client.ClientId);
                results.Add(
                    new RoundPlayerResult
                    {
                        Member = member,
                        Outcome = outcome,
                        MissionsDone =
                            missions != null ? missions.CompletionsBy(client.ClientId) : 0,
                        Hits = stats.Hits,
                        SurvivalSeconds = Mathf.RoundToInt(stats.AliveSeconds),
                        Distance = Mathf.RoundToInt(stats.Distance),
                        CallSeconds = Mathf.RoundToInt(stats.CallSeconds),
                        Mimicked = stats.Mimicked,
                        Chased = stats.Chased,
                        DiedInCall = stats.DiedInCall,
                        Revived = stats.Revived,
                        Revives = stats.Revives,
                        Deaths = stats.Deaths,
                    }
                );
            }

            results.Sort((first, second) => first.Member.Seat.CompareTo(second.Member.Seat));
            ResultsShown?.Invoke(escaped, departed);
            ShowResultsRpc(
                results.ToArray(),
                _awaitingNextRound ? 0d : NetworkManager.ServerTime.Time + ResultSeconds,
                departed,
                _awaitingNextRound,
                stage,
                elapsedSeconds,
                new FixedString64Bytes(System.Guid.NewGuid().ToString("N")),
                new FixedString64Bytes(runId)
            );
        }

        // matchId는 탈출 랭킹이 같은 판을 두 번 세지 않게 서버가 판마다 하나 만든다. runId는 단계가 이어지는 동안 같다.
        [Rpc(SendTo.Everyone)]
        private void ShowResultsRpc(
            RoundPlayerResult[] results,
            double returnAt,
            bool departed,
            bool succeeded,
            int stage,
            int elapsedSeconds,
            FixedString64Bytes matchId,
            FixedString64Bytes runId
        )
        {
            GameResultReporter.Send(results, matchId.ToString(), runId.ToString());
            if (departed)
            {
                var entry = FindAnyObjectByType<ElevatorEntrySequence>();
                if (entry != null)
                {
                    entry.Depart();
                }
            }

            _resultScreen.Show(results, returnAt, succeeded, stage, elapsedSeconds);
            ResultsDisplayed?.Invoke(succeeded);
        }

        public void RequestNextRound()
        {
            if (IsHost)
            {
                RequestNextRoundRpc();
            }
        }

        [Rpc(SendTo.Server)]
        private void RequestNextRoundRpc(RpcParams rpcParams = default)
        {
            if (
                !_roundEnding
                || !_awaitingNextRound
                || rpcParams.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId
            )
            {
                return;
            }

            _awaitingNextRound = false;
            NetworkManager.SceneManager.LoadScene(
                NetworkSession.GameSceneName,
                UnityEngine.SceneManagement.LoadSceneMode.Single
            );
        }

        // 전원이 죽으면 판을 끝낸다. 출발 대기 중이면 출발 쪽이 결과를 낸다.
        private void Update()
        {
            if (!IsServer || _roundEnding || _departure != null || Time.time < _nextAllDeadCheck)
            {
                return;
            }

            _nextAllDeadCheck = Time.time + 0.5f;
            if (AllPlayersDead())
            {
                _roundEnding = true;
                StartCoroutine(AllDead());
            }
        }

        private bool AllPlayersDead()
        {
            int players = 0;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                if (client.PlayerObject == null)
                {
                    continue;
                }

                players++;
                if (
                    !client.PlayerObject.TryGetComponent<PlayerHealth>(out var health)
                    || !health.IsDead
                )
                {
                    return false;
                }
            }

            return players > 0;
        }

        private IEnumerator AllDead()
        {
            yield return new WaitForSeconds(AllDeadDelaySeconds);
            ShowResults(System.Array.Empty<ulong>(), false);
            yield return new WaitForSeconds(ResultSeconds);
            NetworkManager.SceneManager.LoadScene(
                NetworkSession.LobbySceneName,
                UnityEngine.SceneManagement.LoadSceneMode.Single
            );
        }

        private bool IsAliveInside(ElevatorEntrySequence entry, ulong clientId)
        {
            if (
                !NetworkManager.ConnectedClients.TryGetValue(clientId, out var client)
                || client.PlayerObject == null
            )
            {
                return false;
            }

            var player = client.PlayerObject;
            bool dead = player.TryGetComponent<PlayerHealth>(out var health) && health.IsDead;
            return !dead && entry.IsInside(player.transform.position);
        }

        // 모든 피어가 같은 맵을 만들므로 위치 순서로 같은 엘리베이터를 가리킬 수 있다.
        private static ElevatorShaft[] Shafts()
        {
            return FindObjectsByType<ElevatorShaft>(FindObjectsSortMode.None)
                .OrderBy(shaft => Mathf.Round(shaft.transform.position.x))
                .ThenBy(shaft => Mathf.Round(shaft.transform.position.z))
                .ThenBy(shaft => Mathf.Round(shaft.transform.position.y))
                .ToArray();
        }

        private static int IndexOf(ElevatorShaft shaft)
        {
            return System.Array.IndexOf(Shafts(), shaft);
        }

        private static ElevatorShaft ShaftAt(int index)
        {
            var shafts = Shafts();
            return index >= 0 && index < shafts.Length ? shafts[index] : null;
        }
    }
}
