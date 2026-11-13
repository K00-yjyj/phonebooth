using System.Collections;
using System.Reflection;
using FactoryEscape.Exploration;
using FactoryEscape.Items;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 1인칭으로 PDA 지도를 들고 걷는 컷. 컷 카메라 없이 내 플레이어 카메라 화면을 그대로 쓴다.
    // 내 캐릭터를 Path 첫 점에 세우고 손전등을 켜고 PDA를 연 뒤, 점을 차례로 따라 걷게 한다.
    // 게임 입력(키보드·마우스)은 막고 이 스크립트가 몸과 시선을 옮긴다. 컷이 꺼지면 PDA를 닫고 입력을 돌려준다.
    // 판 시작 직후라 지도가 비어 있으므로, Reveal Map이면 이 층 방을 모두 직접 탐사한 것으로 채운다(호스트에서만 된다).
    public sealed class TrailerPdaWalk : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [SerializeField]
        private Transform[] _path;

        // 게임 걷기 속도와 비슷하게 둔다.
        [SerializeField, Min(0.1f)]
        private float _speed = 2.6f;

        [SerializeField, Min(1f)]
        private float _turnDegreesPerSecond = 120f;

        // 시선을 내리는 각도(도). 양수면 아래를 본다.
        [SerializeField]
        private float _pitch = 12f;

        [SerializeField]
        private bool _flashlight = true;

        [SerializeField]
        private bool _revealMap = true;

        // PDA를 꺼내기 전에 서 있는 시간(초).
        [SerializeField, Min(0f)]
        private float _openDelay = 0.2f;

        // PDA를 든 뒤 걷기 시작하기까지의 시간(초). 지도를 먼저 보여 준다.
        [SerializeField, Min(0f)]
        private float _walkDelay = 0.8f;

        private FirstPersonPlayerController _player;
        private PdaController _pda;

        private void OnEnable()
        {
            StartCoroutine(Run());
        }

        private void OnDisable()
        {
            FirstPersonPlayerController.InputBlocked = false;
            if (_pda != null)
            {
                _pda.Close();
            }
        }

        private IEnumerator Run()
        {
            var network = NetworkManager.Singleton;
            var playerObject = network != null ? network.LocalClient?.PlayerObject : null;
            if (playerObject == null || _path == null || _path.Length < 2)
            {
                Debug.LogError("[Trailer] 내 플레이어나 PDA 걷기 경로가 없습니다.");
                yield break;
            }

            _player = playerObject.GetComponent<FirstPersonPlayerController>();
            var body = _player.GetComponent<CharacterController>();
            body.enabled = false;
            _player.transform.SetPositionAndRotation(
                _path[0].position,
                Quaternion.Euler(0f, YawTo(_path[0].position, _path[1].position), 0f)
            );
            body.enabled = true;

            if (_revealMap)
            {
                RevealFloor(playerObject.GetComponent<PlayerExploration>());
            }

            if (_flashlight)
            {
                TurnOnFlashlight(network.LocalClientId);
            }

            // Open은 입력이 막혀 있으면 열리지 않으므로 연 뒤에 막는다.
            yield return new WaitForSeconds(_openDelay);
            _pda = FindAnyObjectByType<PdaController>();
            while (_pda != null && !_pda.IsOpen)
            {
                _pda.Open();
                yield return null;
            }

            FirstPersonPlayerController.InputBlocked = true;
            SetPitch();
            yield return new WaitForSeconds(_walkDelay);

            for (int i = 1; i < _path.Length; i++)
            {
                var target = _path[i].position;
                while (true)
                {
                    var flat = target - _player.transform.position;
                    flat.y = 0f;
                    if (flat.magnitude < 0.05f)
                    {
                        break;
                    }

                    _player.transform.rotation = Quaternion.RotateTowards(
                        _player.transform.rotation,
                        Quaternion.LookRotation(flat),
                        _turnDegreesPerSecond * Time.deltaTime
                    );
                    // 몸을 돌리는 동안에도 앞으로 걸어 모퉁이를 둥글게 돈다.
                    body.Move(Vector3.ClampMagnitude(flat, _speed * Time.deltaTime));
                    yield return null;
                }
            }
        }

        // 입력이 막혀 있으면 게임이 시선을 다시 바꾸지 않으므로 한 번만 맞춘다.
        private void SetPitch()
        {
            var type = typeof(FirstPersonPlayerController);
            type.GetField("_pitch", Private).SetValue(_player, _pitch);
            _player.FlashlightAimTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        // 게임에서는 서버가 방에 들어갈 때마다 기록한다. 같은 목록에 이 층 방을 모두 넣는다.
        private void RevealFloor(PlayerExploration exploration)
        {
            var map = FindAnyObjectByType<PdaMapSource>();
            if (exploration == null || map == null || !exploration.IsServer)
            {
                return;
            }

            map.RefreshLayout();
            var type = typeof(PlayerExploration);
            var visited =
                (NetworkList<int>)type.GetField("_visitedRooms", Private).GetValue(exploration);
            var known =
                (NetworkList<int>)type.GetField("_knownRooms", Private).GetValue(exploration);
            int floor = Mathf.FloorToInt((_player.transform.position.y + 0.5f) / 9f);
            for (int i = 0; i < map.Rooms.Count; i++)
            {
                if (map.Rooms[i].Floor != floor)
                {
                    continue;
                }

                if (!visited.Contains(i))
                {
                    visited.Add(i);
                }

                if (!known.Contains(i))
                {
                    known.Add(i);
                }
            }
        }

        // 게임 손전등 켜기(서버 저장)와 같은 경로로 켠다. 배터리는 가득 채운다.
        private static void TurnOnFlashlight(ulong clientId)
        {
            var flashlights = Flashlights.Instance;
            if (flashlights == null || !flashlights.IsServer)
            {
                return;
            }

            typeof(Flashlights)
                .GetMethod("Store", Private)
                .Invoke(flashlights, new object[] { clientId, true, 1f });
        }

        private static float YawTo(Vector3 from, Vector3 to)
        {
            var flat = to - from;
            return Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        }
    }
}
