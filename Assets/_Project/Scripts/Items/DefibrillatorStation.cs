using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Items
{
    // 맵 전체에 하나 놓이는 재세동기 스테이션. E로 배터리를 1개씩 넣고, 4개가 차면 넣은 사람이 재세동기를 받는다.
    // 횟수 제한은 없다. 충전 수만 서버가 들고 모든 피어에 동기화하며, 보관함의 배터리 불빛이 그 수만큼 켜진다.
    public sealed class DefibrillatorStation : NetworkBehaviour, IInteractable
    {
        public const int BatteriesPerDefibrillator = 4;

        // 플레이어 상호작용 거리(2.5 m)에 네트워크 지연·카트 크기만큼 여유를 둔 서버 확인 거리.
        private const float MaxUseDistance = 3.5f;

        private static readonly int _baseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int _emissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color _emptyLight = new Color(0.08f, 0.1f, 0.08f);
        private static readonly Color _chargedLight = new Color(0.25f, 1f, 0.35f);

        // 보관함 칸마다 배터리 모델과 불빛. 충전 수만큼 앞에서부터 켠다.
        [SerializeField]
        private GameObject[] _storedBatteries = System.Array.Empty<GameObject>();

        [SerializeField]
        private Renderer[] _chargeLights = System.Array.Empty<Renderer>();

        // 넣은 배터리 칸마다 켜지는 작은 초록 빛. 비어 있는 칸은 꺼 둔다.
        [SerializeField]
        private Light[] _chargeGlows = System.Array.Empty<Light>();

        // 안내판 위 붉은 경고등. 고장 난 듯 불규칙하게 깜빡인다(화면 연출이라 피어마다 따로 계산한다).
        [SerializeField]
        private Light _warningLight;

        [SerializeField]
        private Renderer _warningLamp;

        // 재세동기 위의 빛. 4개가 다 차서 재세동기가 완성된 순간에만 잠깐 켜진다. 그 전에는 꺼져 있다.
        [SerializeField]
        private Light _readyGlow;

        [SerializeField]
        private AudioSource _audio;

        [SerializeField]
        private AudioClip _insertClip;

        [SerializeField]
        private AudioClip _readyClip;

        private readonly NetworkVariable<byte> _charge = new NetworkVariable<byte>();
        private MaterialPropertyBlock _block;
        private MaterialPropertyBlock _lampBlock;
        private float _warningIntensity;
        private float _flickerSeed;

        // 완성 연출이 끝나는 시각. 그동안은 서버 충전 수(이미 0으로 돌아감) 대신 4칸을 모두 켜 보여 준다.
        private float _readyUntil = float.NegativeInfinity;

        private const float ReadyShowSeconds = 2.5f;

        private bool ShowingReady => Time.time < _readyUntil;

        public int Charge => _charge.Value;

        public InteractionInstruction Instruction =>
            new(
                "interactionInsertBattery",
                floor: _charge.Value,
                unavailableEntry: "interactionStationNeedsBattery"
            );

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _lampBlock = new MaterialPropertyBlock();
            _warningIntensity = _warningLight != null ? _warningLight.intensity : 0f;
            // 스테이션마다 깜빡임 박자가 겹치지 않게 위치로 어긋낸다.
            _flickerSeed = transform.position.x * 0.37f + transform.position.z * 0.61f;
        }

        // 대부분은 약하게 일렁이고, 가끔 짧게 꺼졌다 켜진다.
        private void Update()
        {
            if (_readyGlow != null && _readyGlow.enabled && !ShowingReady)
            {
                _readyGlow.enabled = false;
                ApplyCharge(_charge.Value);
            }

            if (_warningLight == null)
            {
                return;
            }

            float time = Time.time + _flickerSeed;
            float hum = 0.75f + 0.25f * Mathf.PerlinNoise(time * 3f, _flickerSeed);
            bool dropout = Mathf.PerlinNoise(time * 1.3f, _flickerSeed + 7f) > 0.72f;
            float level = dropout ? 0.08f : hum;
            _warningLight.intensity = _warningIntensity * level;
            if (_warningLamp != null)
            {
                _warningLamp.GetPropertyBlock(_lampBlock);
                _lampBlock.SetColor(_emissionId, _warningLight.color * (2.5f * level));
                _warningLamp.SetPropertyBlock(_lampBlock);
            }
        }

        public override void OnNetworkSpawn()
        {
            _charge.OnValueChanged += OnChargeChanged;
            ApplyCharge(_charge.Value);
        }

        public override void OnNetworkDespawn()
        {
            _charge.OnValueChanged -= OnChargeChanged;
        }

        // 배터리가 없으면 안내(배터리 필요)만 띄우고 누를 수 없다.
        public bool CanInteract(FirstPersonPlayerController player)
        {
            return IsSpawned
                && player != null
                && !player.IsDead
                && FindBatterySlot(NetworkManager.LocalClientId) >= 0;
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (CanInteract(player))
            {
                InsertBatteryRpc(HotbarView.SelectedSlot);
            }
        }

        // 고른 칸이 배터리면 그 칸을, 아니면 앞쪽 배터리 칸을 쓴다.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void InsertBatteryRpc(int preferredSlot, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var inventories = Inventories.Instance;
            if (
                inventories == null
                || !NetworkManager.ConnectedClients.TryGetValue(sender, out var client)
                || client.PlayerObject == null
                || !client.PlayerObject.TryGetComponent<FirstPersonPlayerController>(out var player)
                || player.IsDead
                || Vector3.Distance(player.transform.position, transform.position) > MaxUseDistance
            )
            {
                return;
            }

            int slot =
                inventories.TryGetSlot(sender, preferredSlot, out var kind)
                && kind == ItemKind.Battery
                    ? preferredSlot
                    : FindBatterySlot(sender);
            if (slot < 0 || !inventories.TryTake(sender, slot, out _))
            {
                return;
            }

            int charge = _charge.Value + 1;
            if (charge < BatteriesPerDefibrillator)
            {
                _charge.Value = (byte)charge;
                return;
            }

            // 방금 배터리를 뺀 칸이 비었으므로 재세동기는 반드시 들어간다.
            _charge.Value = 0;
            inventories.TryAdd(sender, ItemKind.Defibrillator);
            PlayReadyRpc();
        }

        [Rpc(SendTo.Everyone)]
        private void PlayReadyRpc()
        {
            _readyUntil = Time.time + ReadyShowSeconds;
            ApplyCharge(BatteriesPerDefibrillator);
            if (_readyGlow != null)
            {
                _readyGlow.enabled = true;
            }

            if (_audio != null && _readyClip != null)
            {
                _audio.PlayOneShot(_readyClip, GameSettings.Current.EffectsVolume);
            }
        }

        private static int FindBatterySlot(ulong clientId)
        {
            var inventories = Inventories.Instance;
            if (inventories == null || !inventories.IsSpawned)
            {
                return -1;
            }

            for (int slot = 0; slot < Inventories.SlotCount; slot++)
            {
                if (
                    inventories.TryGetSlot(clientId, slot, out var kind)
                    && kind == ItemKind.Battery
                )
                {
                    return slot;
                }
            }

            return -1;
        }

        private void OnChargeChanged(byte previous, byte current)
        {
            // 완성 연출 중에 0으로 돌아간 값이 오면 연출이 끝난 뒤(Update)에 반영한다.
            if (!ShowingReady)
            {
                ApplyCharge(current);
            }
            if (current > previous && _audio != null && _insertClip != null)
            {
                _audio.PlayOneShot(_insertClip, GameSettings.Current.EffectsVolume);
            }
        }

        private void ApplyCharge(int charge)
        {
            for (int i = 0; i < _storedBatteries.Length; i++)
            {
                if (_storedBatteries[i] != null)
                {
                    _storedBatteries[i].SetActive(i < charge);
                }
            }

            for (int i = 0; i < _chargeGlows.Length; i++)
            {
                if (_chargeGlows[i] != null)
                {
                    _chargeGlows[i].enabled = i < charge;
                }
            }

            for (int i = 0; i < _chargeLights.Length; i++)
            {
                if (_chargeLights[i] == null)
                {
                    continue;
                }

                Color color = i < charge ? _chargedLight : _emptyLight;
                _chargeLights[i].GetPropertyBlock(_block);
                _block.SetColor(_baseColorId, color);
                _block.SetColor(_emissionId, color * (i < charge ? 2f : 0f));
                _chargeLights[i].SetPropertyBlock(_block);
            }
        }
    }
}
