using FactoryEscape.Audio;
using FactoryEscape.Monster;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.Missions
{
    // 투명 미로 방(GlassMazeRoom_A) 전용 미션. 루트는 방 끝 계기판 자리에 방과 같은 방향으로 스폰된다.
    // 서버가 상하좌우로만 이어진 구불구불한 길을 골라 동기화하고, 밖의 안내판과 복도에서 보이는 바닥에만 그 길을 그린다.
    // 플레이어가 길 밖의 칸을 밟으면 알람이 울려 괴물을 부르고, 끝의 버튼을 누르면 완료다.
    public sealed class GlassMazeMission : Mission, IInteractable
    {
        public const int Columns = 6;
        public const int Rows = 11;
        public const float TileSize = 1.5f;

        private const float UseDistance = 3f;
        private const float UseHeight = 2f;

        // 칸 경계를 스치는 것은 봐준다. 꺾는 곳에서 모서리를 살짝 지나도 울리지 않게 한다.
        private const float EdgeGrace = 0.25f;

        // 난이도. 꺾는 줄은 옆으로 최소 이만큼 이동하고, 꺾은 뒤에는 곧게 나아가는 줄이 1~2개 온다.
        // 곧은 줄이 사이에 있어야 위아래 줄의 가로 구간이 붙어 넓은 안전 지대가 생기지 않는다.
        private const int MinTurnShift = 2;
        private const float ExtraStraightChance = 0.3f;

        // 관찰 복도(유리 서쪽 폭 3 m, 미로실과 같은 길이)를 타일 판 기준으로 적은 것. 방 배치가 바뀌면 함께 바꾼다.
        // 이 안에 있는 카메라만 바닥의 길을 본다. 미로실 안과 입구 홀에서는 모든 칸이 똑같이 보인다.
        private const float CorridorWidth = 3f;
        private const float CorridorStartZ = -1f;
        private const float CorridorEndZ = 19f;

        // TileGrid 원점 기준 GlassMazeRoom_A의 전체 영역과 출입문에 바로 붙는 복도 한 칸이다.
        // 방 회전은 TileGrid 변환이 흡수하므로 절차적 배치 방향과 관계없이 같은 범위를 쓴다.
        private const float RoomMinX = -3f;
        private const float RoomMaxX = 9f;
        private const float RoomMinZ = -5f;
        private const float RoomMaxZ = 19f;
        private const float AdjacentCorridorLength = 6f;
        private const float SameFloorMinY = -1f;
        private const float SameFloorMaxY = 3f;
        private const float RoomSirenVolume = 0.55f;
        private const float CorridorSirenVolume = 0.08f;

        private const float AlarmSeconds = 10f;
        private const float AlarmNoiseInterval = 2f;

        private static readonly Color _safeColor = new Color(0.1f, 1f, 0.3f);
        private static readonly Color _unsafeColor = new Color(0.08f, 0.08f, 0.08f);
        private static readonly Color _buttonIdle = new Color(1f, 0.6f, 0.1f);
        private static readonly Color _buttonDone = new Color(0.1f, 1f, 0.2f);
        private static readonly Color _buttonLocked = new Color(1f, 0.15f, 0.1f);

        // 타일 판의 남서쪽 모서리. 로컬 +X가 열, +Z가 줄(입구 → 버튼) 방향이다.
        [SerializeField]
        private Transform _tileGrid;

        // 안내판 칸. 줄 우선(row * Columns + column) 순서다.
        [SerializeField]
        private Renderer[] _boardCells;

        // 바닥 위 길 표시. 안내판과 같은 순서다.
        [SerializeField]
        private Renderer[] _floorCells;

        [SerializeField]
        private Renderer _buttonLamp;

        [SerializeField]
        private Light[] _alarmLights;

        [SerializeField]
        private AudioSource _siren;

        // 3비트씩: 첫 칸은 시작 열, 이후는 줄마다 그 줄을 떠나는 열(0~5)에 1을 더한 값. 0이면 아직 길이 없다.
        // 한 줄의 안전한 칸은 들어온 열부터 떠나는 열까지 가로로 이어진다.
        private readonly NetworkVariable<ulong> _path = new NetworkVariable<ulong>();
        private readonly NetworkVariable<bool> _alarming = new NetworkVariable<bool>();

        // 잘못된 발판을 밟은 사람(클라이언트 ID 비트). 미로 앞(첫 줄 앞)으로 돌아가야 풀린다.
        // 경보 중에는 아무도, 경보가 끝나도 이 사람은 버튼을 못 누른다. 뚫고 가서 기다리기를 막는다(S15P31E107-503).
        private readonly NetworkVariable<ulong> _tainted = new NetworkVariable<ulong>();

        private MaterialPropertyBlock _block;
        private AudioListener _listener;
        private float _alarmUntil;
        private float _nextNoise;

        public bool IsAlarming => _alarming.Value;

        public bool IsTainted(ulong clientId)
        {
            return clientId < 64 && (_tainted.Value & (1UL << (int)clientId)) != 0;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _block = new MaterialPropertyBlock();
            BindSiren();
            if (IsServer)
            {
                _path.Value = CreatePath();
            }

            _path.OnValueChanged += OnPathChanged;
            RenderPipelineManager.beginCameraRendering += ShowFloorPathFor;
            DrawBoard();
        }

        public override void OnNetworkDespawn()
        {
            _path.OnValueChanged -= OnPathChanged;
            RenderPipelineManager.beginCameraRendering -= ShowFloorPathFor;
            base.OnNetworkDespawn();
        }

        public InteractionInstruction Instruction => new("interactionGlassMazeButton");

        public bool CanInteract(FirstPersonPlayerController player)
        {
            return IsSpawned
                && !IsCompleted
                && !IsAlarming
                && player != null
                && !player.IsDead
                && !IsTainted(player.OwnerClientId);
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (player == null || player.IsDead || IsCompleted)
            {
                return;
            }

            PressButtonRpc();
        }

        public bool IsSafe(int row, int column)
        {
            int enter = PathColumn(row);
            int exit = PathColumn(row + 1);
            return column >= Mathf.Min(enter, exit) && column <= Mathf.Max(enter, exit);
        }

        private int PathColumn(int index)
        {
            return (int)((_path.Value >> (index * 3)) & 7UL) - 1;
        }

        [Rpc(SendTo.Server)]
        private void PressButtonRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (IsCompleted || !IsPlayerInRange(sender, UseDistance, UseHeight))
            {
                return;
            }

            if (_alarming.Value || IsTainted(sender))
            {
                ReportWork(sender, "blocked", _alarming.Value ? 1 : 2);
                return;
            }

            Credit(rpcParams.Receive.SenderClientId);
            ReportWork(rpcParams.Receive.SenderClientId, "button", 1);
            Complete();
        }

        // 꺾는 줄(가로로 MinTurnShift칸 이상 이동)과 곧은 줄(한 칸)을 번갈아 놓는다. 첫 줄은 꺾는 줄이다.
        private static ulong CreatePath()
        {
            int column = Random.Range(0, Columns);
            ulong path = (ulong)(column + 1);
            int straightLeft = 0;
            for (int row = 0; row < Rows; row++)
            {
                if (straightLeft > 0)
                {
                    straightLeft--;
                }
                else
                {
                    column = PickTurnColumn(column);
                    straightLeft = Random.value < ExtraStraightChance ? 2 : 1;
                }

                path |= (ulong)(column + 1) << ((row + 1) * 3);
            }

            return path;
        }

        private static int PickTurnColumn(int from)
        {
            int target;
            do
            {
                target = Random.Range(0, Columns);
            } while (Mathf.Abs(target - from) < MinTurnShift);

            return target;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                UpdateAlarm();
            }

            UpdatePresentation();
        }

        private void UpdateAlarm()
        {
            if (IsCompleted)
            {
                return;
            }

            // 길이 아직 정해지지 않으면 PathColumn 이 -1 을 주어 IsSafe 가 66칸을 전부 위험으로 본다.
            // 그 틈에 방에 있던 사람이 경보를 켜 버리므로, 길이 생기기 전에는 울리지 않는다.
            if (_path.Value == 0)
            {
                if (_alarming.Value)
                {
                    _alarming.Value = false;
                }

                return;
            }

            UpdateTaint();
            if (IsAnyoneOnUnsafeTile(out Vector3 tripped))
            {
                if (!_alarming.Value)
                {
                    _alarming.Value = true;
                    _nextNoise = Time.time;
                    ReportFailed();
                }

                _alarmUntil = Time.time + AlarmSeconds;
                if (Time.time >= _nextNoise)
                {
                    _nextNoise = Time.time + AlarmNoiseInterval;
                    NoiseEvents.Emit(NoiseType.Alarm, tripped, Floor);
                }

                return;
            }

            if (!_alarming.Value)
            {
                return;
            }

            if (Time.time >= _alarmUntil)
            {
                _alarming.Value = false;
            }
            else if (Time.time >= _nextNoise)
            {
                _nextNoise = Time.time + AlarmNoiseInterval;
                NoiseEvents.Emit(NoiseType.Alarm, transform.position, Floor);
            }
        }

        // 잘못된 발판을 밟은 사람은 표시하고, 미로 앞으로 돌아온 사람은 표시를 지운다. 죽은 사람은 보지 않는다.
        private void UpdateTaint()
        {
            ulong tainted = _tainted.Value;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player == null || client.ClientId >= 64)
                {
                    continue;
                }

                var target = player.GetComponent<MonsterTarget>();
                if (target != null && !target.IsAlive)
                {
                    continue;
                }

                ulong bit = 1UL << (int)client.ClientId;
                Vector3 local = _tileGrid.InverseTransformPoint(player.transform.position);
                if (IsUnsafeTile(local))
                {
                    if ((tainted & bit) == 0)
                    {
                        tainted |= bit;
                        ReportWork(client.ClientId, "alarm", 1);
                    }
                }
                else if ((tainted & bit) != 0 && IsAtEntrance(local))
                {
                    tainted &= ~bit;
                    ReportWork(client.ClientId, "restart", 1);
                }
            }

            if (tainted != _tainted.Value)
            {
                _tainted.Value = tainted;
            }
        }

        // 첫 줄 앞(출발 쪽) 같은 층. 버튼은 마지막 줄 너머에 있어 반대쪽이다.
        private static bool IsAtEntrance(Vector3 local)
        {
            return local.y >= SameFloorMinY && local.y <= SameFloorMaxY && local.z < 0f;
        }

        private bool IsAnyoneOnUnsafeTile(out Vector3 position)
        {
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player == null)
                {
                    continue;
                }

                var target = player.GetComponent<MonsterTarget>();
                if (target != null && !target.IsAlive)
                {
                    continue;
                }

                position = player.transform.position;
                if (IsUnsafeTile(_tileGrid.InverseTransformPoint(position)))
                {
                    return true;
                }
            }

            position = default;
            return false;
        }

        private bool IsUnsafeTile(Vector3 local)
        {
            if (local.y < SameFloorMinY || local.y > SameFloorMaxY || local.x < 0f || local.z < 0f)
            {
                return false;
            }

            int column = Mathf.FloorToInt(local.x / TileSize);
            int row = Mathf.FloorToInt(local.z / TileSize);
            if (column >= Columns || row >= Rows || IsSafe(row, column))
            {
                return false;
            }

            float inX = local.x - column * TileSize;
            float inZ = local.z - row * TileSize;
            return inX > EdgeGrace
                && inX < TileSize - EdgeGrace
                && inZ > EdgeGrace
                && inZ < TileSize - EdgeGrace;
        }

        private void OnPathChanged(ulong previous, ulong current)
        {
            DrawBoard();
        }

        private void DrawBoard()
        {
            if (_path.Value == 0)
            {
                return;
            }

            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    int index = row * Columns + column;
                    bool safe = IsSafe(row, column);
                    SetColor(_boardCells[index], safe ? _safeColor : _unsafeColor);
                    _floorCells[index].enabled = safe;
                    SetColor(_floorCells[index], _safeColor);
                }
            }
        }

        // 카메라마다 그리기 직전에 부른다. 같은 PC의 다른 카메라(관전·씬 뷰)도 각자 위치로 판단한다.
        private void ShowFloorPathFor(ScriptableRenderContext context, Camera viewer)
        {
            Vector3 local = _tileGrid.InverseTransformPoint(viewer.transform.position);
            bool inCorridor =
                local.x > -CorridorWidth
                && local.x < 0f
                && local.z > CorridorStartZ
                && local.z < CorridorEndZ;
            foreach (var cell in _floorCells)
            {
                cell.forceRenderingOff = !inCorridor;
            }
        }

        // 사이렌은 오입력 경보와 같은 소스를 쓴다. 클립을 프리팹마다 꽂지 않고 설정에서 한 번에 받는다.
        private void BindSiren()
        {
            AudioClip loop = MissionDirector.Instance.Settings.SirenLoop;
            if (loop == null)
            {
                return;
            }

            _siren.clip = loop;
            _siren.loop = true;
            _siren.playOnAwake = false;
            _siren.spatialBlend = 1f;
            _siren.rolloffMode = AudioRolloffMode.Linear;
            _siren.minDistance = 4f;
            _siren.maxDistance = 30f;
        }

        private void UpdatePresentation()
        {
            bool alarming = _alarming.Value && !IsCompleted;
            float sirenVolume = alarming ? GetSirenVolume() : 0f;
            bool shouldPlaySiren = sirenVolume > 0f;
            _siren.volume = sirenVolume * GameSettings.Current.EffectsVolume;
            if (shouldPlaySiren != _siren.isPlaying)
            {
                if (shouldPlaySiren)
                {
                    _siren.Play();
                }
                else
                {
                    _siren.Stop();
                }
            }

            // 경광등은 돌면서 깜빡인다. 연출이라 피어마다 따로 계산한다.
            foreach (var light in _alarmLights)
            {
                light.enabled = alarming;
                if (alarming)
                {
                    light.transform.Rotate(0f, 360f * Time.deltaTime, 0f, Space.World);
                }
            }

            // 경보 중이거나 내가 다시 걸어야 하면 버튼 램프를 붉게 둔다(피어마다 자기 기준).
            bool locked =
                !IsCompleted
                && (
                    alarming || (NetworkManager != null && IsTainted(NetworkManager.LocalClientId))
                );
            Color lamp = _buttonIdle;
            if (IsCompleted)
            {
                lamp = _buttonDone;
            }
            else if (locked)
            {
                lamp = _buttonLocked;
            }

            SetColor(_buttonLamp, lamp);
        }

        private float GetSirenVolume()
        {
            if (_listener == null || !_listener.isActiveAndEnabled)
            {
                // 남의 플레이어 카메라에도 꺼진 리스너가 있어, 켜진 것만 골라야 내 위치로 판정한다.
                _listener = ActiveAudioListener.Find();
            }

            if (_listener == null)
            {
                return 0f;
            }

            Vector3 local = _tileGrid.InverseTransformPoint(_listener.transform.position);
            if (local.y < SameFloorMinY || local.y > SameFloorMaxY)
            {
                return 0f;
            }

            bool inRoom =
                local.x >= RoomMinX
                && local.x <= RoomMaxX
                && local.z >= RoomMinZ
                && local.z <= RoomMaxZ;
            if (inRoom)
            {
                return RoomSirenVolume;
            }

            // 서쪽 문과 남쪽 문에 직접 연결된 복도 한 칸에서만 아주 작게 들린다.
            bool inWestCorridor =
                local.x >= RoomMinX - AdjacentCorridorLength
                && local.x < RoomMinX
                && local.z >= RoomMinZ
                && local.z <= RoomMinZ + TileSize * 4f;
            bool inSouthCorridor =
                local.z >= RoomMinZ - AdjacentCorridorLength
                && local.z < RoomMinZ
                && local.x >= RoomMaxX - TileSize * 4f
                && local.x <= RoomMaxX;
            return inWestCorridor || inSouthCorridor ? CorridorSirenVolume : 0f;
        }

        private void SetColor(Renderer target, Color color)
        {
            target.GetPropertyBlock(_block);
            _block.SetColor("_BaseColor", color);
            _block.SetColor("_EmissionColor", color);
            target.SetPropertyBlock(_block);
        }
    }
}
