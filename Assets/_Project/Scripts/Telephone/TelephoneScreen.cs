using System.Collections.Generic;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Telephone
{
    // 수화기를 든 사람에게 전화기 본체 화면에 PDA 지도를 띄운다.
    // 카메라를 화면 앞으로 당기고 커서를 풀어, 지도의 부스를 클릭하면 그 부스로 전화를 건다. E로 수화기를 내려놓는다.
    public sealed class TelephoneScreen : MonoBehaviour
    {
        // 캔버스가 화면 유리와 겹쳐 깜빡이지 않게 띄우는 거리.
        private const float ScreenGap = 0.002f;
        private const float ViewDistance = 0.42f;

        // 확대 화면은 위 상태 HUD와 아래 인벤토리 사이에 둔다.
        private const float FocusHeight = 0.64f;
        private const float FocusWidth = 0.88f;
        private const float FocusCenterY = 0.49f;
        private const float FocusSeconds = 0.25f;
        private const float FloorHeight = 9f;

        // PdaMapGraphic이 부스 표시를 그리는 자리: 투영 지점에서 왼쪽 28, 원 반지름 19.
        private const float MarkerOffsetX = -28f;
        private const float MarkerHitRadius = 26f;
        private const float RefreshInterval = 0.1f;

        [SerializeField]
        private TelephoneBooth _booth;

        [SerializeField]
        private PdaView _viewPrefab;

        [SerializeField]
        private TelephoneDeviceFocus _deviceFocusPrefab;

        private TelephoneDeviceFocus _deviceFocus;

        [SerializeField]
        private TelephoneMemoView _memoPrefab;

        private TelephoneMemoView _memo;

        public void ShowServiceNote(int code, int side, int floor)
        {
            if (_focused && IsHeldByLocalPlayer() && _memo != null)
            {
                _memo.ShowNote(code, side, floor);
            }
        }

        // 지도를 띄울 화면 유리. 앞면이 +Z다.
        [SerializeField]
        private Transform _screen;

        private readonly List<PdaBoothMarker> _markers = new List<PdaBoothMarker>();
        private readonly List<TelephoneBooth> _markerBooths = new List<TelephoneBooth>();
        private PdaView _view;
        private PdaMapSource _mapSource;
        private PdaController _pda;
        private PauseMenu _pause;
        private FirstPersonPlayerController _player;
        private Camera _camera;
        private bool _focused;
        private bool _walking;
        private Vector3 _restLocalPosition;
        private Quaternion _restLocalRotation;
        private float _restFieldOfView;
        private float _restAspect;
        private Bounds _screenBounds;
        private float _focusAmount;
        private float _nextRefresh;

        private void Update()
        {
            bool holding = IsHeldByLocalPlayer();
            bool justOpened = holding && !_focused;
            if (justOpened)
            {
                BeginFocus();
            }
            else if (!holding && _focused)
            {
                EndFocus();
            }

            if (!_focused)
            {
                return;
            }

            // 손 PDA와 화면이 커서를 두고 다투지 않게 수화기를 든 동안은 벽 전화기 화면만 쓴다.
            if (_pda != null && _pda.IsOpen)
            {
                _pda.Close();
            }

            if (_pause != null && _pause.CapturesInput)
            {
                return;
            }

            if (_deviceFocus != null && _deviceFocus.HandleInput())
            {
                if (!_walking)
                {
                    RestoreCamera();
                    _walking = true;
                }
                FirstPersonPlayerController.InputBlocked = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                return;
            }

            FirstPersonPlayerController.InputBlocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (_view != null)
            {
                UpdateMap();
            }

            // 수화기를 든 E 입력이 화면을 연 같은 프레임에 내려놓기로 다시 처리되지 않게 한다.
            if (!justOpened && Input.GetKeyDown(GameSettings.GetKey(GameControlAction.Interact)))
            {
                _booth.Interact(_player);
            }
        }

        private void LateUpdate()
        {
            if (_focused && !_walking)
            {
                MoveCamera();
            }
        }

        private void OnDisable()
        {
            if (_focused)
            {
                EndFocus();
            }
        }

        private void OnDestroy()
        {
            if (_deviceFocus != null)
            {
                Destroy(_deviceFocus.gameObject);
            }
        }

        private bool IsHeldByLocalPlayer()
        {
            var network = NetworkManager.Singleton;
            if (network == null || !_booth.IsSpawned)
            {
                return false;
            }

            var playerObject = network.LocalClient?.PlayerObject;
            if (playerObject == null)
            {
                return false;
            }

            if (_player == null || _player.gameObject != playerObject.gameObject)
            {
                _player = playerObject.GetComponent<FirstPersonPlayerController>();
                _camera = playerObject.GetComponentInChildren<Camera>();
                if (_camera != null && !_camera.TryGetComponent<TelephoneCameraClipping>(out _))
                {
                    _camera.gameObject.AddComponent<TelephoneCameraClipping>();
                }
            }

            // 죽으면 서버가 수화기를 내려놓기 전에 바로 화면에서 빠진다. 관전 화면이 확대를 이어받지 않게 한다.
            return _booth.Holder == network.LocalClientId
                && _player != null
                && _camera != null
                && !_player.IsDead;
        }

        private void BeginFocus()
        {
            _screenBounds = _screen.GetComponent<MeshFilter>().sharedMesh.bounds;
            if (_mapSource == null)
            {
                _mapSource = FindFirstObjectByType<PdaMapSource>();
                _pda = FindFirstObjectByType<PdaController>();
                _pause = FindFirstObjectByType<PauseMenu>();
            }

            if (_view == null && _mapSource != null && _viewPrefab != null)
            {
                _view = Instantiate(_viewPrefab, _screen);
                Bounds screenBounds = _screenBounds;
                _view.transform.localPosition = new Vector3(
                    screenBounds.center.x,
                    screenBounds.center.y,
                    screenBounds.max.z + ScreenGap
                );
                _view.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var canvasRect = (RectTransform)_view.transform;
                // 확대용 가로 지도를 유리에 맞춘 뒤, 아래 카메라 투영에서 글자 비율을 복원한다.
                _view.transform.localScale = new Vector3(
                    screenBounds.size.x / canvasRect.rect.width,
                    screenBounds.size.y / canvasRect.rect.height,
                    ScreenGap
                );
                SetLayer(_view.transform, gameObject.layer);
                if (_memoPrefab != null)
                {
                    _memo = Instantiate(_memoPrefab, _view.transform);
                    SetLayer(_memo.transform, gameObject.layer);
                }
            }

            if (_view != null)
            {
                _view.Canvas.worldCamera = _camera;
                _view.gameObject.SetActive(true);
                _view.SelectFloor(FloorOf(_player.transform.position));
                _nextRefresh = 0f;
                if (_memo != null)
                {
                    _memo.OpenPhone(_booth, _camera);
                }
            }

            _restLocalPosition = _camera.transform.localPosition;
            _restLocalRotation = _camera.transform.localRotation;
            _restFieldOfView = _camera.fieldOfView;
            _restAspect = _camera.aspect;
            _focusAmount = 0f;
            _focused = true;
            _walking = false;
            if (_deviceFocusPrefab != null)
            {
                if (_deviceFocus == null)
                {
                    _deviceFocus = Instantiate(_deviceFocusPrefab);
                }
                _deviceFocus.OpenPhone(_booth, _player);
            }
        }

        private void EndFocus()
        {
            _focused = false;
            if (_deviceFocus != null)
            {
                _deviceFocus.ClosePhone();
            }
            if (_memo != null)
            {
                _memo.ClosePhone();
            }
            if (_view != null)
            {
                _view.gameObject.SetActive(false);
            }

            // Walking already restored the camera; preserve the player's new view on hang-up.
            if (!_walking)
            {
                RestoreCamera();
            }
            _walking = false;

            if (_pause == null || !_pause.CapturesInput)
            {
                // 판이 끝나 내 캐릭터가 사라진 뒤 닫히면 로비·메뉴 버튼을 눌러야 하므로 잠그지 않는다.
                bool inGame = _player != null && _player.IsSpawned;
                FirstPersonPlayerController.InputBlocked = false;
                Cursor.lockState = inGame ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !inGame;
            }
        }

        private void RestoreCamera()
        {
            if (_camera == null)
            {
                return;
            }
            _camera.transform.localPosition = _restLocalPosition;
            _camera.transform.localRotation = _restLocalRotation;
            _camera.fieldOfView = _restFieldOfView;
            _camera.ResetAspect();
        }

        // 커서가 풀려 있으면 시선 입력이 멈추므로 카메라를 직접 화면 앞으로 옮긴다.
        private void MoveCamera()
        {
            _focusAmount = Mathf.MoveTowards(_focusAmount, 1f, Time.deltaTime / FocusSeconds);
            Transform camera = _camera.transform;
            Vector3 size = Vector3.Scale(_screenBounds.size, _screen.lossyScale);
            Rect canvas = ((RectTransform)_viewPrefab.transform).rect;
            float displayAspect = canvas.width / canvas.height;
            float pixelAspect = (float)_camera.pixelWidth / _camera.pixelHeight;
            float height = Mathf.Min(FocusHeight, FocusWidth * pixelAspect / displayAspect);
            float visibleHeight = size.y / height;
            Vector3 center = _screen.TransformPoint(_screenBounds.center);
            Vector3 target = camera.parent.InverseTransformPoint(
                center
                    + _screen.forward * ViewDistance
                    + _screen.up * ((0.5f - FocusCenterY) * visibleHeight)
            );
            camera.localPosition = Vector3.Lerp(_restLocalPosition, target, _focusAmount);
            // 매 프레임 쌓지 않고 원래 시선에서 화면 쪽으로 섞는다.
            Quaternion rest = camera.parent.rotation * _restLocalRotation;
            Quaternion look = Quaternion.LookRotation(-_screen.forward, _screen.up);
            camera.rotation = Quaternion.Slerp(rest, look, _focusAmount);
            float fieldOfView =
                2f * Mathf.Atan(visibleHeight / (2f * ViewDistance)) * Mathf.Rad2Deg;
            _camera.fieldOfView = Mathf.Lerp(_restFieldOfView, fieldOfView, _focusAmount);
            // 로컬 확대 중에만 가로 투영을 맞춰 본체 메시와 상대 플레이어의 화면은 유지한다.
            float aspect = size.x / size.y * pixelAspect / displayAspect;
            _camera.aspect = Mathf.Lerp(_restAspect, aspect, _focusAmount);
        }

        private void UpdateMap()
        {
            if (_memo != null && _memo.HandleInput())
            {
                return;
            }
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + RefreshInterval;
                Render();
            }

            float scroll = Input.mouseScrollDelta.y;
            if (scroll != 0f)
            {
                _view.SelectFloor(_view.Floor + (scroll > 0f ? 1 : -1));
                Render();
            }

            if (Input.GetMouseButtonDown(0))
            {
                var target = BoothUnderCursor();
                if (target != null && target != _booth)
                {
                    _booth.RequestDial(target);
                }
            }
        }

        // 손 PDA(PdaController.Refresh)와 같은 기준으로 탐사한 방의 부스만 지도에 올린다.
        private void Render()
        {
            _markers.Clear();
            _markerBooths.Clear();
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
                        Mine = booth == _booth,
                    }
                );
                _markerBooths.Add(booth);
            }

            Vector3 position = _player.transform.position;
            _view.Render(
                _mapSource,
                _markers,
                position,
                _player.transform.forward,
                FloorOf(position),
                true
            );
        }

        private TelephoneBooth BoothUnderCursor()
        {
            var map = _view.Map;
            if (
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    map.rectTransform,
                    Input.mousePosition,
                    _camera,
                    out Vector2 point
                )
            )
            {
                return null;
            }

            for (int index = 0; index < _markers.Count; index++)
            {
                var marker = _markers[index];
                if (marker.Floor != _view.Floor)
                {
                    continue;
                }

                Vector2 center =
                    map.Project(new Vector2(marker.Position.x, marker.Position.z))
                    + new Vector2(MarkerOffsetX, 0f);
                if ((point - center).sqrMagnitude <= MarkerHitRadius * MarkerHitRadius)
                {
                    return _markerBooths[index];
                }
            }

            return null;
        }

        private static int FloorOf(Vector3 position)
        {
            return Mathf.FloorToInt((position.y + 0.5f) / FloorHeight);
        }

        private static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root)
            {
                SetLayer(child, layer);
            }
        }
    }
}
