using System.Collections;
using FactoryEscape.Audio;
using FactoryEscape.Missions;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Player
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonPlayerController : NetworkBehaviour
    {
        private const string PlayerStartName = "PlayerStart";
        private const int PlayerStartWaitFrames = 120;
        private const byte IdleAnimation = 0;
        private const byte WalkAnimation = 1;
        private const byte RunAnimation = 2;
        private const byte CrouchIdleAnimation = 3;
        private const byte CrouchWalkAnimation = 4;
        private const byte NeutralDirection = 4;
        private const int ObstructionBufferSize = 8;
        private const int NearbyCorpseBufferSize = 64;
        private const float NearbyCorpseInteractionRadius = 2.75f;
        private const float CorpseCarrySpeedMultiplier = 0.7f;
        private const float CorpseKickRadius = 0.65f;
        private const float CorpseNudgeInterval = 0.05f;
        private const float WalkNoiseDistance = 1.6f;
        private const float RunNoiseDistance = 2.2f;

        // 달리기(5 m/s)로도 2.2 m마다 약 0.44초 간격이라 이보다 잦은 소음 요청은 정상 이동이 아니다.
        private const float MinMovementNoiseInterval = 0.25f;
        private const float MinimumHorizontalDisplacementSqr = 0.000001f;
        private static readonly int _isMovingParameter = Animator.StringToHash("IsMoving");
        private static readonly int _isSprintingParameter = Animator.StringToHash("IsSprinting");
        private static readonly int _isCrouchingParameter = Animator.StringToHash("IsCrouching");
        private static readonly int _moveXParameter = Animator.StringToHash("MoveX");
        private static readonly int _moveYParameter = Animator.StringToHash("MoveY");
        private static readonly int _hitReactionState = Animator.StringToHash("Hit Reaction");
        private static readonly int _reviveGetUpState = Animator.StringToHash("Revive Get Up");
        private const float HitReactionSeconds = 0.45f;
        private static readonly int _corpseCarryState = Animator.StringToHash("Corpse Drag");
        private const string CorpseCarryLayerName = "Corpse Carry";
        private static readonly int _corpseCarryHoldState = Animator.StringToHash(
            "Corpse Carry Hold"
        );
        private static readonly int _idleState = Animator.StringToHash("Idle");
        private static readonly int _walkState = Animator.StringToHash("Walk");
        private static readonly int _runState = Animator.StringToHash("Run");
        private static readonly int _crouchingIdleState = Animator.StringToHash("Crouching Idle");
        private static readonly int _crouchWalkState = Animator.StringToHash("Crouch Walk");

        [Header("Movement")]
        [SerializeField]
        private float _walkSpeed = 3f;

        [SerializeField]
        private float _sprintSpeed = 5f;

        [SerializeField]
        private float _gravity = -20f;

        [Header("Stamina")]
        [SerializeField]
        private float _maximumStamina = 100f;

        [SerializeField]
        private float _staminaDrainPerSecond = 20f;

        [SerializeField]
        private float _staminaRecoveryPerSecond = 15f;

        [SerializeField]
        private float _minimumStaminaToResume = 10f;

        // 탈진할 때마다 최대치가 깎여 쫓길수록 결국 잡히게 한다. 달리지 않고 버틴 뒤에만 천천히 돌아온다.
        [SerializeField]
        private float _exhaustionCapPenalty = 0.1f;

        [SerializeField]
        private float _minimumStaminaCap = 0.5f;

        [SerializeField]
        private float _capRecoveryDelay = 30f;

        [SerializeField]
        private float _capRecoveryPerSecond = 0.01f;

        [Header("Movement Noise")]
        [SerializeField]
        private MonsterSettings _monsterSettings;

        [Header("Crouch")]
        [SerializeField]
        private KeyCode _crouchKey = KeyCode.LeftControl;

        [SerializeField]
        private float _crouchSpeed = 1.5f;

        [SerializeField]
        private float _standingHeight = 1.8f;

        [SerializeField]
        private float _crouchingHeight = 1.1f;

        [SerializeField]
        private float _standingCameraHeight = 1.6f;

        [SerializeField]
        private float _crouchingCameraHeight = 1f;

        [SerializeField]
        private float _crouchTransitionSpeed = 8f;

        [SerializeField]
        private LayerMask _standingObstructionMask = ~0;

        [Header("View")]
        [SerializeField]
        private Transform _cameraPivot;

        [SerializeField]
        private Camera _playerCamera;

        [SerializeField]
        private float _minimumPitch = -85f;

        [SerializeField]
        private float _maximumPitch = 85f;

        [Header("Model Height")]
        // 프리팹 자세에서 발목 뼈가 양쪽 신발 밑창보다 높은 만큼(m). 발 높이 보정이 발목 대신 밑창을 바닥에 맞춘다.
        // 모델 메시는 실행 중 읽을 수 없어서(Read/Write 꺼짐) 신발 메시로 잰 값을 넣는다. 0이면 기존처럼 발목을 맞춘다.
        [SerializeField, Min(0f)]
        private float _ankleAboveSole;

        [Header("First Person Body")]
        // 내 1인칭에서만 켜는 렌더러(발목 입구를 막은 신발 복사본). 원래 신발과 같은 다리 관절에 스킨돼
        // 실제 발 위치와 애니메이션을 그대로 따르고, 내려다봐도 신발 안쪽이 보이지 않는다.
        [SerializeField]
        private Renderer[] _firstPersonOnlyRenderers = new Renderer[0];

        [Header("Spectator View")]
        [SerializeField, Min(1f)]
        private float _spectatorDistance = 3f;

        [SerializeField]
        private float _spectatorFocusHeight = 1.6f;

        [SerializeField, Range(0f, 80f)]
        private float _spectatorPitch = 20f;

        [SerializeField, Min(0f)]
        private float _deathViewSeconds = 2f;

        // 사망 점프스케어가 끝난 뒤 자기 몸 수직 시점을 더 보여 주는 시간. 그다음 관전으로 넘어간다.
        [SerializeField, Min(0f)]
        private float _deathViewAfterJumpscareSeconds = 1f;

        [Header("Aim Sync")]
        [SerializeField]
        private float _aimSyncInterval = 0.05f;

        [SerializeField]
        private float _aimSyncThreshold = 0.5f;

        [Header("Interaction")]
        [SerializeField]
        private float _interactionDistance = 2.5f;

        [Header("Character")]
        [SerializeField]
        private GameObject _characterModel;

        [SerializeField]
        private Animator _animator;

        private CharacterController _characterController;
        private readonly Collider[] _obstructionBuffer = new Collider[ObstructionBufferSize];
        private readonly Collider[] _nearbyCorpseBuffer = new Collider[NearbyCorpseBufferSize];
        private readonly InteractionTargeting _interactionTargeting = new();
        private readonly NetworkVariable<bool> _networkCrouching = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );
        private readonly NetworkVariable<byte> _networkAnimation = new(
            IdleAnimation,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );
        private readonly NetworkVariable<byte> _networkDirection = new(
            NeutralDirection,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );
        private readonly NetworkVariable<float> _networkStamina = new(
            100f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );
        private readonly NetworkVariable<float> _networkAimPitch = new(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );
        private readonly NetworkVariable<byte> _networkEmote = new(
            PlayerEmotes.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );
        private Coroutine _moveToPlayerStartRoutine;
        private Renderer[] _characterRenderers;
        private ShadowCastingMode[] _characterShadowModes;
        private bool _firstPersonBodyShown;
        private bool _hiding;
        private float _hidingPitchLimit;
        private Collider _hidingExit;
        private Transform _leftFoot;
        private Transform _rightFoot;
        private Transform _leftToes;
        private Transform _rightToes;
        private float _toeBelowAnkle;
        private float _verticalVelocity;
        private float _distanceSinceNoise;
        private float _lastMovementNoiseTime = float.NegativeInfinity;
        private bool _lastNoiseWasSprint;
        private float _pitch;
        private float _nextAimPitchSendTime;
        private float _nextCorpseNudgeTime;
        private bool _crouchRequested;
        private bool _localCrouching;
        private byte _localAnimation;
        private byte _localDirection = NeutralDirection;
        private float _localStamina;
        private bool _sprintExhausted;
        private bool _sprintReleasedAfterExhaustion;
        private float _staminaCap = 1f;
        private float _lastSprintTime = float.NegativeInfinity;
        private MonsterTarget _monsterTarget;
        private bool _deathApplied;
        private FirstPersonPlayerController _spectatedPlayer;
        private float _spectatorYaw;
        private float _deathViewEndsAt;
        private PlayerDeathJumpscare _deathJumpscare;
        private Camera _spectatorCamera;

        // 전화기 화면 확대 같은 일시 효과를 관전 카메라가 이어받지 않도록 처음 시야각을 기억한다.
        private float _defaultFieldOfView = 60f;
        private FirstPersonPlayerController _hiddenSpectatorModel;
        private readonly RaycastHit[] _spectatorHits = new RaycastHit[32];
        private readonly Collider[] _monsterViewObstructions = new Collider[16];
        private MonsterVentSync _spectatedMonster;
        private MonsterVision _monsterVision;
        private Renderer[] _monsterViewRenderers;
        private bool[] _monsterRenderingWasOff;
        private bool _monsterViewRequiresRelease;
        private bool _hasFocus = true;
        private Vector3 _viewBeforeMonsterPosition;
        private Quaternion _viewBeforeMonsterRotation;
        private PlayerHealth _health;
        private bool _isCarryingCorpse;
        private Transform _corpseCarryGrip;
        private int _lastPresentedHits;
        private float _hitReactionUntil;
        private bool _hitReactionPlaying;
        private bool _reviveGetUpPlaying;
        private bool _reviveGetUpStarted;
        private bool _wasDead;
        private PlayerEmotes _emotes;

        public bool IsSpectating => HasInputAuthority && IsDead && _spectatorCamera != null;
        public bool IsSpectatingMonster { get; private set; }
        public Camera SpectatorCamera => IsSpectating ? _spectatorCamera : null;
        public FirstPersonPlayerController SpectatedPlayer =>
            IsSpectating
            && !IsSpectatingMonster
            && Time.unscaledTime >= _deathViewEndsAt
            && _spectatedPlayer != null
            && _spectatedPlayer.IsSpawned
            && !_spectatedPlayer.IsDead
                ? _spectatedPlayer
                : null;

        public bool IsDead => _monsterTarget != null && !_monsterTarget.IsAlive;

        public Camera PlayerCamera => _playerCamera;

        public bool IsMoving { get; private set; }

        public bool IsSprinting { get; private set; }

        public bool IsCrouching => IsSpawned ? _networkCrouching.Value : _localCrouching;

        // 매치 로그용. 소유자가 보낸 시선 pitch(도)는 읽을 때 검증한다.
        public float AimPitch => ClampAimPitch(_networkAimPitch.Value);
        public bool IsRunningSynced => _networkAnimation.Value == RunAnimation;

        public float CurrentStamina => HasInputAuthority ? _localStamina : _networkStamina.Value;

        // 탈진 페널티가 반영된 현재 최대치. 막대 비율은 원래 최대치 기준이라 깎인 만큼 끝까지 차지 않는다.
        public float MaximumStamina => _maximumStamina * _staminaCap;

        public float StaminaRatio =>
            _maximumStamina > 0f ? Mathf.Clamp01(CurrentStamina / _maximumStamina) : 0f;

        public Transform FlashlightAimTransform => _cameraPivot;

        public float InteractionDistance =>
            _interactionDistance + InteractionTargeting.ReachAllowance;

        public bool HasInputAuthority => !IsSpawned || IsOwner;

        // 감정 표현 중에는 마우스가 3인칭 카메라를 돌리고, 시점·상호작용은 멈춘다.
        public bool IsEmoting => _emotes != null && _emotes.IsPlaying;

        public bool CanEmote =>
            !IsDead && !InputBlocked && !IsCrouching && !_isCarryingCorpse && !_hitReactionPlaying;

        // ESC 메뉴처럼 화면이 마우스·키보드를 쓰는 동안 켠다. 내 캐릭터는 시점·이동·상호작용을 멈추고 중력만 받는다.
        public static bool InputBlocked { get; set; }

        // 드럼통 같은 숨는 곳 안. 이동·웅크리기를 막고 몸을 고정한 채 좁게 둘러보기만 한다.
        public bool IsHiding => _hiding;

        private void Awake()
        {
            _maximumStamina = Mathf.Max(0f, _maximumStamina);
            _staminaDrainPerSecond = Mathf.Max(0f, _staminaDrainPerSecond);
            _staminaRecoveryPerSecond = Mathf.Max(0f, _staminaRecoveryPerSecond);
            _minimumStaminaToResume = Mathf.Clamp(_minimumStaminaToResume, 0f, _maximumStamina);
            _exhaustionCapPenalty = Mathf.Clamp01(_exhaustionCapPenalty);
            _minimumStaminaCap = Mathf.Clamp01(_minimumStaminaCap);
            _localStamina = _maximumStamina;
            _characterController = GetComponent<CharacterController>();
            _monsterTarget = GetComponent<MonsterTarget>();
            _health = GetComponent<PlayerHealth>();
            _deathJumpscare = GetComponent<PlayerDeathJumpscare>();
            if (_playerCamera == null)
            {
                _playerCamera = GetComponentInChildren<Camera>(true);
            }

            if (_cameraPivot == null && _playerCamera != null)
            {
                _cameraPivot = _playerCamera.transform;
            }

            if (_playerCamera != null)
            {
                _defaultFieldOfView = _playerCamera.fieldOfView;
            }

            if (_characterModel != null)
            {
                _characterRenderers = _characterModel.GetComponentsInChildren<Renderer>(true);
                _characterShadowModes = new ShadowCastingMode[_characterRenderers.Length];
                for (int i = 0; i < _characterRenderers.Length; i++)
                {
                    _characterShadowModes[i] = _characterRenderers[i].shadowCastingMode;
                }

                if (_animator == null)
                {
                    _animator = _characterModel.GetComponentInChildren<Animator>(true);
                }
            }

            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                if (_animator.avatar != null && _animator.avatar.isHuman)
                {
                    _leftFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    _rightFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                    _leftToes = _animator.GetBoneTransform(HumanBodyBones.LeftToes);
                    _rightToes = _animator.GetBoneTransform(HumanBodyBones.RightToes);
                    if (_leftFoot != null && _leftToes != null)
                    {
                        // 프리팹 자세(발바닥이 평평함)에서 발끝 뼈가 발목보다 낮은 만큼.
                        _toeBelowAnkle = _leftFoot.position.y - _leftToes.position.y;
                    }

                    _animator.gameObject.AddComponent<PdaHoldPose>().Bind(transform);
                    _emotes = gameObject.AddComponent<PlayerEmotes>();
                    _emotes.Bind(this, _animator, _playerCamera);
                }
            }
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _lastPresentedHits = _health.Hits;
                _wasDead = _health.IsDead;
                _health.Changed += OnHealthChanged;
            }
        }

        private void Start()
        {
            if (!IsSpawned)
            {
                ConfigureLocalPlayer();
                SetCharacterVisible(false);
                RestartPlayerStartSearch();
            }
        }

        public override void OnNetworkSpawn()
        {
            _networkCrouching.OnValueChanged += OnCrouchingChanged;
            _networkAnimation.OnValueChanged += OnAnimationChanged;
            _networkDirection.OnValueChanged += OnDirectionChanged;
            _networkAimPitch.OnValueChanged += OnAimPitchChanged;
            _networkEmote.OnValueChanged += OnEmoteChanged;
            if (!IsOwner)
            {
                ApplyAimPitch(_networkAimPitch.Value);
                _emotes?.Apply(_networkEmote.Value);
            }

            SetLocalViewEnabled(IsOwner);
            SetCharacterVisible(!IsOwner);
            ApplyCrouchImmediately(_networkCrouching.Value);
            ApplyAnimation(_networkAnimation.Value);
            ApplyDirection(_networkDirection.Value);
            if (!IsOwner)
            {
                return;
            }

            SetCurrentStamina(_maximumStamina);

            ConfigureLocalPlayer();
            // 게임 씬에서는 서버(PlayerSpawner)가 정한 자리에 스폰되므로 스스로 시작 위치를 찾지 않는다.
            if (PlayerSpawner.PlacesPlayers)
            {
                return;
            }

            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            RestartPlayerStartSearch();
        }

        public override void OnGainedOwnership()
        {
            if (IsOwner && IsSpawned)
            {
                _localStamina = _networkStamina.Value;
            }
        }

        public override void OnNetworkDespawn()
        {
            StopMonsterSpectating();
            RestoreSpectatedModel();
            if (_spectatorCamera != null)
            {
                Destroy(_spectatorCamera.gameObject);
                _spectatorCamera = null;
            }

            _networkCrouching.OnValueChanged -= OnCrouchingChanged;
            _networkAnimation.OnValueChanged -= OnAnimationChanged;
            _networkDirection.OnValueChanged -= OnDirectionChanged;
            _networkAimPitch.OnValueChanged -= OnAimPitchChanged;
            _networkEmote.OnValueChanged -= OnEmoteChanged;
            _distanceSinceNoise = 0f;
            if (IsOwner)
            {
                SceneManager.activeSceneChanged -= OnActiveSceneChanged;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void Update()
        {
            if (HasInputAuthority)
            {
                if (IsDead)
                {
                    if (!_deathApplied)
                    {
                        _deathApplied = true;
                        // 숨은 채 죽으면 래그돌이 캐릭터 컨트롤러를 맡는다. 부활 때 래그돌이 다시 켠다.
                        _hiding = false;
                        _hidingExit = null;
                        _deathViewEndsAt = Time.unscaledTime + _deathViewSeconds;
                        SetCharacterVisible(true);
                        IsMoving = false;
                        IsSprinting = false;
                        _localDirection = NeutralDirection;
                        ApplyDirection(NeutralDirection);
                        _localAnimation = IdleAnimation;
                        ApplyAnimation(IdleAnimation);
                        if (IsSpawned)
                        {
                            _networkDirection.Value = NeutralDirection;
                            _networkAnimation.Value = IdleAnimation;
                        }

                        if (_moveToPlayerStartRoutine != null)
                        {
                            StopCoroutine(_moveToPlayerStartRoutine);
                            _moveToPlayerStartRoutine = null;
                        }
                    }

                    return;
                }

                if (_deathApplied)
                {
                    RecoverFromDeath();
                }

                if (!InputBlocked)
                {
                    if (!IsEmoting)
                    {
                        UpdateView();
                        SyncAimPitch();
                    }

                    if (!_hiding)
                    {
                        UpdateCrouchInput();
                    }
                }

                if (!_hiding)
                {
                    UpdateMovement();
                }

                UpdateAnimationState();
                if (!IsEmoting && Input.GetKeyDown(GameSettings.GetKey(GameControlAction.Interact)))
                {
                    if (!TryInteract())
                    {
                        KeyInteraction.TryExecuteInteractionKey(this, _playerCamera);
                    }
                }
            }
            else
            {
                UpdateHitReaction();
            }

            UpdateCrouchShape(IsCrouching);
        }

        private void LateUpdate()
        {
            if (HasInputAuthority && IsDead && _deathApplied)
            {
                UpdateSpectatorCamera();
            }

            // 래그돌은 몸의 SkinnedMeshRenderer를 모두 켜므로, 1인칭이 아닐 때 1인칭 전용 신발이 원래 신발과 겹치지 않게 다시 끈다.
            if (!_firstPersonBodyShown)
            {
                foreach (Renderer firstPersonOnly in _firstPersonOnlyRenderers)
                {
                    if (firstPersonOnly != null && firstPersonOnly.enabled)
                    {
                        firstPersonOnly.enabled = false;
                    }
                }
            }

            // 공중제비처럼 두 발이 뜨는 감정 표현도 있으므로 시작 전 높이를 유지한다.
            // 시체(래그돌)는 Animator를 끄고 물리가 뼈를 움직이므로 높이를 맞추면 몸 전체가 바닥 밑으로 끌려간다.
            if (
                _characterModel == null
                || _leftFoot == null
                || _rightFoot == null
                || _animator == null
                || !_animator.enabled
                || _emotes != null && _emotes.HoldsPose
            )
            {
                return;
            }

            float lowestFoot = Mathf.Min(
                transform.InverseTransformPoint(_leftFoot.position).y,
                transform.InverseTransformPoint(_rightFoot.position).y
            );

            // 발뒤꿈치를 들면 발목만 올라가므로 발끝 뼈도 바닥 기준으로 본다. 앉아 걷기·옆걸음에서 몸이 튀지 않는다.
            if (_leftToes != null && _rightToes != null)
            {
                float lowestToes = Mathf.Min(
                    transform.InverseTransformPoint(_leftToes.position).y,
                    transform.InverseTransformPoint(_rightToes.position).y
                );
                lowestFoot = Mathf.Min(lowestFoot, lowestToes + _toeBelowAnkle);
            }

            Vector3 modelPosition = _characterModel.transform.localPosition;
            modelPosition.y -= lowestFoot - _ankleAboveSole + _characterController.skinWidth;
            _characterModel.transform.localPosition = modelPosition;
        }

        private void OnActiveSceneChanged(Scene previousScene, Scene nextScene)
        {
            RestartPlayerStartSearch();
        }

        private void OnApplicationFocus(bool focused)
        {
            _hasFocus = focused;
            if (!focused)
            {
                _monsterViewRequiresRelease = true;
                if (IsSpectating)
                {
                    UpdateSpectatorCamera();
                }
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Changed -= OnHealthChanged;
            }

            StopMonsterSpectating();
            RestoreSpectatedModel();
        }

        private void UpdateSpectatorCamera()
        {
            if (_playerCamera == null)
            {
                return;
            }

            if (_spectatorCamera == null)
            {
                var cameraObject = new GameObject("SpectatorCamera");
                cameraObject.transform.SetParent(transform, false);
                cameraObject.transform.SetPositionAndRotation(
                    _playerCamera.transform.position,
                    _playerCamera.transform.rotation
                );
                _spectatorCamera = cameraObject.AddComponent<Camera>();
                _spectatorCamera.CopyFrom(_playerCamera);
                _spectatorCamera.fieldOfView = _defaultFieldOfView;
                _spectatorCamera.nearClipPlane = Mathf.Min(_playerCamera.nearClipPlane, 0.1f);
                cameraObject.tag = "MainCamera";
                SetLocalViewEnabled(false);
                cameraObject.AddComponent<AudioListener>();
            }

            if (_deathJumpscare != null && _deathJumpscare.IsPlaying)
            {
                _deathViewEndsAt = Mathf.Max(
                    _deathViewEndsAt,
                    Time.unscaledTime + _deathViewAfterJumpscareSeconds
                );
            }

            if (Time.unscaledTime < _deathViewEndsAt)
            {
                PositionSpectatorCamera(
                    this,
                    transform.position + Vector3.up * 0.8f,
                    Quaternion.Euler(90f, transform.eulerAngles.y, 0f)
                );
                return;
            }

            bool canLook = _hasFocus && !InputBlocked && Cursor.lockState == CursorLockMode.Locked;
            UpdateSpectatorView(
                canLook,
                Input.GetKey(GameSettings.GetKey(GameKeyAction.SpectatorMonster)),
                Input.GetKeyDown(GameSettings.GetKey(GameKeyAction.SpectatorPrevious)),
                Input.GetKeyDown(GameSettings.GetKey(GameKeyAction.SpectatorNext)),
                canLook ? Input.GetAxisRaw("Mouse X") * GameSettings.Current.MouseSensitivity : 0f
            );
        }

        private void UpdateSpectatorView(
            bool canLook,
            bool monsterHeld,
            bool previousPressed,
            bool nextPressed,
            float yawDelta
        )
        {
            if (!canLook)
            {
                _monsterViewRequiresRelease = true;
            }
            else if (!monsterHeld)
            {
                _monsterViewRequiresRelease = false;
            }
            else if (!_monsterViewRequiresRelease && TryPositionMonsterCamera())
            {
                return;
            }

            StopMonsterSpectating();
            if (_spectatedPlayer == null || !_spectatedPlayer.IsSpawned || _spectatedPlayer.IsDead)
            {
                SelectSpectatorTarget(forward: true);
            }
            else if (canLook && previousPressed)
            {
                SelectSpectatorTarget(forward: false);
            }
            else if (canLook && nextPressed)
            {
                SelectSpectatorTarget(forward: true);
            }

            if (_spectatedPlayer == null)
            {
                return;
            }

            if (canLook)
            {
                _spectatorYaw += yawDelta;
            }

            var focus = _spectatedPlayer.transform.position + Vector3.up * _spectatorFocusHeight;
            var rotation = Quaternion.Euler(
                _spectatorPitch,
                _spectatedPlayer.transform.eulerAngles.y + _spectatorYaw,
                0f
            );
            PositionSpectatorCamera(_spectatedPlayer, focus, rotation);
        }

        private bool TryPositionMonsterCamera()
        {
            if (_spectatedMonster == null || !_spectatedMonster.IsSpawned)
            {
                StopMonsterSpectating();
                _spectatedMonster = null;
                _monsterVision = null;
                var network = NetworkManager.Singleton;
                if (network == null || network.SpawnManager == null)
                {
                    return false;
                }

                foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
                {
                    if (spawned.TryGetComponent<MonsterVentSync>(out var monster))
                    {
                        _spectatedMonster = monster;
                        _monsterVision = monster.GetComponent<MonsterVision>();
                        break;
                    }
                }
            }

            // MonsterBrain.IsInVent는 서버 전용이다. 관전은 모든 피어에 동기화된 값만 읽는다.
            if (
                _spectatedMonster == null
                || !_spectatedMonster.IsSpawned
                || _spectatedMonster.IsInVent
                || _monsterVision == null
            )
            {
                return false;
            }

            var eye = _monsterVision.EyePosition;
            int count = Physics.OverlapSphereNonAlloc(
                eye,
                0.12f,
                _monsterViewObstructions,
                ~0,
                QueryTriggerInteraction.Ignore
            );
            // 버퍼가 가득 찼거나 눈 위치가 벽 안이면 생존자 관전으로 돌아간다.
            if (count == _monsterViewObstructions.Length)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                var obstruction = _monsterViewObstructions[i];
                if (
                    obstruction.GetComponentInParent<MonsterVentSync>() != _spectatedMonster
                    && obstruction.GetComponentInParent<FirstPersonPlayerController>() == null
                )
                {
                    return false;
                }
            }

            if (!IsSpectatingMonster)
            {
                _viewBeforeMonsterPosition = _spectatorCamera.transform.position;
                _viewBeforeMonsterRotation = _spectatorCamera.transform.rotation;
                RestoreSpectatedModel();
                _monsterViewRenderers = _spectatedMonster.GetComponentsInChildren<Renderer>(true);
                _monsterRenderingWasOff = new bool[_monsterViewRenderers.Length];
                for (int i = 0; i < _monsterViewRenderers.Length; i++)
                {
                    _monsterRenderingWasOff[i] = _monsterViewRenderers[i].forceRenderingOff;
                    _monsterViewRenderers[i].forceRenderingOff = true;
                }
            }

            // 보간하지 않아 환풍구 순간이동 뒤에도 두 위치 사이로 카메라가 지나가지 않는다.
            _spectatorCamera.transform.SetPositionAndRotation(
                eye,
                _spectatedMonster.transform.rotation
            );
            IsSpectatingMonster = true;
            return true;
        }

        private void StopMonsterSpectating()
        {
            if (IsSpectatingMonster && _spectatorCamera != null)
            {
                _spectatorCamera.transform.SetPositionAndRotation(
                    _viewBeforeMonsterPosition,
                    _viewBeforeMonsterRotation
                );
            }

            if (_monsterViewRenderers != null)
            {
                for (int i = 0; i < _monsterViewRenderers.Length; i++)
                {
                    if (_monsterViewRenderers[i] != null)
                    {
                        _monsterViewRenderers[i].forceRenderingOff = _monsterRenderingWasOff[i];
                    }
                }
            }

            _monsterViewRenderers = null;
            _monsterRenderingWasOff = null;
            IsSpectatingMonster = false;
        }

        private void PositionSpectatorCamera(
            FirstPersonPlayerController subject,
            Vector3 focus,
            Quaternion rotation
        )
        {
            var offset = rotation * Vector3.back * _spectatorDistance;
            float distance = offset.magnitude;
            // 플레이어 충돌체를 제외하고 벽 앞까지만 카메라를 둔다.
            int hitCount = Physics.SphereCastNonAlloc(
                focus,
                0.2f,
                offset.normalized,
                _spectatorHits,
                distance,
                ~0,
                QueryTriggerInteraction.Ignore
            );
            for (int i = 0; i < hitCount; i++)
            {
                var hit = _spectatorHits[i];
                if (hit.collider.GetComponentInParent<FirstPersonPlayerController>() == null)
                {
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.05f));
                }
            }

            if (distance < 1f && _hiddenSpectatorModel == null)
            {
                subject.SetCharacterVisible(false);
                _hiddenSpectatorModel = subject;
            }
            else if (distance >= 1f)
            {
                RestoreSpectatedModel();
            }

            _spectatorCamera.transform.SetPositionAndRotation(
                focus + offset.normalized * distance,
                rotation
            );
        }

        private void SelectSpectatorTarget(bool forward)
        {
            RestoreSpectatedModel();
            var network = NetworkManager.Singleton;
            if (network == null || network.SpawnManager == null)
            {
                _spectatedPlayer = null;
                return;
            }

            ulong previousId =
                _spectatedPlayer != null ? _spectatedPlayer.OwnerClientId : OwnerClientId;
            FirstPersonPlayerController first = null;
            FirstPersonPlayerController next = null;
            foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
            {
                if (!spawned.IsPlayerObject || spawned.OwnerClientId == OwnerClientId)
                {
                    continue;
                }

                var player = spawned.GetComponent<FirstPersonPlayerController>();
                if (player == null || player.IsDead)
                {
                    continue;
                }

                if (forward)
                {
                    if (first == null || player.OwnerClientId < first.OwnerClientId)
                    {
                        first = player;
                    }

                    if (
                        player.OwnerClientId > previousId
                        && (next == null || player.OwnerClientId < next.OwnerClientId)
                    )
                    {
                        next = player;
                    }
                }
                else
                {
                    if (first == null || player.OwnerClientId > first.OwnerClientId)
                    {
                        first = player;
                    }

                    if (
                        player.OwnerClientId < previousId
                        && (next == null || player.OwnerClientId > next.OwnerClientId)
                    )
                    {
                        next = player;
                    }
                }
            }

            _spectatedPlayer = next != null ? next : first;
            if (_spectatedPlayer != null)
            {
                _spectatorYaw = 0f;
            }
        }

        // 재세동기로 부활하면 관전 카메라를 치우고 1인칭 시점·몸 표시를 사망 전처럼 되돌린다(S15P31E107-432).
        private void RecoverFromDeath()
        {
            _deathApplied = false;
            StopMonsterSpectating();
            RestoreSpectatedModel();
            if (_spectatorCamera != null)
            {
                Destroy(_spectatorCamera.gameObject);
                _spectatorCamera = null;
            }

            SetLocalViewEnabled(true);
            SetCharacterVisible(false);
        }

        private void RestoreSpectatedModel()
        {
            if (_hiddenSpectatorModel != null)
            {
                _hiddenSpectatorModel.SetCharacterVisible(true);
                _hiddenSpectatorModel = null;
            }
        }

        private void ConfigureLocalPlayer()
        {
            SetLocalViewEnabled(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void SetLocalViewEnabled(bool enabled)
        {
            if (_playerCamera == null)
            {
                return;
            }

            _playerCamera.enabled = enabled;
            var listener = _playerCamera.GetComponent<AudioListener>();
            if (listener != null)
            {
                listener.enabled = enabled;
            }
        }

        public void ShareEmote(byte emote)
        {
            if (IsSpawned && IsOwner)
            {
                _networkEmote.Value = emote;
            }
        }

        private void OnEmoteChanged(byte previousValue, byte currentValue)
        {
            if (!IsOwner)
            {
                _emotes?.Apply(currentValue);
            }
        }

        // 내 몸은 1인칭에서 1인칭 전용 신발만 남기고 숨기며, 감정 표현의 3인칭 카메라에서는 원래 전신이 보인다.
        // 관전 중 가까이 붙은 다른 플레이어 모델은 내 것이 아니므로 신발까지 전부 숨긴다.
        public void SetCharacterVisible(bool visible)
        {
            if (_characterRenderers == null)
            {
                return;
            }

            _firstPersonBodyShown = !visible && HasInputAuthority;
            for (int i = 0; i < _characterRenderers.Length; i++)
            {
                Renderer characterRenderer = _characterRenderers[i];
                bool firstPersonOnly =
                    System.Array.IndexOf(_firstPersonOnlyRenderers, characterRenderer) >= 0;
                characterRenderer.enabled = _firstPersonBodyShown
                    ? firstPersonOnly
                    : visible && !firstPersonOnly;
                // 1인칭 손전등 빛은 카메라 바로 앞에서 켜지므로 1인칭 신발이 그림자를 드리우지 않게 한다.
                characterRenderer.shadowCastingMode = firstPersonOnly
                    ? ShadowCastingMode.Off
                    : _characterShadowModes[i];
            }
        }

        private void UpdateView()
        {
            if (_cameraPivot == null || Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            float sensitivity = GameSettings.Current.MouseSensitivity;
            float yawDelta = Input.GetAxisRaw("Mouse X") * sensitivity;
            float pitchDelta = Input.GetAxisRaw("Mouse Y") * sensitivity;

            transform.Rotate(Vector3.up, yawDelta, Space.Self);
            float minimum = _hiding ? -_hidingPitchLimit : _minimumPitch;
            float maximum = _hiding ? _hidingPitchLimit : _maximumPitch;
            _pitch = Mathf.Clamp(_pitch - pitchDelta, minimum, maximum);
            _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        // 숨는 곳 안으로 들어간다. 눈(카메라)이 eyePosition에 오도록 몸을 옮기고 충돌을 끈다.
        // 좌우는 다 돌아보되 위아래는 pitchLimit도까지만 본다. 숨는 곳이 소유자 피어에서 부른다.
        // exitTarget은 안에서 E를 눌렀을 때 고를 대상이다. 눈이 통 벽 안쪽에 붙어 일반 대상 판정이 통을 못 고른다.
        public void BeginHiding(Vector3 eyePosition, float pitchLimit, Collider exitTarget)
        {
            if (_hiding || IsDead)
            {
                return;
            }

            _hiding = true;
            _hidingPitchLimit = pitchLimit;
            _hidingExit = exitTarget;
            _crouchRequested = false;
            _localCrouching = false;
            if (IsSpawned)
            {
                _networkCrouching.Value = false;
            }

            IsMoving = false;
            IsSprinting = false;
            _localDirection = NeutralDirection;
            ApplyDirection(NeutralDirection);
            if (IsSpawned)
            {
                _networkDirection.Value = NeutralDirection;
            }

            _characterController.enabled = false;
            float eyeHeight =
                _playerCamera != null
                    ? _playerCamera.transform.position.y - transform.position.y
                    : _standingHeight;
            transform.position = new Vector3(
                eyePosition.x,
                eyePosition.y - eyeHeight,
                eyePosition.z
            );
            _verticalVelocity = 0f;
            _pitch = Mathf.Clamp(_pitch, -pitchLimit, pitchLimit);
            if (_cameraPivot != null)
            {
                _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        // 숨는 곳에서 나와 standPosition에 선다. 죽어서 끝난 경우에는 래그돌이 몸을 맡으므로 옮기지 않는다.
        public void EndHiding(Vector3 standPosition)
        {
            if (!_hiding)
            {
                return;
            }

            _hiding = false;
            _hidingExit = null;
            if (IsDead)
            {
                return;
            }

            transform.position = standPosition;
            _characterController.enabled = true;
            _verticalVelocity = 0f;
        }

        private void SyncAimPitch()
        {
            if (
                !IsSpawned
                || !IsOwner
                || IsDead
                || NetworkManager == null
                || !NetworkManager.IsListening
                || Time.unscaledTime < _nextAimPitchSendTime
            )
            {
                return;
            }

            float pitch = ClampAimPitch(_pitch);
            float threshold = Mathf.Max(0f, _aimSyncThreshold);
            if (
                pitch == _networkAimPitch.Value
                || Mathf.Abs(pitch - _networkAimPitch.Value) < threshold
            )
            {
                return;
            }

            _nextAimPitchSendTime = Time.unscaledTime + Mathf.Max(0.01f, _aimSyncInterval);
            _networkAimPitch.Value = pitch;
        }

        private float ClampAimPitch(float pitch)
        {
            float finitePitch = float.IsNaN(pitch) || float.IsInfinity(pitch) ? 0f : pitch;
            return Mathf.Clamp(finitePitch, _minimumPitch, _maximumPitch);
        }

        private void OnAimPitchChanged(float previousPitch, float currentPitch)
        {
            if (!IsOwner)
            {
                ApplyAimPitch(currentPitch);
            }
        }

        private void ApplyAimPitch(float pitch)
        {
            if (_cameraPivot == null)
            {
                return;
            }

            _pitch = ClampAimPitch(pitch);
            _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        public bool TryInteract()
        {
            var heldPanel = SwitchboardPanel.FindHeldPanel(this);
            if (heldPanel != null)
            {
                heldPanel.InteractHeld(this);
                return true;
            }

            // 안내가 가리키는 대상을 먼저 실행하고, 없을 때만 발밑 시체를 잡는다.
            // 끌던 시체가 있으면 E는 내려놓기가 먼저다.
            if (!_isCarryingCorpse && TryInteractAimed())
            {
                return true;
            }

            PlayerHealth nearbyCorpse = FindNearbyCorpse();
            if (nearbyCorpse != null)
            {
                nearbyCorpse.Interact(this);
                return true;
            }

            return TryInteractAimed();
        }

        private bool TryInteractAimed()
        {
            var interactable = FindInteractable();
            if (interactable == null)
            {
                return false;
            }

            interactable.Interact(this);
            return true;
        }

        public void SetCorpseDragging(bool dragging, Transform grip = null)
        {
            _isCarryingCorpse = dragging;
            _corpseCarryGrip = dragging ? grip : null;
            if (_animator == null)
            {
                return;
            }

            // 다리는 이동 모션을 따르고 팔만 운반 클립 끝 자세로 고정한다.
            int carryLayer = _animator.GetLayerIndex(CorpseCarryLayerName);
            if (carryLayer >= 0)
            {
                _animator.SetLayerWeight(carryLayer, dragging && !IsDead ? 1f : 0f);
                if (dragging)
                {
                    _animator.Play(_corpseCarryHoldState, carryLayer, 1f);
                }
            }

            if (IsDead)
            {
                return;
            }

            if (dragging)
            {
                _animator.CrossFade(GetCarryState(_localAnimation), 0.12f);
            }
            else
            {
                _animator.CrossFade(GetLocomotionState(_localAnimation), 0.12f);
                ApplyAnimation(_localAnimation);
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null)
            {
                return;
            }

            float weight = _isCarryingCorpse && _corpseCarryGrip != null && !IsDead ? 1f : 0f;
            _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, weight);
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, weight);
            if (weight <= 0f)
            {
                return;
            }

            Vector3 center = _corpseCarryGrip.position;
            Vector3 separation = transform.right * 0.11f;
            _animator.SetIKPosition(AvatarIKGoal.LeftHand, center - separation);
            _animator.SetIKPosition(AvatarIKGoal.RightHand, center + separation);
        }

        private PlayerHealth FindNearbyCorpse()
        {
            if (!HasInputAuthority || IsDead || InputBlocked)
            {
                return null;
            }

            int count = Physics.OverlapSphereNonAlloc(
                transform.position + Vector3.up * 0.9f,
                NearbyCorpseInteractionRadius,
                _nearbyCorpseBuffer,
                ~0,
                QueryTriggerInteraction.Collide
            );
            PlayerHealth closest = null;
            float closestDistance = float.PositiveInfinity;
            for (int index = 0; index < count; index++)
            {
                Collider candidateCollider = _nearbyCorpseBuffer[index];
                PlayerHealth candidate = candidateCollider.GetComponentInParent<PlayerHealth>();
                // 끌던 시체가 아니면 발밑 가까이 있을 때만 바라보지 않고 잡는다.
                if (
                    candidate == null
                    || !candidate.CanInteract(this)
                    || (candidate.DraggerClientId != OwnerClientId && !candidate.IsUnderfoot(this))
                )
                {
                    continue;
                }

                float distance = (
                    candidateCollider.ClosestPoint(transform.position) - transform.position
                ).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closest = candidate;
                    closestDistance = distance;
                }
            }

            return closest;
        }

        private void OnHealthChanged()
        {
            if (_health == null)
            {
                return;
            }

            bool revived = _wasDead && !_health.IsDead;
            if (revived)
            {
                PlayReviveGetUp();
            }
            else if (_health.Hits > _lastPresentedHits && !_health.IsDead)
            {
                PlayHitReaction();
            }

            _lastPresentedHits = _health.Hits;
            _wasDead = _health.IsDead;
            if (_health.IsDead)
            {
                _hitReactionPlaying = false;
                _reviveGetUpPlaying = false;
                SetCorpseDragging(false);
            }
        }

        private void PlayHitReaction()
        {
            _hitReactionUntil = Time.time + HitReactionSeconds;
            _hitReactionPlaying = true;
            _reviveGetUpPlaying = false;
            _animator?.CrossFade(_hitReactionState, 0.05f);
        }

        private void PlayReviveGetUp()
        {
            if (_animator == null)
            {
                return;
            }

            _hitReactionUntil = Time.time;
            _hitReactionPlaying = true;
            _reviveGetUpPlaying = true;
            _reviveGetUpStarted = false;
            _animator.CrossFade(_reviveGetUpState, 0.05f);
        }

        public IInteractable FindInteractable()
        {
            var target = FindInteractionCollider();
            var interactable = target != null ? target.GetComponentInParent<IInteractable>() : null;
            return interactable != null && interactable.CanInteract(this) ? interactable : null;
        }

        public bool HasInteractionTarget()
        {
            return SwitchboardPanel.FindHeldPanel(this) != null
                || FindNearbyCorpse() != null
                || FindInteractable() != null;
        }

        public Collider FindInteractionCollider()
        {
            if (
                !HasInputAuthority
                || IsDead
                || InputBlocked
                || Cursor.lockState != CursorLockMode.Locked
                || _playerCamera == null
                || !_playerCamera.isActiveAndEnabled
            )
            {
                return null;
            }

            // 숨어 있는 동안 E와 안내는 숨은 곳(나오기)만 가리킨다.
            if (_hiding && _hidingExit != null)
            {
                return _hidingExit;
            }

            return _interactionTargeting.FindTarget(this, _playerCamera);
        }

        private void UpdateMovement()
        {
            float horizontal = ReadAxis(GameControlAction.MoveLeft, GameControlAction.MoveRight);
            float vertical = ReadAxis(
                GameControlAction.MoveBackward,
                GameControlAction.MoveForward
            );
            var input = Vector2.ClampMagnitude(new Vector2(horizontal, vertical), 1f);

            byte direction = (byte)(
                (Mathf.RoundToInt(input.y) + 1) * 3 + Mathf.RoundToInt(input.x) + 1
            );
            if (direction != _localDirection)
            {
                _localDirection = direction;
                ApplyDirection(direction);
                if (IsSpawned)
                {
                    _networkDirection.Value = direction;
                }
            }

            IsMoving = input.sqrMagnitude > 0f;
            bool sprintHeld =
                !InputBlocked && Input.GetKey(GameSettings.GetKey(GameControlAction.Sprint));
            UpdateSprintExhaustion(sprintHeld);
            IsSprinting =
                !IsCrouching && IsMoving && sprintHeld && !_sprintExhausted && CurrentStamina > 0f;
            float speed = _walkSpeed;
            if (IsCrouching)
            {
                speed = _crouchSpeed;
            }
            else if (IsSprinting)
            {
                speed = _sprintSpeed;
            }

            if (_isCarryingCorpse)
            {
                speed *= CorpseCarrySpeedMultiplier;
            }

            Vector3 horizontalVelocity =
                (transform.right * input.x + transform.forward * input.y) * speed;

            if (_characterController.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            _verticalVelocity += _gravity * Time.deltaTime;
            Vector3 velocity = horizontalVelocity + Vector3.up * _verticalVelocity;
            Vector3 beforeMove = transform.position;
            _characterController.Move(velocity * Time.deltaTime);
            Vector3 displacement = transform.position - beforeMove;
            if (IsMoving || displacement.sqrMagnitude > MinimumHorizontalDisplacementSqr)
            {
                NudgeNearbyCorpses();
            }
            Vector3 horizontalDisplacement = Vector3.ProjectOnPlane(displacement, Vector3.up);
            if (
                IsSprinting
                && horizontalDisplacement.sqrMagnitude <= MinimumHorizontalDisplacementSqr
            )
            {
                IsSprinting = false;
            }

            UpdateStamina();
            UpdateMovementNoise(displacement);
        }

        private void NudgeNearbyCorpses()
        {
            if (Time.time < _nextCorpseNudgeTime)
            {
                return;
            }

            _nextCorpseNudgeTime = Time.time + CorpseNudgeInterval;
            int count = Physics.OverlapSphereNonAlloc(
                transform.position + Vector3.up * 0.2f,
                CorpseKickRadius,
                _nearbyCorpseBuffer,
                ~0,
                QueryTriggerInteraction.Collide
            );
            for (int index = 0; index < count; index++)
            {
                PlayerRagdoll corpse = _nearbyCorpseBuffer[index]
                    .GetComponentInParent<PlayerRagdoll>();
                if (corpse != null && corpse.gameObject != gameObject)
                {
                    corpse.TryNudgeAside(transform.position, transform.right);
                }
            }
        }

        private void UpdateSprintExhaustion(bool sprintHeld)
        {
            if (!_sprintExhausted)
            {
                return;
            }

            if (!sprintHeld)
            {
                _sprintReleasedAfterExhaustion = true;
                return;
            }

            if (_sprintReleasedAfterExhaustion && CurrentStamina >= _minimumStaminaToResume)
            {
                _sprintExhausted = false;
                _sprintReleasedAfterExhaustion = false;
            }
        }

        private void UpdateStamina()
        {
            if (IsSprinting)
            {
                _lastSprintTime = Time.time;
            }
            else if (Time.time - _lastSprintTime >= _capRecoveryDelay)
            {
                _staminaCap = Mathf.Min(1f, _staminaCap + _capRecoveryPerSecond * Time.deltaTime);
            }

            float change = IsSprinting
                ? -_staminaDrainPerSecond * Time.deltaTime
                : _staminaRecoveryPerSecond * Time.deltaTime;
            float nextStamina = Mathf.Clamp(CurrentStamina + change, 0f, MaximumStamina);
            SetCurrentStamina(nextStamina);

            if (!IsSprinting || nextStamina > 0f)
            {
                return;
            }

            IsSprinting = false;
            _sprintExhausted = true;
            _sprintReleasedAfterExhaustion = false;
            _staminaCap = Mathf.Max(_minimumStaminaCap, _staminaCap - _exhaustionCapPenalty);
        }

        // SpiderCrab 거미줄을 밟으면 소유자 쪽에서 부른다(S15P31E107-582). 지금 스태미나만 0으로 만든다.
        // 달리기는 멈추고, 달리다 바닥났을 때처럼 키를 뗐다가 회복 기준까지 차야 다시 달린다.
        // 달리기 탈진과 달리 최대치 페널티(_staminaCap)는 깎지도 되돌리지도 않는다. 회복은 기존 UpdateStamina가 맡는다.
        public void DepleteStamina()
        {
            if (!HasInputAuthority)
            {
                return;
            }

            SetCurrentStamina(0f);
            IsSprinting = false;
            _sprintExhausted = true;
            _sprintReleasedAfterExhaustion = false;
        }

        private void SetCurrentStamina(float stamina)
        {
            _localStamina = stamina;
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            // 로컬 HUD와 달리기는 정확한 값을 쓰고, 원격에는 1% 단위 변화만 보낸다.
            float syncedStamina = stamina;
            if (stamina > 0f && stamina < _maximumStamina)
            {
                float percent = Mathf.Round(stamina / _maximumStamina * 100f);
                syncedStamina = Mathf.Clamp(percent, 1f, 99f) / 100f * _maximumStamina;
            }
            if (_networkStamina.Value != syncedStamina)
            {
                _networkStamina.Value = syncedStamina;
            }
        }

        private void UpdateMovementNoise(Vector3 displacement)
        {
            if (!IsSpawned || !IsMoving || IsCrouching || !_characterController.isGrounded)
            {
                _distanceSinceNoise = 0f;
                return;
            }

            if (_lastNoiseWasSprint != IsSprinting)
            {
                _distanceSinceNoise = 0f;
                _lastNoiseWasSprint = IsSprinting;
            }

            displacement.y = 0f;
            _distanceSinceNoise += displacement.magnitude;
            float interval = IsSprinting ? RunNoiseDistance : WalkNoiseDistance;
            if (_distanceSinceNoise < interval)
            {
                return;
            }

            _distanceSinceNoise %= interval;
            EmitMovementNoiseRpc(IsSprinting);
        }

        // 자기 캐릭터 주인만 보낼 수 있고, 서버는 정상 걸음보다 잦은 요청을 버린다(다른 사람 위치에 가짜 소음 방지).
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void EmitMovementNoiseRpc(bool sprinting)
        {
            if (
                IsDead
                || _monsterSettings == null
                || Time.time - _lastMovementNoiseTime < MinMovementNoiseInterval
            )
            {
                return;
            }

            _lastMovementNoiseTime = Time.time;

            Vector3 position = transform.position;
            NoiseEvents.Emit(
                sprinting ? NoiseType.Run : NoiseType.Walk,
                position,
                _monsterSettings.FloorOf(position)
            );
        }

        private void UpdateCrouchInput()
        {
            _crouchKey = GameSettings.GetKey(GameControlAction.Crouch);
            if (GameSettings.Current.ToggleCrouch)
            {
                if (Input.GetKeyDown(_crouchKey))
                {
                    _crouchRequested = !_crouchRequested;
                }
            }
            else
            {
                _crouchRequested = Input.GetKey(_crouchKey);
            }

            bool nextCrouching = _crouchRequested || (IsCrouching && !CanStand());
            if (nextCrouching == IsCrouching)
            {
                return;
            }

            _localCrouching = nextCrouching;
            if (IsSpawned)
            {
                _networkCrouching.Value = nextCrouching;
            }
        }

        private bool CanStand()
        {
            float radius = _characterController.radius * 0.95f;
            Vector3 bottom = transform.position + Vector3.up * (_crouchingHeight - radius);
            Vector3 top = transform.position + Vector3.up * (_standingHeight - radius);
            int hitCount = Physics.OverlapCapsuleNonAlloc(
                bottom,
                top,
                radius,
                _obstructionBuffer,
                _standingObstructionMask,
                QueryTriggerInteraction.Ignore
            );

            if (hitCount == _obstructionBuffer.Length)
            {
                return false;
            }

            for (int index = 0; index < hitCount; index++)
            {
                Collider obstruction = _obstructionBuffer[index];
                if (obstruction != null && obstruction.transform.root != transform)
                {
                    return false;
                }
            }

            return true;
        }

        private void UpdateCrouchShape(bool crouching)
        {
            float targetHeight = crouching ? _crouchingHeight : _standingHeight;
            float targetCameraHeight = crouching ? _crouchingCameraHeight : _standingCameraHeight;
            float transition = _crouchTransitionSpeed * Time.deltaTime;

            float height = _characterController.height;
            float nextHeight = Mathf.MoveTowards(height, targetHeight, transition);
            if (height != nextHeight)
            {
                _characterController.height = nextHeight;
                height = _characterController.height;
            }
            Vector3 center = Vector3.up * (height * 0.5f);
            if (_characterController.center != center)
            {
                _characterController.center = center;
            }

            if (_cameraPivot != null)
            {
                Vector3 cameraPosition = _cameraPivot.localPosition;
                float nextCameraHeight = Mathf.MoveTowards(
                    cameraPosition.y,
                    targetCameraHeight,
                    transition
                );
                if (cameraPosition.y != nextCameraHeight)
                {
                    cameraPosition.y = nextCameraHeight;
                    _cameraPivot.localPosition = cameraPosition;
                }
            }
        }

        private void ApplyCrouchImmediately(bool crouching)
        {
            float height = crouching ? _crouchingHeight : _standingHeight;
            _characterController.height = height;
            _characterController.center = Vector3.up * (height * 0.5f);

            if (_cameraPivot != null)
            {
                Vector3 cameraPosition = _cameraPivot.localPosition;
                cameraPosition.y = crouching ? _crouchingCameraHeight : _standingCameraHeight;
                _cameraPivot.localPosition = cameraPosition;
            }
        }

        private void UpdateAnimationState()
        {
            if (UpdateHitReaction())
            {
                return;
            }

            byte nextAnimation = IdleAnimation;
            if (IsCrouching)
            {
                nextAnimation = IsMoving ? CrouchWalkAnimation : CrouchIdleAnimation;
            }
            else if (IsSprinting)
            {
                nextAnimation = RunAnimation;
            }
            else if (IsMoving)
            {
                nextAnimation = WalkAnimation;
            }
            if (nextAnimation == _localAnimation)
            {
                return;
            }

            _localAnimation = nextAnimation;
            ApplyAnimation(nextAnimation);
            if (IsSpawned)
            {
                _networkAnimation.Value = nextAnimation;
            }

            if (_isCarryingCorpse && _animator != null)
            {
                _animator.CrossFade(GetCarryState(nextAnimation), 0.12f);
            }
        }

        // 피격 모션 상태에는 나가는 전이가 없어서, 끝나면 모든 피어에서 현재 이동 상태로 직접 되돌린다.
        // 되돌리지 않으면 다른 플레이어 화면에서 피격 마지막 자세로 멈춘 채 미끄러진다.
        private bool UpdateHitReaction()
        {
            if (!_hitReactionPlaying)
            {
                return false;
            }

            if (_reviveGetUpPlaying)
            {
                AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
                if (state.shortNameHash == _reviveGetUpState)
                {
                    _reviveGetUpStarted = true;
                    if (state.normalizedTime < 1f)
                    {
                        return true;
                    }
                }
                else if (!_reviveGetUpStarted)
                {
                    return true;
                }

                _reviveGetUpPlaying = false;
            }

            if (Time.time < _hitReactionUntil)
            {
                return true;
            }

            _hitReactionPlaying = false;
            _animator?.CrossFade(
                _isCarryingCorpse
                    ? GetCarryState(_localAnimation)
                    : GetLocomotionState(_localAnimation),
                0.12f
            );
            return false;
        }

        // 운반 클립은 한 번 재생되고 멈추는 자세라 이동 중에는 일반 이동 모션을 쓰고 손은 IK로 시체를 잡는다.
        private static int GetCarryState(byte animation)
        {
            return animation == IdleAnimation ? _corpseCarryState : GetLocomotionState(animation);
        }

        private static int GetLocomotionState(byte animation)
        {
            return animation switch
            {
                WalkAnimation => _walkState,
                RunAnimation => _runState,
                CrouchIdleAnimation => _crouchingIdleState,
                CrouchWalkAnimation => _crouchWalkState,
                _ => _idleState,
            };
        }

        private void OnCrouchingChanged(bool previousValue, bool currentValue)
        {
            _localCrouching = currentValue;
            if (_monsterTarget != null)
            {
                _monsterTarget.IsCrouching = currentValue;
            }

            if (_animator != null)
            {
                _animator.SetBool(_isCrouchingParameter, currentValue);
            }
        }

        private void OnAnimationChanged(byte previousValue, byte currentValue)
        {
            _localAnimation = currentValue;
            ApplyAnimation(currentValue);
            // 운반 상태에는 나가는 전이가 없어서, 원격 피어도 이동 값이 바뀔 때 직접 상태를 바꿔야 걷는다.
            if (
                _isCarryingCorpse
                && !HasInputAuthority
                && !_hitReactionPlaying
                && _animator != null
            )
            {
                _animator.CrossFade(GetCarryState(currentValue), 0.12f);
            }
        }

        private void OnDirectionChanged(byte previousValue, byte currentValue)
        {
            _localDirection = currentValue;
            ApplyDirection(currentValue);
        }

        private void ApplyDirection(byte direction)
        {
            if (_animator == null)
            {
                return;
            }

            _animator.SetFloat(_moveXParameter, direction % 3 - 1);
            _animator.SetFloat(_moveYParameter, direction / 3 - 1);
        }

        private void ApplyAnimation(byte animation)
        {
            if (_animator == null)
            {
                return;
            }

            _animator.SetBool(
                _isMovingParameter,
                animation == WalkAnimation
                    || animation == RunAnimation
                    || animation == CrouchWalkAnimation
            );
            _animator.SetBool(_isSprintingParameter, animation == RunAnimation);
            _animator.SetBool(
                _isCrouchingParameter,
                animation == CrouchIdleAnimation || animation == CrouchWalkAnimation
            );
        }

        private static float ReadAxis(GameControlAction negative, GameControlAction positive)
        {
            float value = 0f;
            if (InputBlocked)
            {
                return value;
            }

            if (Input.GetKey(GameSettings.GetKey(negative)))
            {
                value -= 1f;
            }

            if (Input.GetKey(GameSettings.GetKey(positive)))
            {
                value += 1f;
            }

            return value;
        }

        private void RestartPlayerStartSearch()
        {
            if (_moveToPlayerStartRoutine != null)
            {
                StopCoroutine(_moveToPlayerStartRoutine);
            }

            _moveToPlayerStartRoutine = StartCoroutine(MoveToPlayerStartWhenReady());
        }

        private IEnumerator MoveToPlayerStartWhenReady()
        {
            for (int frame = 0; frame < PlayerStartWaitFrames; frame++)
            {
                var playerStart = GameObject.Find(PlayerStartName);
                if (playerStart != null)
                {
                    MoveToPlayerStart(playerStart.transform);
                    _moveToPlayerStartRoutine = null;
                    yield break;
                }

                yield return null;
            }

            _moveToPlayerStartRoutine = null;
        }

        private void MoveToPlayerStart(Transform playerStart)
        {
            _characterController.enabled = false;
            transform.SetPositionAndRotation(
                playerStart.position + GetSpawnOffset(playerStart),
                playerStart.rotation
            );
            _characterController.enabled = true;
            _verticalVelocity = 0f;
        }

        private Vector3 GetSpawnOffset(Transform playerStart)
        {
            if (!IsSpawned)
            {
                return Vector3.zero;
            }

            int index = (int)(OwnerClientId % (ulong)NetworkSession.MaxPlayers);
            int column = index % 2;
            int row = index / 2;
            var localOffset = new Vector3((column - 0.5f) * 1.2f, 0f, -row * 1.2f);
            return playerStart.rotation * localOffset;
        }
    }
}
