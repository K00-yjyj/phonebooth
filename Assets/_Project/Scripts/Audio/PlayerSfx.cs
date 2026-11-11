using FactoryEscape.Items;
using FactoryEscape.Monster;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Audio
{
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(FirstPersonPlayerController))]
    [RequireComponent(typeof(PlayerHealth))]
    public sealed class PlayerSfx : MonoBehaviour
    {
        private const float EmptyChargeThreshold = 0.001f;
        private const float ReloadChargeIncrease = 0.5f;
        private const float InventoryLossDelay = 0.2f;
        private const float ExhaustedBreathSeconds = 1.5f;

        // 원격 피어는 스태미나를 네트워크 틱마다 받고 프레임이 끊기면 한 번에 많이 회복돼, 0인 순간을 놓칠 수 있다.
        // 달리기 소모(초당 20) 기준 약 0.25초 전부터 탈진으로 본다.
        private const float ExhaustedStaminaRatio = 0.05f;

        // 이만큼 회복하면 숨소리를 줄여 끈다. 탈진 페널티 최저 상한(50%)보다 낮아야 항상 닿는다.
        private const float RecoveredStaminaRatio = 0.45f;
        private const float BreathFadeSeconds = 2f;

        // 사망음 원본(약 14초)은 소리 여러 개를 이어 붙인 파일이다. 첫 소리(0.6~3.5초)만 쓴다.
        // 앞 0.6초 무음은 건너뛰고, 첫 소리가 스스로 잦아드는 2.3~2.9초 구간에서 줄여 끈다(들리는 길이 약 2.3초).
        private const float DeathSoundStartSeconds = 0.6f;
        private const float DeathFadeStartSeconds = 2.3f;
        private const float DeathFadeEndSeconds = 2.9f;
        internal const float DeathSoundDuration = DeathFadeEndSeconds - DeathSoundStartSeconds;

        // 사망음 원본이 다른 효과음보다 훨씬 커서 층 감쇠(층마다 0.35배)를 거쳐도 아래층에서 크게 들렸다.
        // 이만큼(약 -8 dB) 줄여 다른 소리와 같은 거리·층 감쇠로 자연스럽게 잦아들게 한다.
        private const float DeathVolume = 0.4f;

        // FirstPersonPlayerController 의 WalkNoiseDistance / RunNoiseDistance 와 같은 값.
        // 한쪽만 바꾸면 들리는 발소리와 괴물이 듣는 소음이 어긋난다.
        private const float WalkStrideDistance = 1.6f;
        private const float RunStrideDistance = 2.2f;

        // 한 프레임에 이만큼 넘게 움직였으면 걸은 게 아니라 순간이동으로 본다.
        private const float TeleportStepDistance = 1f;

        private const float FootstepPitchMinimum = 0.92f;
        private const float FootstepPitchMaximum = 1.08f;
        private const float RunPitchScale = 1.1f;
        private const float WalkVolume = 0.65f;
        private const float RunVolume = 0.95f;

        // 내 발소리만 내 귀에서 조금 줄인다. 팀원·괴물 발소리와 괴물이 듣는 소음은 그대로다.
        private const float OwnFootstepVolumeScale = 0.85f;
        private const float RemoteSprintSpeed = 4f;

        // 다른 층에서 나는 소리를 먹먹하게 할 때 층 높이 기준(OtherFloorMuffle).
        [SerializeField]
        private MonsterSettings _monsterSettings;

        [Header("Player State")]
        [SerializeField]
        private AudioClip _deathClip;

        [SerializeField]
        private AudioClip _monsterEncounterClip;

        [SerializeField]
        private AudioClip _exhaustedBreathClip;

        [SerializeField]
        private AudioClip _recoveryBreathClip;

        [Header("Flashlight")]
        [SerializeField]
        private AudioClip _flashlightToggleClip;

        [SerializeField]
        private AudioClip _flashlightLowClip;

        [SerializeField]
        private AudioClip _flashlightEmptyClip;

        [SerializeField]
        private AudioClip _batteryReplaceClip;

        [Header("Items")]
        [SerializeField]
        private AudioClip _itemPickupClip;

        [SerializeField]
        private AudioClip _itemDropClip;

        [SerializeField]
        private AudioClip _recoveryCanClip;

        // 발소리. 여러 개를 넣으면 걸을 때마다 무작위로 골라 같은 소리가 반복되지 않는다.
        [SerializeField]
        private AudioClip[] _footstepClips;

        private NetworkObject _networkObject;
        private FirstPersonPlayerController _controller;
        private PlayerHealth _health;
        private Inventories _inventories;
        private AudioSource _worldSource;
        private AudioSource _footstepSource;
        private AudioSource _localSource;
        private AudioSource _breathingSource;
        private AudioVolumeBinding _breathingVolume;
        private AudioSource _deathSource;
        private AudioVolumeBinding _deathVolume;

        private bool _wasDead;
        private bool _wasChased;
        private bool _flashlightInitialized;
        private bool _lastFlashlightOn;
        private float _lastFlashlightCharge;
        private bool _lowChargePlayed;
        private bool _inventoryInitialized;
        private int _lastInventoryCount;
        private bool _inventoryLossPending;
        private bool _recoveryInventoryPending;
        private float _inventoryLossAt;
        private bool _recoveringFromExhaustion;
        private float _exhaustedAt;
        private bool _breathFading;
        private float _breathFadeAt;
        private Vector3 _lastFootstepPosition;
        private bool _footstepTracking;
        private float _distanceSinceFootstep;
        private int _lastFootstepIndex = -1;

        private void Awake()
        {
            _networkObject = GetComponent<NetworkObject>();
            _controller = GetComponent<FirstPersonPlayerController>();
            _health = GetComponent<PlayerHealth>();
            _wasDead = _health.IsDead;

            _worldSource = CreateSource("PlayerSfxWorld", 1f);
            _footstepSource = CreateSource("PlayerSfxFootsteps", 1f);
            _footstepSource.minDistance = 1.5f;
            _footstepSource.maxDistance = 24f;
            _localSource = CreateSource("PlayerSfxLocal", 0f);
            _breathingSource = CreateSource("PlayerSfxBreathing", 1f);
            _breathingVolume = _breathingSource.GetComponent<AudioVolumeBinding>();
            _deathSource = CreateSource("PlayerSfxDeath", 1f);
            _deathVolume = _deathSource.GetComponent<AudioVolumeBinding>();
            foreach (
                var source in new[]
                {
                    _worldSource,
                    _footstepSource,
                    _breathingSource,
                    _deathSource,
                }
            )
            {
                source.gameObject.AddComponent<OtherFloorMuffle>().Setup(_monsterSettings);
            }
        }

        private void OnEnable()
        {
            _health.Changed += OnHealthChanged;
            _health.Recovered += OnRecovered;
        }

        private void OnDisable()
        {
            _health.Changed -= OnHealthChanged;
            _health.Recovered -= OnRecovered;
            BindInventories(null);
        }

        private void Update()
        {
            if (!_networkObject.IsSpawned)
            {
                return;
            }

            BindInventories(Inventories.Instance);
            UpdateFootsteps();
            UpdateFlashlight();
            UpdateBreathing();
            UpdateDeathSound();
            FinishPendingInventoryLoss();

            if (_networkObject.IsOwner)
            {
                UpdateMonsterEncounter();
            }
        }

        private AudioSource CreateSource(string objectName, float spatialBlend)
        {
            var sourceObject = new GameObject(objectName);
            sourceObject.transform.SetParent(transform, false);

            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatialBlend;
            // 3D 소리는 Steam Audio HRTF로 앞뒤·위아래 단서를 준다(프로젝트 Spatializer 설정).
            source.spatialize = spatialBlend > 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 18f;
            sourceObject.AddComponent<AudioVolumeBinding>();
            return source;
        }

        private void OnHealthChanged()
        {
            bool dead = _health.IsDead;
            if (dead && !_wasDead)
            {
                PlayDeathSound();
                StopBreathing();
            }

            _wasDead = dead;
        }

        private void PlayDeathSound()
        {
            if (!PrepareDeathSound(_deathSource, 0f))
            {
                return;
            }

            _deathVolume.ExternalMultiplier = DeathVolume;
            _deathSource.Play();
        }

        internal bool PrepareDeathSound(AudioSource source, float elapsed)
        {
            float time = DeathSoundStartSeconds + Mathf.Max(0f, elapsed);
            if (_deathClip == null || time >= _deathClip.length || time >= DeathFadeEndSeconds)
            {
                return false;
            }
            source.clip = _deathClip;
            source.time = time;
            return true;
        }

        internal static float DeathSoundGain(float clipTime) =>
            DeathVolume
            * (1f - Mathf.InverseLerp(DeathFadeStartSeconds, DeathFadeEndSeconds, clipTime));

        // 재생 위치로 재서 프레임이 끊겨도 원본의 같은 지점에서 줄인다.
        private void UpdateDeathSound()
        {
            if (!_deathSource.isPlaying)
            {
                return;
            }

            float gain = DeathSoundGain(_deathSource.time);
            if (gain <= 0f)
            {
                _deathSource.Stop();
                _deathVolume.ExternalMultiplier = DeathVolume;
                return;
            }

            _deathVolume.ExternalMultiplier = gain;
        }

        // 걸은 거리를 재서 한 걸음마다 소리를 낸다. FirstPersonPlayerController 가 괴물 소음을
        // 내보내는 간격과 같은 값을 써서 들리는 발소리와 괴물이 듣는 소음이 어긋나지 않게 한다.
        // 피어마다 자기 위치에서 재므로 다른 플레이어 발소리도 방향과 거리로 들린다.
        private void UpdateFootsteps()
        {
            if (_controller == null || _footstepClips == null || _footstepClips.Length == 0)
            {
                return;
            }

            Vector3 position = transform.position;
            if (!_footstepTracking)
            {
                _footstepTracking = true;
                _lastFootstepPosition = position;
                return;
            }

            Vector3 step = position - _lastFootstepPosition;
            _lastFootstepPosition = position;
            step.y = 0f;
            float moved = step.magnitude;

            // 순간이동(스폰, 엘리베이터 이동)은 걸은 것으로 치지 않는다.
            if (moved > TeleportStepDistance)
            {
                _distanceSinceFootstep = 0f;
                return;
            }

            // 앉으면 소음도 발소리도 없다. 죽었을 때도 마찬가지.
            if (_health.IsDead || _controller.IsCrouching)
            {
                _distanceSinceFootstep = 0f;
                return;
            }

            bool sprinting;
            if (_networkObject.IsOwner)
            {
                if (!_controller.IsMoving)
                {
                    _distanceSinceFootstep = 0f;
                    return;
                }

                sprinting = _controller.IsSprinting;
            }
            else
            {
                // IsMoving과 IsSprinting은 로컬 입력 상태라 원격 플레이어에는 복제되지 않는다.
                // 원격 피어에서는 NetworkTransform으로 받은 실제 이동 거리와 속도로 판정한다.
                if (moved <= Mathf.Epsilon)
                {
                    return;
                }

                float speed = Time.deltaTime > 0f ? moved / Time.deltaTime : 0f;
                sprinting = speed >= RemoteSprintSpeed;
            }

            _distanceSinceFootstep += moved;
            float stride = sprinting ? RunStrideDistance : WalkStrideDistance;
            if (_distanceSinceFootstep < stride)
            {
                return;
            }

            _distanceSinceFootstep %= stride;
            PlayFootstep(sprinting);
        }

        private void PlayFootstep(bool sprinting)
        {
            // 바로 전에 쓴 클립은 피해서 같은 소리가 연달아 나지 않게 한다.
            int index = Random.Range(0, _footstepClips.Length);
            if (_footstepClips.Length > 1 && index == _lastFootstepIndex)
            {
                index = (index + 1) % _footstepClips.Length;
            }

            _lastFootstepIndex = index;
            AudioClip clip = _footstepClips[index];
            if (_footstepSource == null || clip == null)
            {
                return;
            }

            // 발소리는 같은 녹음이라 음높이를 조금씩 흔들어 준다. 뛰면 더 세고 조금 높게.
            float pitch = Random.Range(FootstepPitchMinimum, FootstepPitchMaximum);
            _footstepSource.pitch = sprinting ? pitch * RunPitchScale : pitch;
            float volume = sprinting ? RunVolume : WalkVolume;
            if (_networkObject.IsOwner)
            {
                volume *= OwnFootstepVolumeScale;
            }

            _footstepSource.PlayOneShot(clip, volume);
            _footstepSource.pitch = 1f;
        }

        private void UpdateMonsterEncounter()
        {
            bool chased = MonsterChaseSync.IsChasing(_networkObject.OwnerClientId);
            if (chased && !_wasChased)
            {
                PlayOneShot(_localSource, _monsterEncounterClip);
            }

            _wasChased = chased;
        }

        private void OnRecovered()
        {
            // 체력과 인벤토리는 서로 다른 NetworkObject라 도착 순서가 바뀔 수 있다.
            _recoveryInventoryPending = !_inventoryLossPending;
            _inventoryLossPending = false;
            PlayOneShot(_worldSource, _recoveryCanClip);
        }

        private void UpdateFlashlight()
        {
            Flashlights flashlights = Flashlights.Instance;
            if (flashlights == null)
            {
                _flashlightInitialized = false;
                return;
            }

            ulong clientId = _networkObject.OwnerClientId;
            bool isOn = flashlights.IsOn(clientId);
            float charge = flashlights.GetCharge(clientId);
            if (!_flashlightInitialized)
            {
                _flashlightInitialized = true;
                _lastFlashlightOn = isOn;
                _lastFlashlightCharge = charge;
                _lowChargePlayed = charge <= flashlights.LowCharge;
                return;
            }

            bool becameEmpty =
                _lastFlashlightCharge > EmptyChargeThreshold && charge <= EmptyChargeThreshold;
            bool replacedBattery = charge - _lastFlashlightCharge >= ReloadChargeIncrease;
            if (becameEmpty)
            {
                PlayOneShot(_worldSource, _flashlightEmptyClip);
            }
            else if (isOn != _lastFlashlightOn)
            {
                PlayOneShot(_worldSource, _flashlightToggleClip);
            }

            if (replacedBattery)
            {
                PlayOneShot(_worldSource, _batteryReplaceClip);
                _inventoryLossPending = false;
                _lowChargePlayed = false;
            }

            if (isOn && !_lowChargePlayed && charge <= flashlights.LowCharge)
            {
                PlayOneShot(_worldSource, _flashlightLowClip);
                _lowChargePlayed = true;
            }
            else if (charge > flashlights.LowCharge + 0.05f)
            {
                _lowChargePlayed = false;
            }

            _lastFlashlightOn = isOn;
            _lastFlashlightCharge = charge;
        }

        private void BindInventories(Inventories inventories)
        {
            if (_inventories == inventories)
            {
                return;
            }

            if (_inventories != null)
            {
                _inventories.Changed -= OnInventoryChanged;
            }

            _inventories = inventories;
            _inventoryInitialized = false;
            if (_inventories != null)
            {
                _inventories.Changed += OnInventoryChanged;
                RecordInventoryCount();
            }
        }

        private void OnInventoryChanged()
        {
            int count = CountInventoryItems();
            if (!_inventoryInitialized)
            {
                _lastInventoryCount = count;
                _inventoryInitialized = true;
                return;
            }

            if (count > _lastInventoryCount)
            {
                PlayOneShot(_worldSource, _itemPickupClip);
            }
            else if (count < _lastInventoryCount)
            {
                if (_recoveryInventoryPending)
                {
                    _recoveryInventoryPending = false;
                }
                else
                {
                    _inventoryLossPending = true;
                    _inventoryLossAt = Time.unscaledTime;
                }
            }

            _lastInventoryCount = count;
        }

        private void RecordInventoryCount()
        {
            _lastInventoryCount = CountInventoryItems();
            _inventoryInitialized = true;
        }

        private int CountInventoryItems()
        {
            if (_inventories == null)
            {
                return 0;
            }

            int count = 0;
            for (int slot = 0; slot < Inventories.SlotCount; slot++)
            {
                if (_inventories.TryGetSlot(_networkObject.OwnerClientId, slot, out _))
                {
                    count++;
                }
            }

            return count;
        }

        private void FinishPendingInventoryLoss()
        {
            if (!_inventoryLossPending || Time.unscaledTime - _inventoryLossAt < InventoryLossDelay)
            {
                return;
            }

            _inventoryLossPending = false;
            PlayOneShot(_worldSource, _itemDropClip);
        }

        // 달리기 입력은 복제되지 않고 스태미나만 복제된다. 관전자를 포함한 모든 피어가 같은 소리를 듣도록 스태미나만 본다.
        private void UpdateBreathing()
        {
            if (_controller.IsDead)
            {
                StopBreathing();
                return;
            }

            float staminaRatio = _controller.StaminaRatio;
            if (staminaRatio <= ExhaustedStaminaRatio)
            {
                // 회복 중에 다시 탈진하면 거친 숨부터 다시 시작한다.
                if (
                    !_recoveringFromExhaustion
                    || _breathFading
                    || _breathingSource.clip == _recoveryBreathClip
                )
                {
                    _recoveringFromExhaustion = true;
                    _breathFading = false;
                    _exhaustedAt = Time.unscaledTime;
                    _breathingVolume.ExternalMultiplier = 1f;
                    PlayLoop(_breathingSource, _exhaustedBreathClip);
                }

                return;
            }

            if (!_recoveringFromExhaustion)
            {
                return;
            }

            if (!_breathFading && staminaRatio >= RecoveredStaminaRatio)
            {
                _breathFading = true;
                _breathFadeAt = Time.unscaledTime;
            }

            if (_breathFading)
            {
                float fade = (Time.unscaledTime - _breathFadeAt) / BreathFadeSeconds;
                if (fade >= 1f)
                {
                    StopBreathing();
                    return;
                }

                _breathingVolume.ExternalMultiplier = 1f - fade;
            }

            if (
                Time.unscaledTime - _exhaustedAt >= ExhaustedBreathSeconds
                && _breathingSource.clip != _recoveryBreathClip
            )
            {
                PlayLoop(_breathingSource, _recoveryBreathClip);
            }
        }

        private void StopBreathing()
        {
            _recoveringFromExhaustion = false;
            _breathFading = false;
            _breathingSource.Stop();
            _breathingSource.clip = null;
            _breathingVolume.ExternalMultiplier = 1f;
        }

        private static void PlayOneShot(AudioSource source, AudioClip clip)
        {
            if (source != null && clip != null)
            {
                source.PlayOneShot(clip);
            }
        }

        private static void PlayLoop(AudioSource source, AudioClip clip)
        {
            if (source == null || clip == null)
            {
                return;
            }

            source.Stop();
            source.clip = clip;
            source.loop = true;
            source.Play();
        }
    }
}
