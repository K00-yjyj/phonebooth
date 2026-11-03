using System.Collections.Generic;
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

        public sealed class Entry
        {
            public float AliveSeconds;
            public float Distance;
            public float CallSeconds;
            internal Vector3 LastPosition;
            internal bool HasPosition;
        }

        private static readonly Entry _empty = new Entry();
        private readonly Dictionary<ulong, Entry> _entries = new Dictionary<ulong, Entry>();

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

        private void OnDestroy()
        {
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

            foreach (var client in network.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player == null || !player.TryGetComponent(out PlayerHealth health))
                {
                    continue;
                }

                if (!_entries.TryGetValue(client.ClientId, out var entry))
                {
                    entry = new Entry();
                    _entries.Add(client.ClientId, entry);
                }

                // 죽어 있는 동안은 세지 않고, 부활한 자리에서 거리를 새로 잇는다.
                if (health.IsDead)
                {
                    entry.HasPosition = false;
                    continue;
                }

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
                }
            }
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
