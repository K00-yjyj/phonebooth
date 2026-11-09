using System;
using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Escape
{
    // 엘리베이터 칸 바닥에 놓여 있으면 층 이동 때 함께 옮겨지는 서버 소유 물건(바닥 아이템·발전기 부품·시체).
    public interface IElevatorCargo
    {
        // 바닥에 놓인 자리. 칸 안에 있는지 이 위치로 판단한다.
        Vector3 Position { get; }

        // 서버에서만 부른다. 위치 동기화 컴포넌트가 없으므로 구현 쪽이 모든 피어에 새 자리를 보낸다.
        void MoveBy(Vector3 offset);
    }

    // 층 이동용 엘리베이터. 칸을 실제로 움직이지 않고, 층마다 놓인 칸 사이에서 탄 사람을 순간 이동한다.
    // 멀티에서 움직이는 바닥 위 플레이어를 맞추는 문제를 피하려는 방식이다.
    public sealed class ElevatorShaft : MonoBehaviour
    {
        [Serializable]
        private sealed class Stop
        {
            public ElevatorDoor Door;

            // 이 범위 안의 CharacterController를 함께 옮긴다. 범위 값(center·size)만 쓰므로 충돌체는 꺼 둔다.
            // 켜 두면 플레이어의 E키 레이캐스트(트리거 포함)가 이 상자에 먼저 맞아 칸 안 버튼이 안 눌린다.
            public BoxCollider BoardingArea;
            public Transform Interior; // 이동 중 흔들릴 소품
            public Light[] Lights; // 이동 중 깜빡일 조명
        }

        private const float CargoFloorMargin = 0.2f;

        [SerializeField]
        private Stop[] _stops; // 0 = 1층

        [SerializeField]
        private int _startFloor;

        [SerializeField]
        private float _secondsPerFloor = 2f;

        [SerializeField]
        private float _shakeAmount = 0.03f;

        private int _currentFloor;

        // 서버는 자기 칸이 멈춘 뒤에 다음 이동을 보내지만, 도착이 조금 늦은 피어는 아직 이동 중일 수 있다.
        // 그때 받은 이동을 버리면 그 피어만 층이 어긋나므로 도착한 뒤 순서대로 실행한다.
        private readonly Queue<int> _pendingFloors = new Queue<int>();

        private ElevatorButton[] _buttons;

        // 칸이 움직이는 동안 층 표시등이 지나가는 층을 보여 주는 데 쓴다.
        private bool _riding;
        private int _rideFrom;
        private int _rideTo;
        private float _rideStartTime;

        public int CurrentFloor => _currentFloor;
        public bool IsMoving { get; private set; }

        // 학습 씬 봇이 칸을 찾아가 타는 데 쓴다. 0 = 1층.
        public int FloorCount => _stops.Length;

        public Vector3 BoardingCenter(int floor)
        {
            var area = _stops[floor].BoardingArea;
            return area.transform.TransformPoint(area.center);
        }

        public bool IsDoorOpen(int floor)
        {
            return _stops[floor].Door.IsOpen;
        }

        // 층 표시등이 보여 줄 층. 이동 중에는 층마다 걸리는 시간에 맞춰 한 층씩 넘어간다.
        public int DisplayedFloor
        {
            get
            {
                if (!_riding)
                {
                    return _currentFloor;
                }

                int passed = Mathf.Min(
                    Mathf.Abs(_rideTo - _rideFrom),
                    Mathf.FloorToInt((Time.time - _rideStartTime) / _secondsPerFloor + 0.5f)
                );
                return _rideFrom + (int)Mathf.Sign(_rideTo - _rideFrom) * passed;
            }
        }

        private void Start()
        {
            _buttons = GetComponentsInChildren<ElevatorButton>(true);
            _currentFloor = _startFloor;
            for (int floor = 0; floor < _stops.Length; floor++)
            {
                if (floor != _currentFloor)
                {
                    _stops[floor].Door.CloseImmediately();
                }
            }
        }

        // 칸 안의 층 버튼과 칸 밖의 호출 버튼이 모두 이걸 부른다.
        // 멀티에서는 서버가 허락한 요청만 ElevatorSync가 모든 피어에서 Run으로 실행한다.
        public void RequestFloor(int floor)
        {
            if (ElevatorSync.Instance != null)
            {
                ElevatorSync.Instance.Request(this, floor);
                return;
            }

            Run(floor);
        }

        internal void Run(int floor)
        {
            if (floor < 0 || floor >= _stops.Length)
            {
                return;
            }

            if (IsMoving)
            {
                _pendingFloors.Enqueue(floor);
                LightFloor(floor, true);
                return;
            }

            if (floor == _currentFloor)
            {
                LightFloor(floor, false);
                _stops[floor].Door.Open();
                return;
            }

            LightFloor(floor, true);
            StartCoroutine(Travel(floor));
        }

        private IEnumerator Travel(int targetFloor)
        {
            IsMoving = true;
            var from = _stops[_currentFloor];
            var to = _stops[targetFloor];

            from.Door.Close();
            yield return new WaitUntil(() => from.Door.IsClosed);

            // 기획: 엘리베이터는 빠르지만 큰 소음으로 괴물을 부른다. 소음은 서버에서만 낸다.
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsListening || network.IsServer)
            {
                NoiseEvents.Emit(NoiseType.Elevator, from.Door.transform.position, _currentFloor);
            }

            float duration = Mathf.Abs(targetFloor - _currentFloor) * _secondsPerFloor;
            var fromAudio = from.Door.Audio;
            if (fromAudio != null)
            {
                fromAudio.StartRide();
            }

            _rideFrom = _currentFloor;
            _rideTo = targetFloor;
            _rideStartTime = Time.time;
            _riding = true;
            yield return Shake(from, duration);
            _riding = false;

            if (fromAudio != null)
            {
                fromAudio.StopRide();
            }

            var offset = to.BoardingArea.transform.position - from.BoardingArea.transform.position;
            foreach (var rider in FindRiders(from.BoardingArea))
            {
                MoveRider(rider, offset);
            }

            // 학습 씬 봇(NavMeshAgent)도 함께 옮긴다. 사람 플레이어는 CharacterController라 위에서 옮겨진다.
            foreach (var agent in FindAgentRiders(from.BoardingArea))
            {
                agent.Warp(agent.transform.position + offset);
            }

            // 칸 바닥의 아이템·시체는 서버가 옮길지 정해 모든 피어에 알린다.
            if (network != null && network.IsListening && network.IsServer)
            {
                foreach (var cargo in FindCargo(from.BoardingArea))
                {
                    cargo.MoveBy(offset);
                }
            }

            _currentFloor = targetFloor;
            LightFloor(targetFloor, false);
            if (to.Door.Audio != null)
            {
                to.Door.Audio.PlayArrival();
            }

            to.Door.Open();
            IsMoving = false;
            if (_pendingFloors.Count > 0)
            {
                Run(_pendingFloors.Dequeue());
            }
        }

        // 그 층을 가리키는 버튼(모든 칸의 층 버튼과 그 층의 호출 버튼)을 켜거나 끈다. 칸이 도착하면 끈다.
        private void LightFloor(int floor, bool lit)
        {
            foreach (var button in _buttons)
            {
                if (
                    button.Floor == floor
                    && button.TryGetComponent<ElevatorButtonLamp>(out var lamp)
                )
                {
                    lamp.SetLit(lit);
                }
            }
        }

        // 버튼을 누를 수 있을 만큼 이 엘리베이터(어느 층 칸이든) 가까이 있는지. 서버가 요청자 위치를 확인할 때 쓴다.
        public bool IsNear(Vector3 position, float distance)
        {
            foreach (var stop in _stops)
            {
                var area = stop.BoardingArea;
                if (
                    Vector3.Distance(area.transform.TransformPoint(area.center), position)
                    <= distance
                )
                {
                    return true;
                }
            }

            return false;
        }

        // 플레이어 위치는 소유자가 정한다. 남의 캐릭터는 그 소유자 PC가 옮긴 결과를 받으므로 건드리지 않는다.
        private static void MoveRider(CharacterController rider, Vector3 offset)
        {
            var networkObject = rider.GetComponent<NetworkObject>();
            if (networkObject != null && networkObject.IsSpawned && !networkObject.IsOwner)
            {
                return;
            }

            // CharacterController는 켜진 채로 위치를 바꾸면 무시되므로 잠깐 끈다.
            rider.enabled = false;
            var target = rider.transform.position + offset;
            var networkTransform = rider.GetComponent<NetworkTransform>();
            if (networkTransform != null && networkTransform.IsSpawned)
            {
                // 다른 PC에서 층 사이를 미끄러지듯 보간하지 않고 한 번에 옮겨 보이게 한다.
                networkTransform.Teleport(
                    target,
                    rider.transform.rotation,
                    rider.transform.localScale
                );
            }
            else
            {
                rider.transform.position = target;
            }

            rider.enabled = true;
        }

        private IEnumerator Shake(Stop stop, float duration)
        {
            var origin = stop.Interior.localPosition;
            var intensities = Array.ConvertAll(stop.Lights, light => light.intensity);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                stop.Interior.localPosition =
                    origin + UnityEngine.Random.insideUnitSphere * _shakeAmount;
                for (int i = 0; i < stop.Lights.Length; i++)
                {
                    stop.Lights[i].intensity =
                        intensities[i] * (UnityEngine.Random.value < 0.15f ? 0.2f : 1f);
                }

                yield return null;
            }

            stop.Interior.localPosition = origin;
            for (int i = 0; i < stop.Lights.Length; i++)
            {
                stop.Lights[i].intensity = intensities[i];
            }
        }

        private static List<NavMeshAgent> FindAgentRiders(BoxCollider area)
        {
            var riders = new List<NavMeshAgent>();
            var hits = Physics.OverlapBox(
                area.transform.TransformPoint(area.center),
                Vector3.Scale(area.size, area.transform.lossyScale) * 0.5f,
                area.transform.rotation
            );
            foreach (var hit in hits)
            {
                // 플레이어 표시(MonsterTarget)가 있는 에이전트만. 괴물은 실제 게임처럼 타지 못한다.
                var rider = hit.GetComponentInParent<NavMeshAgent>();
                if (
                    rider != null
                    && rider.GetComponent<MonsterTarget>() != null
                    && !riders.Contains(rider)
                )
                {
                    riders.Add(rider);
                }
            }

            return riders;
        }

        // 서버가 버린 아이템 자리를 정할 때 쓴다. 칸이 이미 떠난 층의 칸 안이면 지금 칸이 있는 층의 같은 자리로 바꾼다.
        // 버린 사람의 PC는 아직 도착 전이라 서버에는 그 사람이 떠난 칸에 있는 것으로 보이는 짧은 틈이 있다.
        // 칸이 움직이는 중이면 도착할 때 함께 옮겨지므로 그대로 둔다.
        public static Vector3 FollowCar(Vector3 position)
        {
            foreach (var shaft in FindObjectsByType<ElevatorShaft>(FindObjectsSortMode.None))
            {
                if (shaft.IsMoving)
                {
                    continue;
                }

                var current = shaft._stops[shaft._currentFloor].BoardingArea;
                foreach (var stop in shaft._stops)
                {
                    if (stop.BoardingArea != current && Contains(stop.BoardingArea, position))
                    {
                        return position
                            + current.transform.position
                            - stop.BoardingArea.transform.position;
                    }
                }
            }

            return position;
        }

        // 탑승 범위 상자 안인지. 바닥에 놓인 물건은 바닥 면과 높이가 거의 같아 아래쪽에 여유를 둔다.
        private static bool Contains(BoxCollider area, Vector3 position)
        {
            Vector3 local = area.transform.InverseTransformPoint(position) - area.center;
            Vector3 half = area.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x
                && Mathf.Abs(local.z) <= half.z
                && local.y >= -half.y - CargoFloorMargin
                && local.y <= half.y;
        }

        // 충돌체가 상자에 걸쳐도 놓인 자리가 칸 밖이면 옮기지 않는다.
        private static List<IElevatorCargo> FindCargo(BoxCollider area)
        {
            var cargo = new List<IElevatorCargo>();
            var hits = Physics.OverlapBox(
                area.transform.TransformPoint(area.center),
                Vector3.Scale(area.size, area.transform.lossyScale) * 0.5f,
                area.transform.rotation,
                Physics.AllLayers,
                QueryTriggerInteraction.Collide
            );
            foreach (var hit in hits)
            {
                var item = hit.GetComponentInParent<IElevatorCargo>();
                if (item != null && !cargo.Contains(item) && Contains(area, item.Position))
                {
                    cargo.Add(item);
                }
            }

            return cargo;
        }

        private static List<CharacterController> FindRiders(BoxCollider area)
        {
            var riders = new List<CharacterController>();
            var hits = Physics.OverlapBox(
                area.transform.TransformPoint(area.center),
                Vector3.Scale(area.size, area.transform.lossyScale) * 0.5f,
                area.transform.rotation
            );
            foreach (var hit in hits)
            {
                if (hit is CharacterController rider && !riders.Contains(rider))
                {
                    riders.Add(rider);
                }
            }

            return riders;
        }
    }
}
