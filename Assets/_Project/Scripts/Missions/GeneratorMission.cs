using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Items;
using FactoryEscape.Player;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Missions
{
    // 발전기 수리: 맵에 흩어진 부품을 주워(인벤토리 한 칸씩) 발전기에 E로 하나씩 끼우고,
    // 다 끼우면 E를 길게 눌러 시동을 건다. 시동 중에는 기계 소음이 나고, 손을 떼면 처음부터 다시 건다.
    // 부품은 서버가 NavMesh 바닥에서 발전기와 떨어진 곳을 골라 놓는다(미션 자리를 쓰지 않는다).
    // 부품을 든 사람이 죽거나 나가면 그 주변에 부품을 흩뿌려 판이 막히지 않게 한다.
    public sealed class GeneratorMission : Mission, IInteractable
    {
        private const float UseDistance = 3f;
        private const float UseHeight = 2f;
        private const float CarrierCheckInterval = 0.25f;
        private const int PlacementAttempts = 400;

        // 죽은 사람 부품이 튀어나오는 높이와 흩어지는 거리 범위.
        private const float DropHeight = 1f;
        private static readonly Vector2 _dropRadius = new Vector2(0.5f, 1.2f);
        private const float DropFloorSearch = 3f;
        private const int ScatterAttempts = 12;

        private static readonly Color _idleColor = new Color(0.25f, 0.2f, 0.1f);
        private static readonly Color _workingColor = new Color(1f, 0.75f, 0.2f);
        private static readonly Color _doneColor = new Color(0.1f, 1f, 0.2f);

        [SerializeField, Min(1)]
        private int _partCount = 4;

        [SerializeField, Min(0.5f)]
        private float _startSeconds = 3f;

        // 부품은 발전기와 이만큼(직선) 떨어진 곳, 부품끼리도 이만큼 떨어진 곳에 놓는다.
        [SerializeField, Min(0f)]
        private float _minPartDistance = 15f;

        [SerializeField, Min(0f)]
        private float _minPartSpacing = 8f;

        [SerializeField]
        private GeneratorPart _partPrefab;

        [SerializeField]
        private Renderer _lamp;

        // 왼쪽 끝이 기준점이라 X 크기가 시동 진행도다.
        [SerializeField]
        private Transform _progressBar;

        [SerializeField]
        private TMP_Text _statusText;

        // 끼운 부품 모양. 앞에서부터 끼운 수만큼 켠다.
        [SerializeField]
        private GameObject[] _sockets;

        [SerializeField]
        private AudioSource _speaker;

        // 이번 판에 필요한 부품 수. 바닥 자리가 모자라면 놓은 수로 줄인다.
        private readonly NetworkVariable<int> _required = new NetworkVariable<int>();
        private readonly NetworkVariable<int> _inserted = new NetworkVariable<int>();
        private readonly NetworkVariable<float> _progress = new NetworkVariable<float>();
        private readonly NetworkVariable<ulong> _worker = new NetworkVariable<ulong>(NoClient);

        private readonly List<GeneratorPart> _looseParts = new List<GeneratorPart>();
        private readonly Dictionary<ulong, Vector3> _lastPositions =
            new Dictionary<ulong, Vector3>();

        private MaterialPropertyBlock _lampBlock;
        private float _nextNoise;
        private bool _stopSent;
        private float _nextCarrierCheck;

        public int Required => _required.Value;
        public int Inserted => _inserted.Value;
        public float Progress => _progress.Value;
        public bool AllInserted => _inserted.Value >= _required.Value;

        public InteractionInstruction Instruction =>
            AllInserted
                ? new("interactionStartGenerator", InteractionInputMode.Hold)
                : new("interactionInsertPart");

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _lampBlock = new MaterialPropertyBlock();
            _inserted.OnValueChanged += OnInsertedChanged;
            if (!IsServer)
            {
                return;
            }

            NetworkManager.OnClientDisconnectCallback += DropPartsOf;
            var spots = FindPartSpots(_partCount);
            _required.Value = spots.Count;
            if (spots.Count < _partCount)
            {
                Debug.LogWarning(
                    $"[GeneratorMission] {name}: 부품 자리를 {spots.Count}/{_partCount}개만 찾아 필요 부품 수를 줄였습니다."
                );
            }

            if (spots.Count == 0)
            {
                Complete();
                return;
            }

            foreach (var spot in spots)
            {
                SpawnPart(spot);
            }
        }

        public override void OnNetworkDespawn()
        {
            _inserted.OnValueChanged -= OnInsertedChanged;
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientDisconnectCallback -= DropPartsOf;
            }

            base.OnNetworkDespawn();
        }

        public bool CanInteract(FirstPersonPlayerController player)
        {
            if (!IsSpawned || IsCompleted || player == null || player.IsDead)
            {
                return false;
            }

            return AllInserted
                ? _worker.Value == NoClient || _worker.Value == player.OwnerClientId
                : FindPartSlot(player.OwnerClientId) >= 0;
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (!CanInteract(player))
            {
                return;
            }

            if (AllInserted)
            {
                StartWorkRpc();
            }
            else
            {
                InsertRpc();
            }
        }

        [Rpc(SendTo.Server)]
        private void InsertRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            int slot = FindPartSlot(sender);
            if (
                IsCompleted
                || AllInserted
                || slot < 0
                || !IsPlayerInRange(sender, UseDistance, UseHeight)
                || !Inventories.Instance.TryTake(sender, slot, out _)
            )
            {
                return;
            }

            Credit(sender);
            _inserted.Value++;
            ReportWork(sender, "insert", _inserted.Value);
            ReportWork(sender, "required", _required.Value);
        }

        [Rpc(SendTo.Server)]
        private void StartWorkRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                IsCompleted
                || !AllInserted
                || _worker.Value != NoClient
                || !IsPlayerInRange(sender, UseDistance, UseHeight)
            )
            {
                return;
            }

            Credit(sender);
            _worker.Value = sender;
            _nextNoise = Time.time;
            ReportWork(sender, "start", Mathf.RoundToInt(_progress.Value * 100f));
        }

        [Rpc(SendTo.Server)]
        private void StopWorkRpc(RpcParams rpcParams = default)
        {
            if (_worker.Value == rpcParams.Receive.SenderClientId)
            {
                StopWork();
            }
        }

        private void Update()
        {
            if (IsServer && !IsCompleted)
            {
                UpdateServer();
            }

            // 서버의 작업자 해제가 돌아오기 전까지 매 프레임 다시 보내지 않게 한 번만 보낸다.
            if (_worker.Value != NetworkManager.LocalClientId)
            {
                _stopSent = false;
            }
            else if (!_stopSent && !StillHolding())
            {
                _stopSent = true;
                StopWorkRpc();
            }

            UpdatePresentation();
        }

        private void UpdateServer()
        {
            if (Time.time >= _nextCarrierCheck)
            {
                _nextCarrierCheck = Time.time + CarrierCheckInterval;
                CheckCarriers();
            }

            if (_worker.Value == NoClient)
            {
                return;
            }

            if (!IsPlayerInRange(_worker.Value, UseDistance, UseHeight))
            {
                StopWork();
                return;
            }

            _progress.Value = Mathf.Min(1f, _progress.Value + Time.deltaTime / _startSeconds);
            if (Time.time >= _nextNoise)
            {
                _nextNoise = Time.time + MissionDirector.Instance.Settings.MachineNoiseInterval;
                NoiseEvents.Emit(NoiseType.Machine, transform.position, Floor);
            }

            if (_progress.Value >= 1f)
            {
                _worker.Value = NoClient;
                Complete();
                ClearLeftoverParts();
            }
        }

        // 시동은 끊기면 처음부터 다시 건다.
        private void StopWork()
        {
            if (_worker.Value != NoClient)
            {
                ReportWork(_worker.Value, "stop", Mathf.RoundToInt(_progress.Value * 100f));
            }

            _worker.Value = NoClient;
            _progress.Value = 0f;
        }

        // 작업자 본인 화면에서 E를 떼거나 시선이 벗어나면 멈춘다. 서버는 거리만 본다.
        private bool StillHolding()
        {
            if (!Instruction.IsHeld)
            {
                return false;
            }

            var playerObject = NetworkManager.LocalClient?.PlayerObject;
            var player =
                playerObject != null
                    ? playerObject.GetComponent<FirstPersonPlayerController>()
                    : null;
            return player != null && ReferenceEquals(player.FindInteractable(), this);
        }

        // 죽은 사람의 부품은 주변에 떨어뜨린다. 나간 사람 위치는 DropPartsOf가 쓰도록 기억해 둔다.
        private void CheckCarriers()
        {
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player == null)
                {
                    continue;
                }

                _lastPositions[client.ClientId] = player.transform.position;
                if (player.TryGetComponent<PlayerHealth>(out var health) && health.IsDead)
                {
                    DropPartsOf(client.ClientId);
                }
            }
        }

        private void DropPartsOf(ulong clientId)
        {
            var inventories = Inventories.Instance;
            if (
                IsCompleted
                || NetworkManager.ShutdownInProgress
                || inventories == null
                || !_lastPositions.TryGetValue(clientId, out var position)
            )
            {
                return;
            }

            // 맵 밖으로 떨어지는 등 근처에 걸어갈 바닥이 없으면 새 자리에 놓아 판이 막히지 않게 한다.
            bool onFloor = NavMesh.SamplePosition(
                position,
                out var floor,
                DropFloorSearch,
                NavMesh.AllAreas
            );
            for (int slot = 0; slot < Inventories.SlotCount; slot++)
            {
                if (
                    !inventories.TryGetSlot(clientId, slot, out var kind)
                    || kind != ItemKind.GeneratorPart
                    || !inventories.TryTake(clientId, slot, out _)
                )
                {
                    continue;
                }

                if (onFloor)
                {
                    var part = SpawnPart(ScatterAround(floor.position));
                    part.PlayDropFromRpc(floor.position + Vector3.up * DropHeight);
                    continue;
                }

                var spots = FindPartSpots(1);
                if (spots.Count > 0)
                {
                    SpawnPart(spots[0]);
                }
            }
        }

        // 서버에서만 부른다. 플레이어가 버린 부품을 놓아 수리 완료 때 남은 부품 정리에 함께 잡히게 한다.
        public void DropPart(Vector3 floor, Vector3 from)
        {
            SpawnPart(floor).PlayDropFromRpc(from);
        }

        // 마인크래프트처럼 주변에 흩뿌린다. 벽 너머로 가지 않게 NavMesh 위로만 민다.
        // 벽 옆이면 막힌 방향이 많아 몇 번 다시 뽑고, 끝내 못 찾으면 죽은 자리에 둔다.
        private static Vector3 ScatterAround(Vector3 origin)
        {
            Vector3 knee = Vector3.up * 0.3f;
            for (int attempt = 0; attempt < ScatterAttempts; attempt++)
            {
                Vector3 direction =
                    Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 target = origin + direction * Random.Range(_dropRadius.x, _dropRadius.y);
                if (
                    NavMesh.SamplePosition(target, out var hit, 0.5f, NavMesh.AllAreas)
                    && Mathf.Abs(hit.position.y - origin.y) < 0.5f
                    && !Physics.Linecast(origin + knee, hit.position + knee)
                )
                {
                    return hit.position;
                }
            }

            return origin;
        }

        // 완료 뒤 남은 부품은 쓸모가 없으니 바닥과 인벤토리에서 치운다.
        private void ClearLeftoverParts()
        {
            foreach (var part in _looseParts)
            {
                if (part != null && part.IsSpawned)
                {
                    part.NetworkObject.Despawn();
                }
            }

            _looseParts.Clear();
            var inventories = Inventories.Instance;
            if (inventories == null)
            {
                return;
            }

            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
            {
                for (int slot = 0; slot < Inventories.SlotCount; slot++)
                {
                    if (
                        inventories.TryGetSlot(clientId, slot, out var kind)
                        && kind == ItemKind.GeneratorPart
                    )
                    {
                        inventories.TryTake(clientId, slot, out _);
                    }
                }
            }
        }

        private GeneratorPart SpawnPart(Vector3 position)
        {
            var part = Instantiate(
                _partPrefab,
                position,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
            );
            part.NetworkObject.Spawn(destroyWithScene: true);
            _looseParts.Add(part);
            return part;
        }

        // 발전기에서 걸어갈 수 있고(NavMesh 경로), 평평하고, 머리 위가 막히지 않은 바닥을 넓이 비례로 고른다.
        // 조건을 다 만족하는 자리가 모자라면 거리 조건만 풀어 한 번 더 찾는다.
        private List<Vector3> FindPartSpots(int count)
        {
            var spots = new List<Vector3>();
            var mesh = NavMesh.CalculateTriangulation();
            if (
                mesh.indices.Length == 0
                || !NavMesh.SamplePosition(transform.position, out var origin, 3f, NavMesh.AllAreas)
            )
            {
                Debug.LogError(
                    $"[GeneratorMission] {name}: NavMesh가 없어 부품을 놓지 못했습니다."
                );
                return spots;
            }

            int triangles = mesh.indices.Length / 3;
            var cumulative = new float[triangles];
            float total = 0f;
            for (int i = 0; i < triangles; i++)
            {
                Vector3 a = mesh.vertices[mesh.indices[i * 3]];
                Vector3 b = mesh.vertices[mesh.indices[i * 3 + 1]];
                Vector3 c = mesh.vertices[mesh.indices[i * 3 + 2]];
                Vector3 cross = Vector3.Cross(b - a, c - a);
                bool flat = cross.sqrMagnitude > 0f && Mathf.Abs(cross.normalized.y) > 0.95f;
                total += flat ? cross.magnitude * 0.5f : 0f;
                cumulative[i] = total;
            }

            var path = new NavMeshPath();
            foreach (float minDistance in new[] { _minPartDistance, 0f })
            {
                for (int attempt = 0; attempt < PlacementAttempts && spots.Count < count; attempt++)
                {
                    int index = System.Array.BinarySearch(cumulative, Random.Range(0f, total));
                    index = Mathf.Clamp(index < 0 ? ~index : index, 0, triangles - 1);
                    Vector3 point = RandomPointIn(mesh, index);
                    if (
                        Vector3.Distance(point, transform.position) < minDistance
                        || IsNearAny(spots, point)
                        || Physics.Raycast(point + Vector3.up * 0.1f, Vector3.up, 1.8f)
                        || !NavMesh.CalculatePath(origin.position, point, NavMesh.AllAreas, path)
                        || path.status != NavMeshPathStatus.PathComplete
                    )
                    {
                        continue;
                    }

                    spots.Add(point);
                }
            }

            return spots;
        }

        private bool IsNearAny(List<Vector3> spots, Vector3 point)
        {
            foreach (var spot in spots)
            {
                if (Vector3.Distance(spot, point) < _minPartSpacing)
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 RandomPointIn(NavMeshTriangulation mesh, int triangle)
        {
            Vector3 a = mesh.vertices[mesh.indices[triangle * 3]];
            Vector3 b = mesh.vertices[mesh.indices[triangle * 3 + 1]];
            Vector3 c = mesh.vertices[mesh.indices[triangle * 3 + 2]];
            float u = Random.value;
            float v = Random.value;
            if (u + v > 1f)
            {
                u = 1f - u;
                v = 1f - v;
            }

            return a + (b - a) * u + (c - a) * v;
        }

        private static Vector3 Ground(Vector3 position)
        {
            return NavMesh.SamplePosition(position, out var hit, 2f, NavMesh.AllAreas)
                ? hit.position
                : position;
        }

        private static int FindPartSlot(ulong clientId)
        {
            var inventories = Inventories.Instance;
            if (inventories == null)
            {
                return -1;
            }

            for (int slot = 0; slot < Inventories.SlotCount; slot++)
            {
                if (
                    inventories.TryGetSlot(clientId, slot, out var kind)
                    && kind == ItemKind.GeneratorPart
                )
                {
                    return slot;
                }
            }

            return -1;
        }

        private void OnInsertedChanged(int previous, int current)
        {
            if (current > previous)
            {
                _speaker.PlayOneShot(MissionTones.Click);
            }
        }

        private void UpdatePresentation()
        {
            Color lamp = _idleColor;
            if (IsCompleted)
            {
                lamp = _doneColor;
                _statusText.text = "ON";
            }
            else if (AllInserted)
            {
                lamp =
                    _worker.Value == NoClient || Mathf.Repeat(Time.time, 0.4f) < 0.2f
                        ? _workingColor
                        : _idleColor;
                _statusText.text = "READY";
            }
            else
            {
                _statusText.text = $"{_inserted.Value}/{_required.Value}";
            }

            _lamp.GetPropertyBlock(_lampBlock);
            _lampBlock.SetColor("_BaseColor", lamp);
            _lampBlock.SetColor("_EmissionColor", lamp);
            _lamp.SetPropertyBlock(_lampBlock);

            for (int i = 0; i < _sockets.Length; i++)
            {
                _sockets[i].SetActive(i < _inserted.Value);
            }

            Vector3 scale = _progressBar.localScale;
            scale.x = IsCompleted ? 1f : _progress.Value;
            _progressBar.localScale = scale;
        }
    }
}
