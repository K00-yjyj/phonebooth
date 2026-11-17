using System.Collections;
using System.Reflection;
using FactoryEscape.Escape;
using FactoryEscape.Items;
using FactoryEscape.Missions;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 1인칭으로 탈출하는 컷. 컷 카메라 없이 내 플레이어 카메라 화면을 그대로 쓴다.
    // 컷 시작에 입장 연출을 끝내고 배치된 미션을 실제 완료 경로(Mission.Complete)로 내 이름으로 끝내, 탈출이 열려
    // 문이 열린 시작 엘리베이터로 시작한다. Path를 따라 달려 들어가 문 쪽으로 돌아선 뒤 닫기 버튼과 같은 출발 요청을 보낸다.
    // 그 뒤는 게임 그대로 문이 닫히고 출발해 탈출 결과 화면(닉네임·탈출)이 뜬다. 호스트에서만 된다.
    public sealed class TrailerEscape : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        // 첫 점은 엘리베이터 밖 시작 자리, 마지막 점은 엘리베이터 안 탑승 범위 안이어야 한다.
        [SerializeField]
        private Transform[] _path;

        // 게임 질주(5m/s)보다 조금 느리게 둬서 화면이 덜 흔들린다.
        [SerializeField, Min(0.1f)]
        private float _speed = 4.5f;

        [SerializeField, Min(1f)]
        private float _turnDegreesPerSecond = 220f;

        // 엘리베이터 안에서 돌아서 바라볼 방향(월드 yaw, 도). 문 쪽을 본다.
        [SerializeField]
        private float _faceYaw;

        // 시선을 내리는 각도(도). 양수면 아래를 본다.
        [SerializeField]
        private float _pitch = 4f;

        [SerializeField]
        private bool _flashlight = true;

        // 결과 화면에 나올 내 닉네임. 트레일러 호스트는 로그인하지 않아 비우면 게임처럼 "플레이어 1"로 나온다.
        [SerializeField]
        private string _nickname;

        // 결과 화면에 내 아래로 덧붙일 팀원 줄. 실제 접속자가 아니라 화면에만 그린다(서버 기록·랭킹 전송 없음).
        [SerializeField]
        private Teammate[] _teammates = System.Array.Empty<Teammate>();

        // 열린 엘리베이터를 바라보고 서 있다가 달리기 시작할 때까지의 시간(초).
        [SerializeField, Min(0f)]
        private float _runDelay = 1f;

        // 돌아선 뒤 닫기 버튼을 누르기까지의 시간(초).
        [SerializeField, Min(0f)]
        private float _departDelay = 0.4f;

        [System.Serializable]
        private struct Teammate
        {
            public string Nickname;
            public EscapeResultScreen.Outcome Outcome;

            // 칭호(RoundTitles)를 고르는 기록. 미션 0개에 생존 시간 1위면 월급 루팡, 추격 1위면 최애의 아이다.
            // 사망이면 피격 2번으로 넣어 걸어 다니는 샌드백 후보가 된다.
            [Min(0)]
            public int MissionsDone;

            [Min(0)]
            public int SurvivalSeconds;

            [Min(0)]
            public int Chased;
        }

        // 가짜 팀원 줄의 ClientId. 실제 접속자 번호와 겹치지 않게 크게 둔다.
        private const ulong TeammateClientIdBase = 1000;

        private FirstPersonPlayerController _player;
        private ElevatorSync _elevator;

        private void OnEnable()
        {
            StartCoroutine(Run());
        }

        private void OnDisable()
        {
            FirstPersonPlayerController.InputBlocked = false;
            if (_elevator != null)
            {
                _elevator.ResultsDisplayed -= AddTeammates;
                _elevator = null;
            }
        }

        private IEnumerator Run()
        {
            var network = NetworkManager.Singleton;
            var playerObject = network != null ? network.LocalClient?.PlayerObject : null;
            if (playerObject == null || !network.IsServer || _path == null || _path.Length < 2)
            {
                Debug.LogError("[Trailer] 호스트 플레이어나 탈출 경로가 없습니다.");
                yield break;
            }

            _player = playerObject.GetComponent<FirstPersonPlayerController>();
            var body = _player.GetComponent<CharacterController>();
            body.enabled = false;
            _player.transform.SetPositionAndRotation(
                _path[0].position,
                Quaternion.Euler(0f, YawTo(_path[0].position, _path[1].position), 0f)
            );
            body.enabled = true;
            FirstPersonPlayerController.InputBlocked = true;
            SetPitch();

            if (_flashlight)
            {
                TurnOnFlashlight(network.LocalClientId);
            }

            // 입장 연출이 시작돼야(_played) 그 첫 프레임의 문 닫기가 끝나 있다. 그 뒤에 문을 열어 둬야 다시 닫히지 않는다.
            var entryType = typeof(ElevatorEntrySequence);
            var played = entryType.GetField("_played", Private);
            var director = MissionDirector.Instance;
            var entry = FindAnyObjectByType<ElevatorEntrySequence>();
            while (
                director == null
                || !director.MissionsPlaced
                || entry == null
                || !(bool)played.GetValue(entry)
            )
            {
                yield return null;
                director = MissionDirector.Instance;
                entry = FindAnyObjectByType<ElevatorEntrySequence>();
            }

            // 처음부터 탈출이 열려 문이 열려 있는 장면으로 시작한다. 입장 연출은 남은 대기·흔들림 시간을 0으로 줄여
            // 바로 끝내고(흔들림이 끝나며 칸 조명·위치를 되돌린다), 문은 열림 소리 없이 바로 연다.
            // 게임의 "다 나가서 닫힘" 표시(_closed)를 켜 두면 입장 연출이 끝나며 문을 다시 건드리지 않는다.
            foreach (
                var wait in new[]
                {
                    "_darkSeconds",
                    "_eyeOpenSeconds",
                    "_shakeSeconds",
                    "_doorDelay",
                }
            )
            {
                entryType.GetField(wait, Private).SetValue(entry, 0f);
            }

            entryType.GetField("_closed", Private).SetValue(entry, true);
            OpenImmediately((ElevatorDoor)entryType.GetField("_door", Private).GetValue(entry));
            CompleteMissions(network.LocalClientId, director);
            if (!director.GoalReached || !entry.CanDepart)
            {
                Debug.LogError("[Trailer] 미션을 모두 끝냈는데 탈출이 열리지 않았습니다.");
                yield break;
            }

            yield return new WaitForSeconds(_runDelay);
            for (int i = 1; i < _path.Length; i++)
            {
                yield return MoveTo(body, _path[i].position);
            }

            var face = Quaternion.Euler(0f, _faceYaw, 0f);
            while (Quaternion.Angle(_player.transform.rotation, face) > 0.5f)
            {
                _player.transform.rotation = Quaternion.RotateTowards(
                    _player.transform.rotation,
                    face,
                    _turnDegreesPerSecond * Time.deltaTime
                );
                yield return null;
            }

            yield return new WaitForSeconds(_departDelay);
            if (!entry.IsInside(_player.transform.position))
            {
                Debug.LogError("[Trailer] 탈출 경로 끝이 엘리베이터 탑승 범위 밖입니다.");
                yield break;
            }

            SetNickname(network.LocalClientId);
            _elevator = ElevatorSync.Instance;
            _elevator.ResultsDisplayed += AddTeammates;
            _elevator.RequestDeparture();
        }

        // 결과 화면이 실제 결과(나)로 열린 같은 프레임에 팀원 줄을 붙여 다시 그린다. 칭호도 이 목록으로 다시 고른다.
        private void AddTeammates(bool succeeded)
        {
            _elevator.ResultsDisplayed -= AddTeammates;
            if (_teammates.Length == 0)
            {
                return;
            }

            var screen = FindAnyObjectByType<EscapeResultScreen>();
            var resultsField = typeof(EscapeResultScreen).GetField("_results", Private);
            var mine = (RoundPlayerResult[])resultsField.GetValue(screen);
            var results = new RoundPlayerResult[mine.Length + _teammates.Length];
            mine.CopyTo(results, 0);
            for (int i = 0; i < _teammates.Length; i++)
            {
                var teammate = _teammates[i];
                bool dead = teammate.Outcome == EscapeResultScreen.Outcome.Dead;
                results[mine.Length + i] = new RoundPlayerResult
                {
                    Member = new LobbyMember
                    {
                        ClientId = TeammateClientIdBase + (ulong)i,
                        Nickname = teammate.Nickname,
                        Seat = mine.Length + i,
                    },
                    Outcome = teammate.Outcome,
                    MissionsDone = teammate.MissionsDone,
                    SurvivalSeconds = teammate.SurvivalSeconds,
                    Chased = teammate.Chased,
                    Hits = dead ? 2 : 0,
                    Deaths = dead ? 1 : 0,
                };
            }

            resultsField.SetValue(screen, results);
            typeof(EscapeResultScreen)
                .GetMethod("RefreshResults", Private)
                .Invoke(screen, new object[] { true });
        }

        // 결과 화면은 서버의 자리 목록(PlayerSpawner._seats)에서 이름을 읽는다. 내 자리의 닉네임만 바꾼다.
        private void SetNickname(ulong clientId)
        {
            var spawner = FindAnyObjectByType<PlayerSpawner>();
            if (string.IsNullOrEmpty(_nickname) || spawner == null)
            {
                return;
            }

            var seats =
                (NetworkList<LobbyMember>)
                    typeof(PlayerSpawner).GetField("_seats", Private).GetValue(spawner);
            for (int i = 0; i < seats.Count; i++)
            {
                if (seats[i].ClientId == clientId)
                {
                    var member = seats[i];
                    member.Nickname = _nickname;
                    seats[i] = member;
                    return;
                }
            }
        }

        private IEnumerator MoveTo(CharacterController body, Vector3 target)
        {
            while (true)
            {
                var flat = target - _player.transform.position;
                flat.y = 0f;
                if (flat.magnitude < 0.05f)
                {
                    yield break;
                }

                _player.transform.rotation = Quaternion.RotateTowards(
                    _player.transform.rotation,
                    Quaternion.LookRotation(flat),
                    _turnDegreesPerSecond * Time.deltaTime
                );
                body.Move(Vector3.ClampMagnitude(flat, _speed * Time.deltaTime));
                yield return null;
            }
        }

        // 게임에서 조작을 마친 것과 같게 내 이름을 조작자로 올리고 완료한다. 결과 화면 미션 수에 들어간다.
        // 탈출 목표만큼만 끝내 결과 화면 미션 수가 게임과 같은 범위에 머물게 한다.
        private static void CompleteMissions(ulong clientId, MissionDirector director)
        {
            var complete = typeof(Mission).GetMethod("Complete", Private);
            foreach (var mission in Mission.All)
            {
                if (director.GoalReached)
                {
                    return;
                }

                if (mission.IsCompleted)
                {
                    continue;
                }

                mission.Credit(clientId);
                complete.Invoke(mission, null);
            }
        }

        // ElevatorDoor.CloseImmediately의 반대. 목표를 먼저 열림으로 두면 이후 Open()이 열림 소리를 내지 않는다.
        private static void OpenImmediately(ElevatorDoor door)
        {
            var type = typeof(ElevatorDoor);
            type.GetField("_targetAmount", Private).SetValue(door, 1f);
            type.GetField("_openAmount", Private).SetValue(door, 1f);
            var left = (Transform)type.GetField("_leftPanel", Private).GetValue(door);
            var right = (Transform)type.GetField("_rightPanel", Private).GetValue(door);
            left.localPosition = (Vector3)
                type.GetField("_leftOpenPosition", Private).GetValue(door);
            right.localPosition = (Vector3)
                type.GetField("_rightOpenPosition", Private).GetValue(door);
        }

        // 입력이 막혀 있으면 게임이 시선을 다시 바꾸지 않으므로 한 번만 맞춘다.
        private void SetPitch()
        {
            var type = typeof(FirstPersonPlayerController);
            type.GetField("_pitch", Private).SetValue(_player, _pitch);
            _player.FlashlightAimTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        // 게임 손전등 켜기(서버 저장)와 같은 경로로 켠다. 배터리는 가득 채운다.
        private static void TurnOnFlashlight(ulong clientId)
        {
            var flashlights = Flashlights.Instance;
            if (flashlights == null || !flashlights.IsServer)
            {
                return;
            }

            typeof(Flashlights)
                .GetMethod("Store", Private)
                .Invoke(flashlights, new object[] { clientId, true, 1f });
        }

        private static float YawTo(Vector3 from, Vector3 to)
        {
            var flat = to - from;
            return Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        }
    }
}
