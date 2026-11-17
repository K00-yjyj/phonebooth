using System.Collections;
using FactoryEscape.Missions;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 미션 하나를 3인칭으로 직접 깨는 컷. 미션은 판마다 종류·위치가 무작위라 고정 좌표 대신 이번 판의 미션을 기준으로 잡는다.
    // 미션 배치가 끝나면 앞에 설 바닥이 있고 벽에 가리지 않는 그 종류의 미션을 찾고, 없으면 트레일러에서만 빈 미션 자리에 하나 놓는다.
    // 내 캐릭터는 미션 정면에 세우고, 카메라는 캐릭터 뒤쪽 대각선 위에서 캐릭터와 미션 화면을 함께 내려다본다.
    // 카메라 값은 Play 중에 바꾸면 바로 반영된다.
    [RequireComponent(typeof(TrailerPlayer))]
    public sealed class TrailerMissionShot : MonoBehaviour
    {
        // 다른 미션과 이보다 가까운 자리는 강제 배치에 쓰지 않는다.
        private const float SpotClearance = 3f;

        // 선 자리의 바닥이 미션 바닥과 이만큼 안에 있어야 한다.
        private const float FloorTolerance = 0.3f;

        // 카메라를 벽에서 띄우는 반지름.
        private const float CameraRadius = 0.25f;

        [SerializeField]
        private NetworkObject _missionPrefab;

        [SerializeField]
        private Transform _camera;

        // 미션 앞 이만큼 떨어진 곳에 선다. 미션은 뒤판(+Z)이 벽을 보고 앞면(-Z)이 방 쪽이다(SpawnMarkers.FacingAwayFromWall).
        [SerializeField, Min(0.3f)]
        private float _standDistance = 0.9f;

        // 캐릭터 기준 카메라 자리: 뒤로, 옆으로, 바닥에서 위로.
        // 옆은 Auto Side면 왼쪽·오른쪽 중 벽에 덜 막힌 쪽을 고르고, 끄면 +오른쪽, -왼쪽이다.
        [SerializeField]
        private float _cameraBack = 3.2f;

        [SerializeField]
        private float _cameraSide = 2.4f;

        [SerializeField]
        private float _cameraHeight = 2.9f;

        [SerializeField]
        private bool _autoSide = true;

        // 카메라가 바라보는 높이와, 캐릭터 머리(0)와 미션 화면(1) 사이 어디를 볼지.
        [SerializeField]
        private float _lookHeight = 1.2f;

        [SerializeField, Range(0f, 1f)]
        private float _lookAtMission = 1f;

        // 미션 장치를 위 앞쪽에서 비추는 조명 세기. 어두운 맵에서 장치 화면이 묻히지 않게 한다. 0이면 끈다.
        [SerializeField, Min(0f)]
        private float _missionLight = 5f;

        // 보안 코드·밸브는 컷이 시작되고 이만큼 뒤에 실제 미션 입력으로 값을 넣어 완료까지 보여 준다.
        [SerializeField, Min(0f)]
        private float _inputDelay = 0.4f;

        // 보안 코드 숫자 하나를 누르는 간격.
        [SerializeField, Min(0.05f)]
        private float _keyInterval = 0.3f;

        // 보안 코드에 칠 숫자. 비우면 이번 판 코드를 쳐서 완료까지 보여 주고,
        // 적으면 그 숫자를 쳐서 틀린 코드의 오류 표시·경보(키패드 오입력 컷)를 보여 준다.
        [SerializeField]
        private string _code;

        // 밸브를 돌리기 시작할 때 목표와의 압력 차. 컷이 짧아 처음 압력을 이만큼만 떨어지게 맞춘다(초당 12 기준 약 1.5초).
        [SerializeField, Min(0f)]
        private float _valveTurnAmount = 18f;

        private Mission _mission;
        private float _sideSign = 1f;
        private Light _light;

        private void OnEnable()
        {
            _mission = null;
            StartCoroutine(Setup());
        }

        private IEnumerator Setup()
        {
            // 이미 배치됐으면 기다리지 않고 켜진 프레임에 바로 자리를 잡는다. 한 프레임이라도 기다리면
            // 컷 카메라가 씬에 저장된 자리(유리미로 관찰 복도)에서 먼저 그려져 초록 길이 비친다.
            if (MissionDirector.Instance == null || !MissionDirector.Instance.MissionsPlaced)
            {
                yield return new WaitUntil(() =>
                    MissionDirector.Instance != null && MissionDirector.Instance.MissionsPlaced
                );
            }

            _mission = FindMission() ?? SpawnMission();
            if (_mission == null)
            {
                Debug.LogWarning(
                    $"[Trailer] {_missionPrefab.name} 미션을 찾지도 놓지도 못했습니다."
                );
                yield break;
            }

            var front = Front(_mission.transform.rotation);
            GetComponent<TrailerPlayer>()
                .Place(
                    StandPoint() + Vector3.up * 0.05f,
                    Quaternion.LookRotation(-front).eulerAngles.y
                );
            if (_missionLight > 0f)
            {
                LightMission();
            }

            if (_autoSide)
            {
                _sideSign =
                    ClearDistance(DesiredCamera(1f)) >= ClearDistance(DesiredCamera(-1f))
                        ? 1f
                        : -1f;
            }

            UpdateCamera();
            yield return new WaitForSeconds(_inputDelay);
            var player = LocalPlayer();
            switch (_mission)
            {
                case SecurityCodeMission code:
                    yield return EnterCode(code, player);
                    break;
                case ValveMission valve:
                    yield return TurnValve(valve, player);
                    break;
            }
        }

        // 게임 키패드와 같은 입력(Use)으로 코드를 한 자리씩 누르고 입력 버튼을 누른다.
        private IEnumerator EnterCode(SecurityCodeMission code, FirstPersonPlayerController player)
        {
            string digits = string.IsNullOrEmpty(_code) ? code.Code.ToString() : _code;
            foreach (char digit in digits)
            {
                code.Use(player, KeypadButton.Key.Digit, digit - '0');
                yield return new WaitForSeconds(_keyInterval);
            }

            code.Use(player, KeypadButton.Key.Enter, 0);
        }

        // 바퀴(올리기)나 배출 레버(내리기)를 목표에 닿을 때까지 돌리고 확정한다.
        // 게임은 E를 누르고 있는 동안만 돌아가서(InteractionInstruction.IsHeld) 매 프레임 다시 돌리기 시작한다.
        private IEnumerator TurnValve(ValveMission valve, FirstPersonPlayerController player)
        {
            float start = Mathf.Clamp(valve.Target - _valveTurnAmount, 0f, 100f);
            SetValvePressure(valve, start);
            yield return null;
            while (Mathf.RoundToInt(valve.Pressure) < valve.Target)
            {
                valve.Use(player, ValveMission.Action.Raise);
                yield return null;
            }

            valve.Use(player, ValveMission.Action.Confirm);
        }

        // 처음 압력은 무작위라 컷 길이에 맞게 트레일러에서만 맞춘다. 압력은 미션 안에서만 바꾸므로 리플렉션을 쓴다.
        private static void SetValvePressure(ValveMission valve, float pressure)
        {
            var field = typeof(ValveMission).GetField(
                "_pressure",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            );
            ((NetworkVariable<float>)field.GetValue(valve)).Value = pressure;
        }

        private static FirstPersonPlayerController LocalPlayer()
        {
            var playerObject = NetworkManager.Singleton.LocalClient?.PlayerObject;
            return playerObject != null
                ? playerObject.GetComponent<FirstPersonPlayerController>()
                : null;
        }

        private void LateUpdate()
        {
            UpdateCamera();
        }

        private void UpdateCamera()
        {
            if (_mission == null || _camera == null)
            {
                return;
            }

            // 카메라와 캐릭터 사이에 벽이 있으면 벽 앞으로 당긴다.
            var pivot = StandPoint() + Vector3.up * _cameraHeight;
            var desired = DesiredCamera(_autoSide ? _sideSign : 1f);
            var toCamera = desired - pivot;
            _camera.position =
                pivot + toCamera.normalized * Mathf.Min(toCamera.magnitude, ClearDistance(desired));
            var stand = StandPoint();
            var head = stand + Vector3.up * _lookHeight;
            var screen = _mission.transform.position + Vector3.up * _lookHeight;
            _camera.rotation = Quaternion.LookRotation(
                Vector3.Lerp(head, screen, _lookAtMission) - _camera.position
            );
        }

        private Vector3 StandPoint()
        {
            return StandPoint(_mission.transform.position, _mission.transform.rotation);
        }

        // 캐릭터 머리 위 조금 앞에서 장치 화면 높이를 향해 비춘다. 컷이 꺼지면 같이 꺼진다.
        private void LightMission()
        {
            if (_light == null)
            {
                _light = new GameObject("TrailerMissionLight").AddComponent<Light>();
                _light.transform.SetParent(transform, false);
                _light.type = LightType.Spot;
                _light.spotAngle = 50f;
                _light.range = 5f;
                _light.color = new Color(1f, 0.92f, 0.8f);
                _light.shadows = LightShadows.None;
            }

            var screen = _mission.transform.position + Vector3.up * _lookHeight;
            var source =
                Vector3.Lerp(StandPoint(), _mission.transform.position, 0.4f) + Vector3.up * 2.6f;
            _light.transform.SetPositionAndRotation(
                source,
                Quaternion.LookRotation(screen - source)
            );
            _light.intensity = _missionLight;
        }

        // side는 +1이면 캐릭터 오른쪽, -1이면 왼쪽이다.
        private Vector3 DesiredCamera(float side)
        {
            var front = Front(_mission.transform.rotation);
            var right = Vector3.Cross(Vector3.up, -front);
            return StandPoint()
                + front * _cameraBack
                + right * (Mathf.Abs(_cameraSide) * (_autoSide ? side : Mathf.Sign(_cameraSide)))
                + Vector3.up * _cameraHeight;
        }

        // 캐릭터 머리 위에서 카메라 자리까지 벽에 막히지 않고 갈 수 있는 거리.
        private float ClearDistance(Vector3 desired)
        {
            var pivot = StandPoint() + Vector3.up * _cameraHeight;
            var toCamera = desired - pivot;
            float distance = toCamera.magnitude;
            foreach (
                var hit in Physics.SphereCastAll(
                    pivot,
                    CameraRadius,
                    toCamera.normalized,
                    distance,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                if (hit.distance > 0f && !IsPlayer(hit.collider))
                {
                    distance = Mathf.Min(distance, hit.distance);
                }
            }

            return distance;
        }

        private static bool IsPlayer(Collider collider)
        {
            var network = NetworkManager.Singleton;
            var player = network != null ? network.LocalClient?.PlayerObject : null;
            return player != null && collider.transform.IsChildOf(player.transform);
        }

        private Vector3 StandPoint(Vector3 missionPosition, Quaternion missionRotation)
        {
            return missionPosition + Front(missionRotation) * _standDistance;
        }

        // 미션 앞면이 향하는 수평 방향(방 쪽).
        private static Vector3 Front(Quaternion missionRotation)
        {
            var front = missionRotation * Vector3.back;
            front.y = 0f;
            return front.normalized;
        }

        // 선 자리에서 미션 장치가 벽에 가리지 않고 보이는지. 미션 자신의 콜라이더는 빼고 본다.
        private bool CanSee(Vector3 missionPosition, Quaternion missionRotation, Transform mission)
        {
            var eye = StandPoint(missionPosition, missionRotation) + Vector3.up * _lookHeight;
            var screen = missionPosition + Vector3.up * _lookHeight;
            foreach (
                var hit in Physics.RaycastAll(
                    eye,
                    (screen - eye).normalized,
                    Vector3.Distance(eye, screen),
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                bool own = mission != null && hit.collider.transform.IsChildOf(mission);
                if (!own && !IsPlayer(hit.collider))
                {
                    return false;
                }
            }

            return true;
        }

        private bool CanStandAt(
            Vector3 missionPosition,
            Quaternion missionRotation,
            Transform mission
        )
        {
            return HasFloorInFront(missionPosition, missionRotation)
                && CanSee(missionPosition, missionRotation, mission);
        }

        // 미션 앞이 계단·뚫린 곳이면 캐릭터가 아래층으로 떨어지므로, 미션과 같은 높이의 바닥이 있는지 본다.
        private bool HasFloorInFront(Vector3 missionPosition, Quaternion missionRotation)
        {
            var stand = StandPoint(missionPosition, missionRotation);
            foreach (
                var hit in Physics.RaycastAll(
                    stand + Vector3.up,
                    Vector3.down,
                    2f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                if (Mathf.Abs(hit.point.y - missionPosition.y) < FloorTolerance)
                {
                    return true;
                }
            }

            return false;
        }

        private Mission FindMission()
        {
            var type = _missionPrefab.GetComponent<Mission>().GetType();
            foreach (var mission in Mission.All)
            {
                if (
                    mission.GetType() == type
                    && CanStandAt(
                        mission.transform.position,
                        mission.transform.rotation,
                        mission.transform
                    )
                )
                {
                    return mission;
                }
            }

            return null;
        }

        // 이번 판에 없으면 다른 미션과 떨어진 미션 자리에 게임과 같은 방향(벽을 등지게)으로 놓는다.
        private Mission SpawnMission()
        {
            foreach (var marker in SpawnMarkers.Find(Mission.SpawnMarkerName))
            {
                var spot = SpawnMarkers.Ground(marker.position);
                var facing = SpawnMarkers.FacingAwayFromWall(spot);
                if (IsTaken(spot) || !CanStandAt(spot, facing, null))
                {
                    continue;
                }

                var instance = Instantiate(_missionPrefab, spot, facing);
                instance.Spawn(destroyWithScene: true);
                Debug.Log($"[Trailer] 이번 판에 없던 {_missionPrefab.name}을 {spot}에 놓았습니다.");
                return instance.GetComponent<Mission>();
            }

            return null;
        }

        private static bool IsTaken(Vector3 spot)
        {
            foreach (var mission in Mission.All)
            {
                if (Vector3.Distance(mission.transform.position, spot) < SpotClearance)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
