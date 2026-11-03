using FactoryEscape.Audio;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 정보 교환형 미션의 공통 부모. 정보 단말기(InfoTerminal)를 다른 층에 세우고, 정보를 주기적으로 바꾸고,
    // 바뀔 때 실행 쪽에 딸깍·램프를 주고, 오입력이면 경보 소음과 잠김을 건다.
    // 상속한 미션은 InfoText(단말기에 보일 정보)와 ChangeInfo(서버에서 새 정보 고르기)만 구현하고,
    // 조작 판정에서 성공이면 Complete(), 실패면 Fail()을 부른다.
    public abstract class InfoExchangeMission : Mission, IInfoSource
    {
        protected const float UseDistance = 3f;
        protected const float UseHeight = 2f;

        private const float ChangeBlinkSeconds = 1.2f;

        private static readonly Color _idleColor = new Color(0.25f, 0.2f, 0.1f);
        private static readonly Color _changedColor = new Color(1f, 0.75f, 0.2f);
        private static readonly Color _lockedColor = new Color(1f, 0.1f, 0.05f);
        private static readonly Color _doneColor = new Color(0.1f, 1f, 0.2f);

        [SerializeField]
        private NetworkObject _terminalPrefab;

        [SerializeField]
        private Renderer _lamp;

        [SerializeField]
        private AudioSource _speaker;

        // 다음에 정보가 바뀌는 서버 시각과 이번 주기 길이. 단말기의 남은 시간 막대가 읽는다.
        private readonly NetworkVariable<double> _nextChange = new NetworkVariable<double>();
        private readonly NetworkVariable<float> _period = new NetworkVariable<float>();
        private readonly NetworkVariable<double> _lockedUntil = new NetworkVariable<double>();

        // 정보가 바뀔 때마다 1씩 오른다. 실행 쪽 알림(딸깍·램프)에 쓴다. 0은 아직 정보가 없다는 뜻이다.
        private readonly NetworkVariable<int> _infoVersion = new NetworkVariable<int>();

        private MaterialPropertyBlock _lampBlock;
        private float _changedAt = float.NegativeInfinity;
        private Vector3 _terminalPosition;

        public abstract string InfoText { get; }
        public double NextChange => _nextChange.Value;
        public float Period => _period.Value;
        public bool IsLocked => ServerNow < _lockedUntil.Value;

        public override int ExtraSpotCount => 1;

        protected double ServerNow => NetworkManager.ServerTime.Time;

        // 정보 단말기는 다른 층에만 둔다.
        public override bool AcceptsExtraSpot(Vector3 main, Vector3 candidate)
        {
            var director = MissionDirector.Instance;
            return director.FloorOf(main) != director.FloorOf(candidate);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _lampBlock = new MaterialPropertyBlock();
            _infoVersion.OnValueChanged += OnInfoChanged;
            if (!IsServer)
            {
                return;
            }

            if (_terminalPrefab == null || ExtraSpots.Count == 0)
            {
                // 정보를 볼 단말기가 없으면 풀 수 없으므로 탈출을 막지 않게 바로 완료로 친다.
                Debug.LogError(
                    $"[{GetType().Name}] {name}: 정보 단말기 프리팹 또는 자리가 없어 완료로 처리합니다."
                );
                Complete();
                return;
            }

            var spot = ExtraSpots[0];
            _terminalPosition = spot.position;
            var terminal = Instantiate(_terminalPrefab, spot.position, spot.rotation);
            terminal.Spawn(destroyWithScene: true);
            terminal.GetComponent<InfoTerminal>().Bind(this);
            PairedDeviceFloorLabel.BindPair(this, terminal.GetComponent<InfoTerminal>());

            // 첫 정보는 다음 프레임에 정한다. 같은 프레임에 스폰되는 전화부스가 있어야 2인 이상 주기가 맞다.
            _nextChange.Value = 0d;
        }

        public override void OnNetworkDespawn()
        {
            _infoVersion.OnValueChanged -= OnInfoChanged;
            base.OnNetworkDespawn();
        }

        // 서버에서 새 정보를 고른다. 이전 정보와 충분히 달라야 한다.
        protected abstract void ChangeInfo();

        // 상속한 미션의 매 프레임 처리. 서버·클라이언트 모두에서 불린다.
        protected virtual void OnUpdate() { }

        // 공통 조작 가능 조건. 상속한 미션이 작업자 점유 같은 조건을 더한다.
        protected bool CanUseBase(FirstPersonPlayerController player)
        {
            return IsSpawned && !IsCompleted && !IsLocked && player != null && !player.IsDead;
        }

        // 서버에서 부른다. 경보 소음과 잠김을 건다.
        protected void Fail()
        {
            if (!IsServer)
            {
                return;
            }

            _lockedUntil.Value = ServerNow + MissionDirector.Instance.Settings.InfoFailLockSeconds;
            NoiseEvents.Emit(NoiseType.Alarm, transform.position, Floor);
            PlayAlarmRpc();
            ReportFailed();
        }

        // 오입력 경보가 울릴 때 모든 피어에서 발생한다. 안내 방송이 받는다.
        public static event System.Action WrongInputAlarmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            WrongInputAlarmed = null;
        }

        [Rpc(SendTo.Everyone)]
        private void PlayAlarmRpc()
        {
            WrongInputAlarmed?.Invoke();
            // 보안 코드·밸브도 이 부모를 쓰므로 오입력 경보는 세 미션이 같은 소리를 낸다.
            AudioClip alarm = MissionDirector.Instance.Settings.WrongInputAlarm;
            _speaker.PlayOneShot(alarm != null ? alarm : MissionTones.Alarm);
        }

        private void Update()
        {
            if (IsServer && !IsCompleted && ServerNow >= _nextChange.Value)
            {
                ChangeInfo();
                _period.Value = InfoExchange.Period(
                    _terminalPosition,
                    transform.position,
                    AlivePlayerCount()
                );
                _nextChange.Value = ServerNow + _period.Value;
                _infoVersion.Value++;
            }

            OnUpdate();
            UpdateLamp();
        }

        // 주기마다 다시 센다. 죽은 사람은 정보를 전해 줄 수 없으므로 살아 남은 인원 기준으로 시간을 준다.
        private int AlivePlayerCount()
        {
            int alive = 0;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                if (
                    client.PlayerObject != null
                    && client.PlayerObject.TryGetComponent<PlayerHealth>(out var health)
                    && !health.IsDead
                )
                {
                    alive++;
                }
            }

            return Mathf.Max(alive, 1);
        }

        private void OnInfoChanged(int previous, int current)
        {
            // 처음 정해질 때는 알리지 않는다.
            if (previous == 0)
            {
                return;
            }

            _changedAt = Time.time;
            _speaker.PlayOneShot(MissionTones.Click);
        }

        private void UpdateLamp()
        {
            Color lamp = _idleColor;
            if (IsCompleted)
            {
                lamp = _doneColor;
            }
            else if (IsLocked)
            {
                lamp = Mathf.Repeat(Time.time, 0.5f) < 0.25f ? _lockedColor : _idleColor;
            }
            else if (Time.time - _changedAt < ChangeBlinkSeconds)
            {
                lamp = Mathf.Repeat(Time.time, 0.3f) < 0.15f ? _changedColor : _idleColor;
            }

            _lamp.GetPropertyBlock(_lampBlock);
            _lampBlock.SetColor("_BaseColor", lamp);
            _lampBlock.SetColor("_EmissionColor", lamp);
            _lamp.SetPropertyBlock(_lampBlock);
        }
    }

    // 정보 단말기가 읽는 값. InfoExchangeMission이 구현한다.
    public interface IInfoSource
    {
        string InfoText { get; }
        double NextChange { get; }
        float Period { get; }
        bool IsCompleted { get; }
    }
}
