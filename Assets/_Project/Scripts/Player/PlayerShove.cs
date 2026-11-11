using System;
using System.Collections.Generic;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Player
{
    // 팀원 밀기. NetworkPlayer 루트에 붙고, 자식 ShoveTarget의 KeyInteraction(player.shove, 기본 Space)이
    // 이 플레이어를 바라보는 다른 사람의 입력과 안내를 맡는다. On Pressed에 Shove를 연결한다.
    // 루트의 KeyInteraction은 item.use가 쓰므로 자식에 둔다(DisallowMultipleComponent).
    // 서버가 거리·생존·쿨타임을 확인하고, 밀린 사람 피어가 CharacterController로 옮겨 벽은 통과하지 않는다.
    [RequireComponent(typeof(FirstPersonPlayerController))]
    public sealed class PlayerShove : NetworkBehaviour
    {
        private const float CooldownSeconds = 1f;

        // 캐릭터 지름(0.7 m)의 두 배쯤 밀린다.
        private const float PushDistance = 1.5f;

        // 밀린 사람 화면이 툭 끊기지 않게 처음 빠르고 끝에서 천천히 멈춘다(ease-out).
        private const float PushSeconds = 0.4f;

        // 안내 거리(2.75 m, 카메라→몸 표면)에 몸 반지름과 위치 지연을 더한 서버 허용 거리.
        private const float ServerReach = 3.5f;

        // 네트워크 지연으로 1초 간격 입력이 조금 빨리 도착해도 거절하지 않는다.
        private const float ServerCooldownSeconds = CooldownSeconds * 0.9f;

        private static readonly Dictionary<ulong, float> _nextServerShove = new();
        private static float _nextLocalShove;

        [SerializeField]
        private KeyInteraction _interaction;

        private FirstPersonPlayerController _player;
        private CharacterController _body;
        private Vector3 _pushDirection;
        private float _pushElapsed = PushSeconds;

        // 밀기가 확정되면 모든 피어에서 (미는 사람, 밀린 사람)으로 한 번 알린다. 밀기 모션은 여기에 연결한다.
        public static event Action<FirstPersonPlayerController, FirstPersonPlayerController> Shoved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _nextServerShove.Clear();
            _nextLocalShove = 0f;
            Shoved = null;
        }

        private void Awake()
        {
            _player = GetComponent<FirstPersonPlayerController>();
            _body = GetComponent<CharacterController>();
        }

        private void Update()
        {
            if (_interaction != null)
            {
                _interaction.SetAvailable(
                    IsSpawned && !IsOwner && !_player.IsDead && !_player.IsHiding
                );
            }

            if (_pushElapsed >= PushSeconds)
            {
                return;
            }

            float before = PushedDistance(_pushElapsed);
            _pushElapsed = Mathf.Min(_pushElapsed + Time.deltaTime, PushSeconds);
            if (_body.enabled && !_player.IsDead && !_player.IsHiding)
            {
                _body.Move(_pushDirection * (PushedDistance(_pushElapsed) - before));
            }
        }

        private static float PushedDistance(float elapsed)
        {
            float remaining = 1f - elapsed / PushSeconds;
            return PushDistance * (1f - remaining * remaining * remaining);
        }

        // 밀 사람의 피어에서 KeyInteraction이 호출한다. 이 컴포넌트는 밀릴 사람의 것이다.
        public void Shove()
        {
            if (!IsSpawned || Time.unscaledTime < _nextLocalShove)
            {
                return;
            }

            _nextLocalShove = Time.unscaledTime + CooldownSeconds;
            RequestShoveRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestShoveRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var shover = NetworkManager.ConnectedClients.TryGetValue(sender, out var client)
                ? client.PlayerObject?.GetComponent<FirstPersonPlayerController>()
                : null;
            if (shover == null || shover == _player || shover.IsDead || _player.IsDead)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (_nextServerShove.TryGetValue(sender, out float next) && now < next)
            {
                return;
            }

            Vector3 direction = transform.position - shover.transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > ServerReach * ServerReach)
            {
                return;
            }

            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = shover.transform.forward;
                direction.y = 0f;
            }

            _nextServerShove[sender] = now + ServerCooldownSeconds;
            ShoveRpc(shover.NetworkObject, direction.normalized);
        }

        [Rpc(SendTo.Everyone)]
        private void ShoveRpc(NetworkObjectReference shover, Vector3 direction)
        {
            if (IsOwner)
            {
                _pushDirection = direction;
                _pushElapsed = 0f;
            }

            if (shover.TryGet(out var shoverObject))
            {
                Shoved?.Invoke(shoverObject.GetComponent<FirstPersonPlayerController>(), _player);
            }
        }
    }
}
