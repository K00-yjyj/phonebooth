using System.Collections.Generic;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Escape
{
    // 서버가 한 단계 동안 플레이어마다 살아 있던 시간·걸은 거리·통화 시간을 잰다.
    // 결과를 확정할 때(ElevatorSync) RoundPlayerResult에 실어 모두에게 보내고, 사이트 전적에도 그 값이 올라간다.
    // 재세동기로 부활하면 다시 이어서 센다. 게임 씬을 열 때마다 새로 만들어 단계마다 0부터 센다.
    public sealed class RoundStats : MonoBehaviour
    {
        // 한 프레임에 이보다 많이 움직이면 엘리베이터·스폰·부활 순간이동으로 보고 거리에 넣지 않는다(PlayerSfx와 같은 기준).
        private const float TeleportStepDistance = 1f;

        // 죽는 순간 통화가 먼저 끊길 수 있어, 이 시간 안에 통화 중이었으면 통화 중 사망으로 본다.
        private const float CallDeathGraceSeconds = 0.5f;

        // 괴물은 판 시작 뒤에 스폰되므로 이 간격으로 찾아 사건을 구독한다.
        private const float MonsterSearchInterval = 1f;

        public sealed class Entry
        {
            public float AliveSeconds;
            public float Distance;
            public float CallSeconds;

            // 이 단계에서 받은 피격 수. PlayerHealth.Hits는 쓰러지기 전 체력 칸(최대 2)이고 회복·부활하면 0으로
            // 돌아가므로, 그 값이 늘어날 때마다 더해 둔다.
            public int Hits;

            // 괴물이 이 사람 목소리를 흉내 낸 횟수와 이 사람을 쫓기 시작한 횟수(결과 칭호용).
            public int Mimicked;
            public int Chased;

            // 한 번이라도 통화 중에 죽었는지.
            public bool DiedInCall;

            // 재세동기로 살아난 횟수, 다른 사람을 살린 횟수, 이 단계에서 죽은 횟수(부활하면 다시 죽을 수 있다).
            public int Revived;
            public int Revives;
            public int Deaths;

            internal Vector3 LastPosition;
            internal bool HasPosition;
            internal bool WasDead;
            internal int LastHits;
            internal bool HasHits;
            internal float LastInCallAt = float.NegativeInfinity;
        }

        private static readonly Entry _empty = new Entry();
        private readonly Dictionary<ulong, Entry> _entries = new Dictionary<ulong, Entry>();
        private MonsterBrain _monster;
        private MonsterVoiceMimic _mimic;
        private float _nextMonsterSearch;

        public static RoundStats Current { get; private set; }

        // 서버 전용. 기록이 없는 사람은 모두 0이다.
        public static Entry Of(ulong clientId)
        {
            return Current != null && Current._entries.TryGetValue(clientId, out var entry)
                ? entry
                : _empty;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != NetworkSession.GameSceneName)
            {
                return;
            }

            var holder = new GameObject("[RoundStats]");
            SceneManager.MoveGameObjectToScene(holder, scene);
            Current = holder.AddComponent<RoundStats>();
        }

        private void OnEnable()
        {
            PlayerHealth.RevivedBy += OnRevived;
        }

        private void OnDestroy()
        {
            PlayerHealth.RevivedBy -= OnRevived;
            if (_monster != null)
            {
                _monster.ChaseStarted -= OnChaseStarted;
            }

            if (_mimic != null)
            {
                _mimic.Mimicked -= OnMimicked;
            }

            if (Current == this)
            {
                Current = null;
            }
        }

        private void Update()
        {
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsServer)
            {
                return;
            }

            FindMonster();
            foreach (var client in network.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player == null || !player.TryGetComponent(out PlayerHealth health))
                {
                    continue;
                }

                var entry = EntryOf(client.ClientId);
                // 처음 본 값은 기준으로만 둔다. 다음 단계로 이어진 사람은 지난 단계 체력 칸을 갖고 시작하고
                // (RoundContinuation), 늦게 들어온 사람은 쓰러진 칸으로 시작하므로(KillOnLateJoin) 피격으로 세지 않는다.
                int hits = health.Hits;
                if (entry.HasHits && hits > entry.LastHits)
                {
                    entry.Hits += hits - entry.LastHits;
                }

                entry.LastHits = hits;
                entry.HasHits = true;

                // 죽어 있는 동안은 세지 않고, 부활한 자리에서 거리를 새로 잇는다.
                if (health.IsDead)
                {
                    if (!entry.WasDead && Time.time - entry.LastInCallAt <= CallDeathGraceSeconds)
                    {
                        entry.DiedInCall = true;
                    }

                    // 살아 있는 걸 본 적이 있을 때만 센다. 쓰러진 채 시작한 늦은 입장은 죽음이 아니다.
                    if (!entry.WasDead && entry.HasPosition)
                    {
                        entry.Deaths++;
                    }

                    entry.WasDead = true;
                    entry.HasPosition = false;
                    continue;
                }

                entry.WasDead = false;

                entry.AliveSeconds += Time.deltaTime;
                Vector3 position = player.transform.position;
                if (entry.HasPosition)
                {
                    float step = Vector3.Distance(position, entry.LastPosition);
                    if (step <= TeleportStepDistance)
                    {
                        entry.Distance += step;
                    }
                }

                entry.LastPosition = position;
                entry.HasPosition = true;
                if (IsInCall(client.ClientId))
                {
                    entry.CallSeconds += Time.deltaTime;
                    entry.LastInCallAt = Time.time;
                }
            }
        }

        private Entry EntryOf(ulong clientId)
        {
            if (!_entries.TryGetValue(clientId, out var entry))
            {
                entry = new Entry();
                _entries.Add(clientId, entry);
            }

            return entry;
        }

        private void FindMonster()
        {
            if (_monster != null || Time.time < _nextMonsterSearch)
            {
                return;
            }

            _nextMonsterSearch = Time.time + MonsterSearchInterval;
            _monster = FindAnyObjectByType<MonsterBrain>();
            if (_monster == null)
            {
                return;
            }

            _monster.ChaseStarted += OnChaseStarted;
            _mimic = _monster.GetComponent<MonsterVoiceMimic>();
            if (_mimic != null)
            {
                _mimic.Mimicked += OnMimicked;
            }
        }

        private void OnChaseStarted()
        {
            var target = _monster.Chased;
            if (target != null && target.TryGetComponent(out NetworkObject networkObject))
            {
                EntryOf(networkObject.OwnerClientId).Chased++;
            }
        }

        private void OnMimicked(ulong clientId)
        {
            EntryOf(clientId).Mimicked++;
        }

        private void OnRevived(ulong revivedClientId, ulong reviverClientId)
        {
            EntryOf(revivedClientId).Revived++;
            EntryOf(reviverClientId).Revives++;
        }

        private static bool IsInCall(ulong clientId)
        {
            foreach (var booth in TelephoneBooth.All)
            {
                if (booth != null && booth.Holder == clientId && booth.State == BoothState.InCall)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
