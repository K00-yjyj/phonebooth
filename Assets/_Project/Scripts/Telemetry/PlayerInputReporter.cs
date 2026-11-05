using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Telemetry
{
    // 플레이어 본인(owner)이 매치 로그 샘플 주기마다 입력 상태를 서버에 보낸다(S15P31E107-492).
    // 호스트는 동기화된 위치·pitch만 알고 키 입력·PDA·로컬 조준은 모르므로 봇 학습용으로 따로 받는다.
    // 서버는 마지막 샘플만 들고 있고 MatchRecorder가 pos에 ix·iz·keys·look으로 합친다. 매치 로그가 꺼져 있으면 보내지 않는다.
    public sealed class PlayerInputReporter : NetworkBehaviour
    {
        [System.Flags]
        public enum Keys : byte
        {
            None = 0,
            Sprint = 1,
            Crouch = 2,
            Interact = 4,
            Pda = 8,
        }

        public struct Sample
        {
            public sbyte MoveX;
            public sbyte MoveZ;
            public Keys Keys;
            public ulong LookObjectId;
            public double ServerTime;
        }

        // 이보다 오래된 샘플은 쓰지 않는다(연결이 끊겼거나 보내지 않는 상태).
        private const float StaleSeconds = 2f;

        private FirstPersonPlayerController _controller;
        private PdaController _pda;
        private float _interval = 0.5f;
        private float _nextSend;
        private bool _reporting;
        private Sample _last;
        private bool _hasLast;

        // 서버에서 읽는다.
        public bool TryGetRecent(out Sample sample)
        {
            sample = _last;
            return _hasLast && NetworkManager.ServerTime.Time - _last.ServerTime <= StaleSeconds;
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner)
            {
                return;
            }

            var settings = MatchTelemetrySettings.Load();
            _reporting = settings != null && settings.Enabled;
            if (settings != null)
            {
                _interval = settings.IdleSampleSeconds;
            }

            _controller = GetComponent<FirstPersonPlayerController>();
        }

        private void Update()
        {
            if (
                !_reporting
                || !IsOwner
                || !IsSpawned
                || _controller == null
                || Time.time < _nextSend
            )
            {
                return;
            }

            _nextSend = Time.time + _interval;
            if (_controller.IsDead)
            {
                return;
            }

            if (_pda == null)
            {
                _pda = FindFirstObjectByType<PdaController>();
            }

            Keys keys = Keys.None;
            if (!FirstPersonPlayerController.InputBlocked)
            {
                if (Input.GetKey(GameSettings.GetKey(GameControlAction.Sprint)))
                {
                    keys |= Keys.Sprint;
                }

                if (Input.GetKey(GameSettings.GetKey(GameControlAction.Crouch)))
                {
                    keys |= Keys.Crouch;
                }

                if (Input.GetKey(GameSettings.GetKey(GameControlAction.Interact)))
                {
                    keys |= Keys.Interact;
                }
            }

            if (_pda != null && _pda.IsOpen)
            {
                keys |= Keys.Pda;
            }

            // 조준 대상은 상호작용 판정과 같은 콜라이더다. 서버가 NetworkObject ID로 미션·부스를 찾는다.
            ulong look = 0;
            var aimed = _controller.FindInteractionCollider();
            if (aimed != null)
            {
                var networkObject = aimed.GetComponentInParent<NetworkObject>();
                if (networkObject != null)
                {
                    look = networkObject.NetworkObjectId;
                }
            }

            ReportRpc(
                Axis(GameControlAction.MoveLeft, GameControlAction.MoveRight),
                Axis(GameControlAction.MoveBackward, GameControlAction.MoveForward),
                (byte)keys,
                look
            );
        }

        private static sbyte Axis(GameControlAction negative, GameControlAction positive)
        {
            if (FirstPersonPlayerController.InputBlocked)
            {
                return 0;
            }

            sbyte value = 0;
            if (Input.GetKey(GameSettings.GetKey(negative)))
            {
                value -= 1;
            }

            if (Input.GetKey(GameSettings.GetKey(positive)))
            {
                value += 1;
            }

            return value;
        }

        [Rpc(SendTo.Server)]
        private void ReportRpc(
            sbyte moveX,
            sbyte moveZ,
            byte keys,
            ulong lookObjectId,
            RpcParams rpcParams = default
        )
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId)
            {
                return;
            }

            _last = new Sample
            {
                MoveX = moveX,
                MoveZ = moveZ,
                Keys = (Keys)keys,
                LookObjectId = lookObjectId,
                ServerTime = NetworkManager.ServerTime.Time,
            };
            _hasLast = true;
        }
    }
}
