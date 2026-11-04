using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Player
{
    // 감정 표현을 재생한다. 모든 피어의 플레이어에 붙고, 내 플레이어만 선택 휠(기본 T)을 열고 3인칭 카메라로 자기 모습을 본다.
    // 재생 중인 감정 표현은 FirstPersonPlayerController의 네트워크 변수로 다른 피어에 전달한다(0은 없음, 1부터 Catalog 순서).
    // 동작은 NetworkPlayer.controller의 Emote 레이어(전신 Override)에 Catalog의 State와 같은 이름으로 있다.
    public sealed class PlayerEmotes : MonoBehaviour
    {
        public const byte None = 0;
        public const string WheelAction = "emote.wheel";
        private const string LayerName = "Emote";
        private const string EmptyStateName = "Empty";

        // 감정 표현으로 들어가고 빠지는 시간(초).
        private const float BlendSeconds = 0.25f;

        // 3인칭 카메라. 앞쪽 비스듬히에서 시작해 손짓과 얼굴이 보인다.
        private const float CameraDistance = 2.6f;
        private const float CameraFocusHeight = 1.2f;
        private const float CameraRadius = 0.2f;
        private const float StartYaw = 150f;
        private const float StartPitch = 12f;
        private const float MinimumPitch = -20f;
        private const float MaximumPitch = 60f;

        // 휠에서 위부터 시계 방향 순서다. 순서가 네트워크 값이므로 중간에 끼우지 않고 뒤에 추가한다.
        public static readonly Emote[] Catalog =
        {
            new Emote("Wave", "emoteWave"),
            new Emote("Point", "emotePoint"),
            new Emote("Beckon", "emoteBeckon"),
            new Emote("Cheer", "emoteCheer"),
            new Emote("Backflip", "emoteBackflip"),
            new Emote("Capoeira", "emoteCapoeira"),
            new Emote("Spin", "emoteSpin"),
            new Emote("Dance", "emoteDance"),
            new Emote("Shush", "emoteShush"),
        };

        private FirstPersonPlayerController _player;
        private Animator _animator;
        private Transform _camera;
        private EmoteWheel _wheel;
        private int _layer = -1;
        private int _emptyState;
        private int _playingState;
        private byte _playing;
        private float _weight;
        private bool _thirdPerson;
        private Vector3 _cameraPosition;
        private Quaternion _cameraRotation;
        private float _orbitYaw;
        private float _orbitPitch;

        public bool IsPlaying => _playing != None;

        // 빠지는 동안에도 감정 표현 자세가 섞여 있다.
        public bool HoldsPose => _weight > 0f;

        public void Bind(FirstPersonPlayerController player, Animator animator, Camera view)
        {
            _player = player;
            _animator = animator;
            _camera = view != null ? view.transform : null;
            _layer = animator.GetLayerIndex(LayerName);
            _emptyState = Animator.StringToHash(EmptyStateName);
        }

        // 내가 고른 값과 다른 피어에서 받은 값 모두 여기로 재생한다.
        public void Apply(byte emote)
        {
            _playing = emote <= Catalog.Length ? emote : None;
            if (_playing == None || _layer < 0)
            {
                return;
            }

            _playingState = Animator.StringToHash(Catalog[_playing - 1].State);
            _animator.CrossFadeInFixedTime(_playingState, BlendSeconds, _layer, 0f);
        }

        private void Update()
        {
            if (_layer < 0)
            {
                return;
            }

            if (_player.HasInputAuthority)
            {
                UpdateLocalInput();
            }

            _weight = Mathf.MoveTowards(
                _weight,
                IsPlaying ? 1f : 0f,
                Time.deltaTime / BlendSeconds
            );
            _animator.SetLayerWeight(_layer, _weight);
            if (_weight <= 0f && _playingState != 0)
            {
                _animator.Play(_emptyState, _layer);
                _playingState = 0;
            }
        }

        private void UpdateLocalInput()
        {
            if (!_player.CanEmote)
            {
                CloseWheel(!FirstPersonPlayerController.InputBlocked);
                if (IsPlaying)
                {
                    Choose(None);
                }

                return;
            }

            if (Input.GetKeyDown(GameSettings.GetKey(WheelAction)))
            {
                if (_wheel != null && _wheel.IsOpen)
                {
                    CloseWheel(true);
                }
                else if (Cursor.lockState == CursorLockMode.Locked)
                {
                    OpenWheel();
                }
            }
            else if (_wheel != null && _wheel.IsOpen)
            {
                UpdateWheel();
            }

            if (IsPlaying && (_player.IsMoving || HasFinished()))
            {
                Choose(None);
            }
        }

        private void OpenWheel()
        {
            if (_wheel == null)
            {
                _wheel = EmoteWheel.Create(transform, Catalog);
            }

            _wheel.Open();
        }

        // 왼쪽 클릭은 가리킨 칸을 재생하고 닫는다. 가운데 클릭과 오른쪽 클릭은 닫기만 한다.
        private void UpdateWheel()
        {
            // PDA처럼 다른 화면이 커서를 다시 잠그면 그 화면에 양보한다.
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                CloseWheel(false);
                return;
            }

            _wheel.UpdateHover();
            if (Input.GetMouseButtonDown(0))
            {
                int slot = _wheel.HoveredSlot;
                CloseWheel(true);
                if (slot >= 0)
                {
                    Choose((byte)(slot + 1));
                }
            }
            else if (Input.GetMouseButtonDown(1))
            {
                CloseWheel(true);
            }
        }

        private void CloseWheel(bool lockCursor)
        {
            if (_wheel != null && _wheel.IsOpen)
            {
                _wheel.Close(lockCursor);
            }
        }

        // 한 번 하는 동작(손 흔들기 등)은 끝까지 재생하면 멈춘다. 반복 동작(춤)은 움직일 때까지 계속한다.
        private bool HasFinished()
        {
            if (_animator.IsInTransition(_layer))
            {
                return false;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(_layer);
            return state.shortNameHash == _playingState
                && !state.loop
                && state.normalizedTime >= 1f;
        }

        private void Choose(byte emote)
        {
            Apply(emote);
            _player.ShareEmote(_playing);
            SetThirdPerson(IsPlaying);
        }

        // 1인칭은 내 몸을 숨기므로 감정 표현 중에는 카메라를 몸 밖으로 빼고 몸을 보인다.
        private void SetThirdPerson(bool on)
        {
            if (_camera == null || on == _thirdPerson)
            {
                return;
            }

            _thirdPerson = on;
            if (on)
            {
                _cameraPosition = _camera.localPosition;
                _cameraRotation = _camera.localRotation;
                _orbitYaw = StartYaw;
                _orbitPitch = StartPitch;
                _player.SetCharacterVisible(true);
                return;
            }

            _camera.localPosition = _cameraPosition;
            _camera.localRotation = _cameraRotation;
            if (!_player.IsDead)
            {
                _player.SetCharacterVisible(false);
            }
        }

        // 마우스로 몸 주위를 돌려 보고, 벽에 막히면 그 앞까지 당긴다.
        private void LateUpdate()
        {
            if (!_thirdPerson)
            {
                return;
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                float sensitivity = GameSettings.Current.MouseSensitivity;
                _orbitYaw += Input.GetAxisRaw("Mouse X") * sensitivity;
                _orbitPitch = Mathf.Clamp(
                    _orbitPitch - Input.GetAxisRaw("Mouse Y") * sensitivity,
                    MinimumPitch,
                    MaximumPitch
                );
            }

            Vector3 focus = _player.transform.position + Vector3.up * CameraFocusHeight;
            Vector3 back =
                Quaternion.Euler(_orbitPitch, _player.transform.eulerAngles.y + _orbitYaw, 0f)
                * Vector3.back;
            float distance = Physics.SphereCast(
                focus,
                CameraRadius,
                back,
                out var hit,
                CameraDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            )
                ? hit.distance
                : CameraDistance;
            _camera.SetPositionAndRotation(focus + back * distance, Quaternion.LookRotation(-back));
        }

        private void OnDisable()
        {
            CloseWheel(false);
        }

        public readonly struct Emote
        {
            public Emote(string state, string labelEntry)
            {
                State = state;
                LabelEntry = labelEntry;
            }

            // Emote 레이어의 상태 이름.
            public string State { get; }

            // Frontend 한영 테이블의 이름 키.
            public string LabelEntry { get; }
        }
    }
}
