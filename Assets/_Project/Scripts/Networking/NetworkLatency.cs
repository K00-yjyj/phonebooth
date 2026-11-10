using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Networking
{
    // 통계 HUD에 보여 줄 왕복 지연(핑). UnityTransport의 RTT는 신뢰 전송 패킷의 응답으로 재므로 로비처럼 보낼 게 없는 동안은
    // 접속 때 잰 값에 멈추고, 한 번 잰 값은 양쪽 프레임 대기만큼 들쭉날쭉하다(도쿄 Relay 실측: 망 약 80ms에 82~264ms).
    // 그래서 0.5초마다 빈 메시지를 양방향으로 보내 측정을 이어 가고, 최근 2초 안의 최솟값을 핑으로 쓴다.
    // 최솟값이 프레임 대기를 뺀 실제 망 지연에 가장 가깝다.
    public sealed class NetworkLatency : MonoBehaviour
    {
        private const float KeepaliveSeconds = 0.5f;
        private const float WindowSeconds = 2f;
        private const string KeepaliveMessage = "LatencyKeepalive";

        private static NetworkLatency _instance;

        // 0은 아직 측정이 없는 칸이다.
        private readonly ulong[] _window = new ulong[(int)(WindowSeconds / KeepaliveSeconds)];
        private int _slot;
        private ulong _frameMin = ulong.MaxValue;
        private float _elapsed;
        private bool _wasConnected;

        // 끊김 보고용. 연결이 끊기면 창은 바로 비우므로, 마지막으로 잰 핑(ms)을 따로 둔다. 없으면 -1.
        public static int LastKnownRtt { get; private set; } = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateRuntime()
        {
            var root = new GameObject("NetworkLatency");
            DontDestroyOnLoad(root);
            _instance = root.AddComponent<NetworkLatency>();
        }

        // 방장은 참가자 중 가장 느린 연결, 참가자는 서버까지의 값이다. 연결 전이거나 아직 잰 값이 없으면 false.
        public static bool TryGetRtt(out ulong milliseconds)
        {
            milliseconds = ulong.MaxValue;
            if (_instance == null)
            {
                return false;
            }

            foreach (ulong sample in _instance._window)
            {
                if (sample > 0)
                {
                    milliseconds = Math.Min(milliseconds, sample);
                }
            }

            return milliseconds != ulong.MaxValue;
        }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            bool connected =
                manager != null
                && manager.IsListening
                && !manager.ShutdownInProgress
                && (manager.IsServer || manager.IsConnectedClient);
            if (!connected)
            {
                Array.Clear(_window, 0, _window.Length);
                _frameMin = ulong.MaxValue;
                _elapsed = 0f;
                _wasConnected = false;
                return;
            }

            if (!_wasConnected)
            {
                _wasConnected = true;
                LastKnownRtt = -1;
            }

            // 응답이 올 때마다 바뀌는 값이라 매 프레임 읽어야 측정을 놓치지 않는다.
            var transport = manager.NetworkConfig.NetworkTransport;
            ulong current = 0;
            if (manager.IsServer)
            {
                foreach (ulong clientId in manager.ConnectedClientsIds)
                {
                    if (clientId != manager.LocalClientId)
                    {
                        current = Math.Max(current, transport.GetCurrentRtt(clientId));
                    }
                }
            }
            else
            {
                current = transport.GetCurrentRtt(NetworkManager.ServerClientId);
            }
            if (current > 0)
            {
                _frameMin = Math.Min(_frameMin, current);
            }

            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed < KeepaliveSeconds)
            {
                return;
            }
            _elapsed = 0f;
            _window[_slot] = _frameMin == ulong.MaxValue ? 0 : _frameMin;
            _slot = (_slot + 1) % _window.Length;
            _frameMin = ulong.MaxValue;
            if (TryGetRtt(out ulong latest))
            {
                LastKnownRtt = (int)latest;
            }

            SendKeepalive(manager);
        }

        // 받는 쪽은 처리할 게 없어 핸들러를 두지 않는다. 등록되지 않은 이름의 메시지는 Netcode가 조용히 버린다.
        private static void SendKeepalive(NetworkManager manager)
        {
            var messaging = manager.CustomMessagingManager;
            if (messaging == null)
            {
                return;
            }

            using var writer = new FastBufferWriter(1, Allocator.Temp);
            writer.WriteByteSafe(0);
            if (manager.IsServer)
            {
                foreach (ulong clientId in manager.ConnectedClientsIds)
                {
                    if (clientId != manager.LocalClientId)
                    {
                        messaging.SendNamedMessage(
                            KeepaliveMessage,
                            clientId,
                            writer,
                            NetworkDelivery.Reliable
                        );
                    }
                }
            }
            else
            {
                messaging.SendNamedMessage(
                    KeepaliveMessage,
                    NetworkManager.ServerClientId,
                    writer,
                    NetworkDelivery.Reliable
                );
            }
        }
    }
}
