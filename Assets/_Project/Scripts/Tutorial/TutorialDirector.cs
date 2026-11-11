using System;
using System.Collections;
using FactoryEscape.Escape;
using FactoryEscape.Items;
using FactoryEscape.Missions;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.SmartFormat.PersistentVariables;

namespace FactoryEscape.Tutorial
{
    // 혼자 하는 튜토리얼의 진행 순서. 구간마다 할 일을 끝내야 다음 문이 열린다.
    // 기본 조작 → 배전반 미션 → 다른 미션 자유 체험 → 재세동기 소생 → 괴물 추격(문이 닫혀 막아 줌) → 탈출 엘리베이터 → 시작화면.
    // 튜토리얼은 이 PC 혼자 호스트이므로 판정을 모두 여기서 로컬로 한다.
    public sealed class TutorialDirector : MonoBehaviour
    {
        [Serializable]
        private struct ShowcaseItem
        {
            public Transform Spot;

            // Frontend 테이블의 설명 문구 키.
            public string Entry;
        }

        private const string Table = "Frontend";

        [SerializeField]
        private TMP_Text _caption;

        // 안내가 없을 때는 자막 배경도 숨긴다.
        [SerializeField]
        private GameObject _captionPanel;

        [Header("Doors")]
        [SerializeField]
        private ElevatorDoor _controlsDoor;

        [SerializeField]
        private ElevatorDoor _missionDoor;

        // 쓰러진 동료를 살려야 열리는 문. 지나가면 추격이 시작된다.
        [SerializeField]
        private ElevatorDoor _reviveDoor;

        [SerializeField]
        private ElevatorDoor _safeDoor;

        [SerializeField]
        private ElevatorDoor _elevatorDoor;

        [Header("Chase")]
        [SerializeField]
        private Transform _ventTrigger;

        [SerializeField]
        private AudioSource _ventAudio;

        [SerializeField]
        private AudioClip _ventCrawl;

        [SerializeField]
        private AudioClip _ventOpen;

        [SerializeField]
        private TutorialChaser _chaser;

        // 괴물이 멈출 문 앞 자리. forward가 복도 진행 방향이다.
        [SerializeField]
        private Transform _chaserStop;

        [SerializeField]
        private Transform _safeDoorPassed;

        [SerializeField]
        private Transform _elevatorInside;

        [SerializeField]
        private TutorialElevatorButton _closeButton;

        [Header("Showcase")]
        [SerializeField]
        private TutorialMissionPractice _practice;

        [SerializeField]
        private ShowcaseItem[] _showcase = Array.Empty<ShowcaseItem>();

        [Header("Revive")]
        // 이 표식을 넘으면 미션 체험이 끝나고 재세동기 소생 연습이 시작된다.
        [SerializeField]
        private Transform _reviveArea;

        [SerializeField]
        private TutorialCorpse _corpse;

        [SerializeField]
        private float _showcaseRange = 2.5f;

        [Header("PDA")]
        [SerializeField]
        private Rect _mapArea = new(-2f, -2f, 4f, 80f);

        [SerializeField]
        private float _moveDistance = 2.5f;

        [SerializeField]
        private float _sprintSeconds = 0.3f;

        [SerializeField]
        private float _crouchWalkSeconds = 1f;

        // 환풍구에서 기어 다니는 소리를 들려주는 시간. 그 뒤 괴물이 뒤쪽에 나타난다.
        [SerializeField]
        private float _ventSeconds = 2.5f;

        // 괴물과 눈이 마주친 뒤 달려오기까지 뜸 들이는 시간.
        [SerializeField]
        private float _staredSeconds = 0.8f;

        // 안전문이 닫힌 뒤 괴물 정보를 읽을 시간. 그 뒤 엘리베이터 문이 열린다.
        [SerializeField]
        private float _monsterInfoSeconds = 6f;

        [SerializeField]
        private float _endDelay = 1.5f;

        private LocalizedString _shown;
        private (StringVariable Variable, Func<KeyCode> Key)[] _shownKeys = Array.Empty<(
            StringVariable,
            Func<KeyCode>
        )>();
        private FirstPersonPlayerController _player;
        private Camera _view;

        private void Awake()
        {
            var map = FindFirstObjectByType<PdaMapSource>(FindObjectsInactive.Include);
            if (map != null)
            {
                map.UsePreview(
                    new[]
                    {
                        new PdaRoom
                        {
                            Id = "tutorial",
                            Floor = 0,
                            Area = _mapArea,
                            Explored = true,
                            Shared = true,
                        },
                    },
                    Array.Empty<PdaDoor>()
                );
            }

            SetCaption("");
        }

        private void OnEnable()
        {
            GameSettings.Changed += RefreshKeys;
        }

        private void OnDisable()
        {
            GameSettings.Changed -= RefreshKeys;
            Hide();
        }

        // 메뉴로 나가거나 플레이를 멈추면 플레이어가 먼저 사라진다. 그 뒤로 진행 코루틴이 플레이어를 읽지 않게 멈춘다.
        private void Update()
        {
            if (_view != null || _player is null)
            {
                return;
            }

            StopAllCoroutines();
            Hide();
            enabled = false;
        }

        private IEnumerator Start()
        {
            // 문은 Awake에서 열린 자리를 기억하므로 모든 Awake가 끝난 뒤에 닫는다.
            _controlsDoor.CloseImmediately();
            _missionDoor.CloseImmediately();
            _reviveDoor.CloseImmediately();
            _elevatorDoor.CloseImmediately();
            yield return new WaitUntil(FindLocalPlayer);
            yield return new WaitUntil(() =>
                MissionDirector.Instance != null && MissionDirector.Instance.MissionsPlaced
            );
            _practice.Spawn();

            // 시작 자리가 어두워서 손전등부터 켜게 한다.
            Show(
                "tutorialFlashlight",
                ("key", () => GameSettings.GetKey(GameKeyAction.FlashlightToggle))
            );
            yield return new WaitUntil(() =>
                Flashlights.Instance != null
                && Flashlights.Instance.IsOn(NetworkManager.Singleton.LocalClientId)
            );

            Show(
                "tutorialMove",
                ("forward", () => GameSettings.GetKey(GameControlAction.MoveForward)),
                ("left", () => GameSettings.GetKey(GameControlAction.MoveLeft)),
                ("back", () => GameSettings.GetKey(GameControlAction.MoveBackward)),
                ("right", () => GameSettings.GetKey(GameControlAction.MoveRight))
            );
            Vector3 start = _player.transform.position;
            yield return new WaitUntil(() =>
                Vector3.ProjectOnPlane(_player.transform.position - start, Vector3.up).magnitude
                > _moveDistance
            );

            var pda = FindFirstObjectByType<PdaController>(FindObjectsInactive.Include);
            if (pda != null)
            {
                Show("tutorialMap", ("key", () => GameSettings.GetKey(GameKeyAction.PdaToggle)));
                yield return new WaitUntil(() => pda.IsOpen);
                yield return new WaitUntil(() => !pda.IsOpen);
            }

            Show("tutorialSprint", ("key", () => GameSettings.GetKey(GameControlAction.Sprint)));
            yield return HoldWhile(() => _player.IsSprinting && _player.IsMoving, _sprintSeconds);

            Show("tutorialCrouch", ("key", () => GameSettings.GetKey(GameControlAction.Crouch)));
            yield return HoldWhile(
                () => _player.IsCrouching && _player.IsMoving,
                _crouchWalkSeconds
            );

            _controlsDoor.Open();
            yield return SwitchboardLesson();

            _missionDoor.Open();
            yield return ShowcaseLesson();
            yield return ReviveLesson();

            _reviveDoor.Open();
            Show("tutorialReviveDone");
            yield return new WaitUntil(() => Passed(_ventTrigger));
            yield return ChaseLesson();
            yield return ElevatorLesson();
            _ = NetworkSession.LeaveGame();
        }

        // 게임에서는 닫기 버튼으로 출발한다. 혼자지만 팀원을 두고 갈지 기다릴지 고르는 순간임을 알려 준다.
        private IEnumerator ElevatorLesson()
        {
            _elevatorDoor.Open();
            Show("tutorialElevator");
            yield return new WaitUntil(() => Passed(_elevatorInside));

            Show(
                "tutorialElevatorClose",
                ("key", () => GameSettings.GetKey(GameControlAction.Interact))
            );
            while (!_closeButton.Pressed)
            {
                _closeButton.Available = Passed(_elevatorInside);
                yield return null;
            }

            Hide();
            SetCaption("");
            _elevatorDoor.Close();
            yield return new WaitForSeconds(_endDelay);
        }

        private IEnumerator SwitchboardLesson()
        {
            yield return new WaitUntil(() => SwitchboardNote.All.Count > 0);
            var note = SwitchboardNote.All[0];
            var panel = FindFirstObjectByType<SwitchboardPanel>();
            TelephoneBooth phone = null;
            foreach (var booth in TelephoneBooth.All)
            {
                if (note.BelongsTo(booth))
                {
                    phone = booth;
                }
            }

            Show("tutorialNote", ("key", () => GameSettings.GetKey(GameControlAction.Interact)));
            yield return new WaitUntil(() => note.Collected);

            if (phone != null)
            {
                ulong me = NetworkManager.Singleton.LocalClientId;
                Func<KeyCode> interact = () => GameSettings.GetKey(GameControlAction.Interact);

                // 수화기를 들고 옆 부스에 전화를 걸어 볼 때까지 안내한다. 중간에 내려놓으면 다시 들게 한다.
                while (!Called(phone) && !panel.Repaired)
                {
                    if (phone.Holder != me)
                    {
                        Show("tutorialPhone", ("key", interact));
                        yield return new WaitUntil(() => phone.Holder == me || panel.Repaired);
                        continue;
                    }

                    Show("tutorialCall");
                    yield return new WaitUntil(() =>
                        Called(phone) || phone.Holder != me || panel.Repaired
                    );
                }

                if (!panel.Repaired)
                {
                    Show("tutorialMemo", ("key", interact));
                    yield return new WaitUntil(() => phone.Holder != me || panel.Repaired);
                }
            }

            Show("tutorialWire", ("key", () => GameSettings.GetKey(GameControlAction.Interact)));
            yield return new WaitUntil(() => panel.Repaired);
        }

        private static bool Called(TelephoneBooth phone)
        {
            return phone.State == BoothState.Dialing
                || phone.State == BoothState.Busy
                || phone.State == BoothState.InCall;
        }

        // 실제로 해 볼 수 있는 다른 미션 사이를 지나간다. 가까이 간 미션의 설명을 보여 주고, 하지 않아도 지나갈 수 있다.
        private IEnumerator ShowcaseLesson()
        {
            string shown = null;
            while (!Passed(_reviveArea))
            {
                string entry = "tutorialShowcase";
                float nearest = _showcaseRange;
                foreach (var item in _showcase)
                {
                    float distance = Vector3.Distance(
                        _player.transform.position,
                        item.Spot.position
                    );
                    if (distance < nearest)
                    {
                        nearest = distance;
                        entry = item.Entry;
                    }
                }

                if (entry != shown)
                {
                    Show(entry);
                    shown = entry;
                }

                yield return null;
            }
        }

        // 배터리 4개를 주워 충전기에 넣고, 받은 재세동기를 골라 쓰러진 동료를 살릴 때까지 지금 할 일을 안내한다.
        private IEnumerator ReviveLesson()
        {
            Func<KeyCode> interact = () => GameSettings.GetKey(GameControlAction.Interact);
            string shown = null;
            while (!_corpse.Revived)
            {
                string entry = ReviveStep();
                if (entry != shown)
                {
                    Show(entry, ("key", interact));
                    shown = entry;
                }

                yield return null;
            }
        }

        private static string ReviveStep()
        {
            if (Holds(ItemKind.Defibrillator))
            {
                return Selected(ItemKind.Defibrillator)
                    ? "tutorialRevive"
                    : "tutorialSelectDefibrillator";
            }

            return Holds(ItemKind.Battery) ? "tutorialStation" : "tutorialBatteries";
        }

        private static bool Holds(ItemKind kind)
        {
            for (int slot = 0; slot < Inventories.SlotCount; slot++)
            {
                if (InSlot(slot, kind))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Selected(ItemKind kind)
        {
            return InSlot(HotbarView.SelectedSlot, kind);
        }

        private static bool InSlot(int slot, ItemKind kind)
        {
            return Inventories.Instance.TryGetSlot(
                    NetworkManager.Singleton.LocalClientId,
                    slot,
                    out var held
                )
                && held == kind;
        }

        private IEnumerator ChaseLesson()
        {
            _ventAudio.clip = _ventCrawl;
            _ventAudio.loop = true;
            _ventAudio.Play();
            Show("tutorialVent");
            yield return new WaitForSeconds(_ventSeconds);

            // 괴물은 뒤쪽 멀리 나타나 서 있다가, 플레이어가 돌아봐 눈이 마주쳐야 달려온다.
            _ventAudio.Stop();
            _ventAudio.loop = false;
            _ventAudio.PlayOneShot(_ventOpen);
            _chaser.Appear(_player.transform);
            yield return new WaitUntil(SeesChaser);
            yield return new WaitForSeconds(_staredSeconds);
            _chaser.Chase(_chaserStop);

            Show("tutorialRun", ("key", () => GameSettings.GetKey(GameControlAction.Sprint)));
            yield return new WaitUntil(() => Passed(_safeDoorPassed));
            _safeDoor.Close();
            yield return new WaitUntil(() => _safeDoor.IsClosed);

            // 문이 막아 준 사이에 괴물이 무엇에 반응하는지 알려 준 뒤 엘리베이터를 연다.
            Show("tutorialMonsterInfo");
            yield return new WaitForSeconds(_monsterInfoSeconds);
        }

        private bool SeesChaser()
        {
            Vector3 toChaser =
                _chaser.transform.position + Vector3.up * 1.5f - _view.transform.position;
            return Vector3.Dot(_view.transform.forward, toChaser.normalized) > 0.85f;
        }

        // 표식의 forward 방향으로 표식을 넘어섰는지.
        private bool Passed(Transform mark)
        {
            return Vector3.Dot(_player.transform.position - mark.position, mark.forward) > 0f;
        }

        private IEnumerator HoldWhile(Func<bool> condition, float seconds)
        {
            float held = 0f;
            while (held < seconds)
            {
                held = condition() ? held + Time.deltaTime : held;
                yield return null;
            }
        }

        private bool FindLocalPlayer()
        {
            var network = NetworkManager.Singleton;
            var playerObject = network != null ? network.LocalClient?.PlayerObject : null;
            if (playerObject == null)
            {
                return false;
            }

            _player = playerObject.GetComponent<FirstPersonPlayerController>();
            _view = playerObject.GetComponentInChildren<Camera>(true);
            return _player != null && _view != null;
        }

        // 안내 문구의 {키 이름}은 실제 키 설정으로 채우고, 설정이 바뀌면 다시 채운다.
        private void Show(string entry, params (string Name, Func<KeyCode> Key)[] keys)
        {
            Hide();
            _shown = new LocalizedString(Table, entry);
            _shownKeys = new (StringVariable, Func<KeyCode>)[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                var variable = new StringVariable { Value = GameSettings.FormatKey(keys[i].Key()) };
                _shown.Add(keys[i].Name, variable);
                _shownKeys[i] = (variable, keys[i].Key);
            }

            _shown.StringChanged += SetCaption;
        }

        private void Hide()
        {
            if (_shown != null)
            {
                _shown.StringChanged -= SetCaption;
                _shown = null;
            }
        }

        private void RefreshKeys()
        {
            foreach (var (variable, key) in _shownKeys)
            {
                variable.Value = GameSettings.FormatKey(key());
            }
        }

        private void SetCaption(string value)
        {
            _caption.text = value;
            _captionPanel.SetActive(!string.IsNullOrEmpty(value));
        }
    }
}
