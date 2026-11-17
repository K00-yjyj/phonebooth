using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Escape;
using FactoryEscape.Exploration;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FactoryEscape.UI
{
    public sealed class PdaController : MonoBehaviour
    {
        [SerializeField]
        private PdaView _viewPrefab;

        [SerializeField]
        private PdaHandheld _handheldPrefab;

        [SerializeField]
        private PdaMapSource _mapSource;

        [SerializeField]
        private AudioClip _openClip;

        [SerializeField]
        private AudioClip _closeClip;

        [SerializeField]
        private AudioClip _mapSyncClip;

        private readonly List<PdaBoothMarker> _markers = new List<PdaBoothMarker>();
        private FirstPersonPlayerController _player;
        private PlayerExploration _exploration;
        private MonsterTarget _target;
        private TelephoneBooth _held;
        private PauseMenu _pause;
        private PdaView _view;
        private PdaHandheld _handheld;
        private PdaRemoteEquipment _remoteEquipment;
        private Camera _playerCamera;
        private Camera _overlayCamera;
        private int _cameraMask;
        private float _nextRefresh;
        private bool _preview;
        private Vector3 _previewPosition = new Vector3(54f, 9f, 35f);
        private Vector3 _previewForward = new Vector3(-1f, 0f, 1f);
        private int _lastSyncCount;
        private bool _opened;
        private bool _destroying;
        private AudioSource _sfx;

        public bool IsOpen => _opened;
        public PdaView View => _view;
        public PdaMapSource Source => _mapSource;
        public bool Preview => _preview;
        public PdaHandheld Handheld => _handheld;

        private void Awake()
        {
            _pause = GetComponentInParent<PauseMenu>();
            var audioObject = new GameObject("PdaAudio");
            audioObject.transform.SetParent(transform, false);
            _sfx = audioObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;
            audioObject.AddComponent<AudioVolumeBinding>();
        }

        private void Update()
        {
            if (EscapeResultScreen.IsShowing)
            {
                Close();
                return;
            }

            if (!_preview)
            {
                var network = NetworkManager.Singleton;
                var playerObject =
                    network != null && network.IsListening
                        ? network.LocalClient?.PlayerObject
                        : null;
                if (playerObject == null)
                {
                    Close();
                    return;
                }

                if (_player == null || _player.gameObject != playerObject.gameObject)
                {
                    Close();
                    _player = playerObject.GetComponent<FirstPersonPlayerController>();
                    _exploration = playerObject.GetComponent<PlayerExploration>();
                    _target = playerObject.GetComponent<MonsterTarget>();
                    _lastSyncCount = _exploration != null ? _exploration.SyncCount : 0;
                    BindCamera(playerObject.GetComponentInChildren<Camera>());
                }

                if (_player == null || _playerCamera == null)
                {
                    return;
                }

                if (_target != null && !_target.IsAlive)
                {
                    Close();
                    return;
                }

                _mapSource.RefreshLayout();
                _mapSource.ApplyExploration(_exploration);
                if (_exploration != null && _exploration.SyncCount != _lastSyncCount)
                {
                    _lastSyncCount = _exploration.SyncCount;
                    _view.ShowMapSync();
                    PlayOneShot(_mapSyncClip);
                }
                _held = null;
                foreach (var booth in TelephoneBooth.All)
                {
                    if (booth != null && booth.IsSpawned && booth.Holder == network.LocalClientId)
                    {
                        _held = booth;
                    }
                }
            }

            bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            // 외부 관전자는 PDA가 없다. 같은 Tab 기본 키는 관전 대상 목록이 쓴다.
            if (
                _held == null
                && !altHeld
                && !SpectatorSlot.IsLocalSpectator
                && (_pause == null || !_pause.CapturesInput)
                && Input.GetKeyDown(GameSettings.GetKey(GameKeyAction.PdaToggle))
            )
            {
                if (IsOpen)
                {
                    Close();
                }
                else
                {
                    Open();
                }
            }

            if (IsOpen && Application.isFocused && (_pause == null || !_pause.CapturesInput))
            {
                LockCursor();
            }

            if (IsOpen && Application.isFocused && (_pause == null || !_pause.CapturesInput))
            {
                float scroll = Input.mouseScrollDelta.y;
                if (scroll != 0f)
                {
                    _view.ScrollPage(scroll > 0f ? 1 : -1);
                    Refresh();
                }
            }

            if (IsOpen && Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.1f;
                Refresh();
            }
        }

        private void LateUpdate()
        {
            if (!IsOpen && _handheld != null && _handheld.IsHidden)
            {
                HideDevice();
            }
        }

        private void OnDestroy()
        {
            _destroying = true;
            Close();
            HideDevice();
            if (_view != null)
            {
                Destroy(_view.gameObject);
            }

            if (_handheld != null)
            {
                Destroy(_handheld.gameObject);
            }

            if (_overlayCamera != null)
            {
                Destroy(_overlayCamera.gameObject);
            }
        }

        public void Open()
        {
            if (
                EscapeResultScreen.IsShowing
                || FirstPersonPlayerController.InputBlocked
                || _view == null
                || IsOpen
                || (_pause != null && _pause.CapturesInput)
            )
            {
                return;
            }

            if (!_overlayCamera.gameObject.activeSelf)
            {
                _cameraMask = _playerCamera.cullingMask;
                _playerCamera.cullingMask &= ~(1 << 5);
                _playerCamera.GetUniversalAdditionalCameraData().cameraStack.Add(_overlayCamera);
            }
            _overlayCamera.gameObject.SetActive(true);
            _handheld.SetRaised(true);
            _view.gameObject.SetActive(true);
            LockCursor();
            _opened = true;
            if (!_preview)
            {
                PlayOneShot(_openClip);
            }
            var position = _preview ? _previewPosition : _player.transform.position;
            _view.SelectFloor(Mathf.FloorToInt((position.y + 0.5f) / 9f));
            Refresh();
            if (!_preview)
            {
                if (_exploration != null)
                {
                    _exploration.SetPdaRaised(true);
                }
                ScanPulse.Fire(_playerCamera.transform.position, _playerCamera.transform.forward);
            }
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            _opened = false;
            if (!_preview && !_destroying)
            {
                PlayOneShot(_closeClip);
            }
            if (!_preview && _exploration != null)
            {
                _exploration.SetPdaRaised(false);
            }
            if (_handheld != null)
            {
                _handheld.SetRaised(false);
            }

            if (
                !EscapeResultScreen.IsShowing
                && !FirstPersonPlayerController.InputBlocked
                && (_pause == null || !_pause.CapturesInput)
            )
            {
                // 판이 끝나 내 캐릭터가 사라진 뒤 닫히면 로비·메뉴 버튼을 눌러야 하므로 잠그지 않고 풀어 둔다.
                bool inGame = _player != null && _player.IsSpawned;
                Cursor.lockState = inGame ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !inGame;
            }
        }

        private void PlayOneShot(AudioClip clip)
        {
            if (_sfx != null && clip != null)
            {
                _sfx.PlayOneShot(clip);
            }
        }

        private static void LockCursor()
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
            }
            Cursor.visible = false;
        }

        private void HideDevice()
        {
            if (_view != null)
            {
                _view.gameObject.SetActive(false);
            }
            if (_handheld != null)
            {
                _handheld.gameObject.SetActive(false);
            }
            bool wasRendering = _overlayCamera != null && _overlayCamera.gameObject.activeSelf;
            if (_overlayCamera != null)
            {
                _overlayCamera.gameObject.SetActive(false);
            }
            if (_playerCamera != null && wasRendering)
            {
                _playerCamera.GetUniversalAdditionalCameraData().cameraStack.Remove(_overlayCamera);
                _playerCamera.cullingMask = _cameraMask;
            }
        }

        public void BeginPreview(Camera camera, PdaBoothMarker[] markers)
        {
            _preview = true;
            _markers.Clear();
            _markers.AddRange(markers);
            BindCamera(camera);
            Open();
        }

        public void SetPreviewPose(Vector3 position, Vector3 forward)
        {
            if (!_preview)
            {
                return;
            }
            _previewPosition = position;
            _previewForward = forward;
            Refresh();
        }

        private void BindCamera(Camera camera)
        {
            Close();
            HideDevice();
            if (_view != null)
            {
                Destroy(_view.gameObject);
            }

            if (_handheld != null)
            {
                Destroy(_handheld.gameObject);
            }

            if (_overlayCamera != null)
            {
                Destroy(_overlayCamera.gameObject);
            }

            _playerCamera = camera;
            if (camera == null)
            {
                return;
            }

            if (!_preview && _remoteEquipment == null)
            {
                _remoteEquipment = gameObject.AddComponent<PdaRemoteEquipment>();
                _remoteEquipment.Bind(_handheldPrefab);
            }

            var overlayRoot = new GameObject("PdaCamera", typeof(Camera));
            overlayRoot.transform.SetParent(camera.transform, false);
            _overlayCamera = overlayRoot.GetComponent<Camera>();
            _overlayCamera.cullingMask = 1 << 5;
            _overlayCamera.nearClipPlane = 0.01f;
            _overlayCamera.farClipPlane = 2f;
            _overlayCamera.fieldOfView = camera.fieldOfView;
            var data = _overlayCamera.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            data.renderShadows = false;
            _handheld = Instantiate(_handheldPrefab, camera.transform);
            _handheld.Bind(camera);
            _view = Instantiate(_viewPrefab, _handheld.ScreenMount);
            _view.transform.localPosition = Vector3.zero;
            _view.transform.localRotation = Quaternion.identity;
            Vector2 canvasSize = _view.GetComponent<RectTransform>().rect.size;
            Vector2 screenSize = _handheld.ScreenSize;
            float scale = screenSize.y / canvasSize.y;
            _view.transform.localScale = new Vector3(screenSize.x / canvasSize.x, scale, scale);
            _view.Canvas.worldCamera = _overlayCamera;
            _view.gameObject.SetActive(false);
            _handheld.gameObject.SetActive(false);
            overlayRoot.SetActive(false);
        }

        private void Refresh()
        {
            if (_view == null)
            {
                return;
            }

            if (!_preview)
            {
                _markers.Clear();
                foreach (var booth in TelephoneBooth.All)
                {
                    if (booth == null || !booth.IsSpawned)
                    {
                        continue;
                    }

                    var room = _mapSource.RoomAt(booth.Floor, booth.transform.position);
                    if (room == null || !room.Explored)
                    {
                        continue;
                    }

                    _markers.Add(
                        new PdaBoothMarker
                        {
                            Floor = booth.Floor,
                            Position = booth.transform.position,
                            State = booth.State,
                            RoomId = room.Id,
                            Mine = booth == _held,
                            Missed = booth.HasMissedCall,
                            CalledMe = _held != null && _held.MissedFrom == booth,
                        }
                    );
                }
            }

            Vector3 position = _preview ? _previewPosition : _player.transform.position;
            Vector3 forward = _preview ? _previewForward : _player.transform.forward;
            int floor = Mathf.FloorToInt((position.y + 0.5f) / 9f);
            _view.Render(
                _mapSource,
                _markers,
                position,
                forward,
                floor,
                !_preview && _held != null
            );
        }
    }
}
