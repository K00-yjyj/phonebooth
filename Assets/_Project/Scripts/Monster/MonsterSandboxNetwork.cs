using Unity.Multiplayer.PlayMode;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    // 임시: MonsterSandbox 씬 전용. 호스트·클라이언트에서 환풍구 동기화(MonsterVentSync)를 확인한다.
    // 메인 에디터는 호스트, Multiplayer Play Mode 가상 플레이어는 클라이언트로 시작한다.
    // 실제 게임 씬에 환풍구 지점이 생겨 거기서 확인할 수 있으면 이 파일과 씬의 NetworkManager를 지운다.
    [DefaultExecutionOrder(-100)]
    public sealed class MonsterSandboxNetwork : MonoBehaviour
    {
        [SerializeField]
        private NetworkManager _network;

        [SerializeField]
        private MonsterBrain _monster;

        // 호스트가 시작한 뒤 이 시간이 지나면 2층 소리를 들려줘 괴물을 환풍구로 보낸다.
        // 1층 순찰 위치에서는 2층 소리가 들리지 않는 거리라 듣기 판정 없이 직접 전달한다.
        [SerializeField]
        private float _noiseDelay = 5f;

        [SerializeField]
        private Vector3 _noisePosition = new Vector3(45f, 9f, -10f);

        private string _role;
        private bool _noiseSent;
        private Renderer[] _monsterRenderers;
        private bool _lastVisible = true;
        private bool[] _lastShaking;
        private float _nextStatusLog = 1f;

        private void Awake()
        {
            _monsterRenderers = _monster.GetComponentsInChildren<Renderer>(true);
            _network.OnClientConnectedCallback += OnClientConnected;
            _monster.VentEntered += OnVentEntered;
            _monster.VentExited += OnVentExited;
        }

        // Netcode 메시지 등록이 씬 Awake 뒤에 끝나므로 Start에서 시작한다.
        // 괴물 Start보다 먼저 시작해야 클라이언트에서 괴물 AI가 꺼진다(실행 순서 -100).
        private void Start()
        {
            if (CurrentPlayer.IsMainEditor)
            {
                _role = "Host";
                Log($"StartHost {_network.StartHost()}");
            }
            else
            {
                _role = "Client";
                Log($"StartClient {_network.StartClient()}");
            }

            _lastShaking = new bool[MonsterVent.Active.Count];

            // 씬의 괴물은 NavMesh가 생긴 뒤 켜지므로 호스트 시작 때 스폰되지 않았을 수 있다.
            NetworkObject monsterObject = _monster.GetComponent<NetworkObject>();
            if (_network.IsServer && !monsterObject.IsSpawned)
            {
                monsterObject.Spawn();
                Log("monster spawned manually");
            }

            Log(
                $"brain.enabled={_monster.enabled} agent.enabled={_monster.GetComponent<NavMeshAgent>().enabled}"
            );
        }

        private void OnDestroy()
        {
            _network.OnClientConnectedCallback -= OnClientConnected;
            _monster.VentEntered -= OnVentEntered;
            _monster.VentExited -= OnVentExited;
        }

        private void Update()
        {
            // 괴물 Start가 지난 뒤의 AI 상태와 애니메이터 속도를 3초마다 남겨 호스트·클라이언트를 비교한다.
            if (Time.timeSinceLevelLoad >= _nextStatusLog)
            {
                _nextStatusLog = Time.timeSinceLevelLoad + 3f;
                Animator animator = _monster.GetComponentInChildren<Animator>();
                Log(
                    $"brain.enabled={_monster.enabled} agent.enabled={_monster.GetComponent<NavMeshAgent>().enabled}"
                        + $" state={_monster.State} pos={_monster.transform.position}"
                        + $" animSpeed={(animator != null ? animator.GetFloat("Speed") : -1f):F2}"
                );
            }

            if (_role == "Host" && !_noiseSent && Time.timeSinceLevelLoad >= _noiseDelay)
            {
                _noiseSent = true;
                _monster.HearNoise(_noisePosition);
                Log($"HearNoise {_noisePosition} state={_monster.State}");
            }

            bool visible = _monsterRenderers.Length > 0 && _monsterRenderers[0].enabled;
            if (visible != _lastVisible)
            {
                _lastVisible = visible;
                Log($"monster visible={visible} pos={_monster.transform.position}");
            }

            for (int i = 0; i < MonsterVent.Active.Count && i < _lastShaking.Length; i++)
            {
                MonsterVent vent = MonsterVent.Active[i];
                if (vent.IsShaking != _lastShaking[i])
                {
                    _lastShaking[i] = vent.IsShaking;
                    Log($"vent {vent.name} shaking={vent.IsShaking}");
                }
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            Log($"client connected {clientId} (local {_network.LocalClientId})");
        }

        private void OnVentEntered(MonsterVent vent)
        {
            Log($"VentEntered {vent.name} pos={_monster.transform.position}");
        }

        private void OnVentExited(MonsterVent vent)
        {
            Log($"VentExited {vent.name} pos={_monster.transform.position}");
        }

        private void Log(string message)
        {
            Debug.Log($"[SandboxNet {_role}] t={Time.timeSinceLevelLoad:F2} {message}");
        }
    }
}
