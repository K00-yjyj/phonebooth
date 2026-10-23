using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 환풍구 안에 있는 동안 괴물을 숨기는 것과 환풍구 연출을 클라이언트에 전달한다.
    // 판단과 호스트 화면은 서버의 MonsterBrain이 맡고, 여기서는 그 결과만 보낸다.
    [RequireComponent(typeof(MonsterBrain), typeof(NetworkTransform))]
    public sealed class MonsterVentSync : NetworkBehaviour
    {
        // 환풍구는 네트워크 오브젝트가 아닐 수 있어 위치로 찾는다.
        private const float VentMatchDistance = 0.5f;

        private readonly NetworkVariable<bool> _inVent = new NetworkVariable<bool>();

        private MonsterBrain _brain;
        private NetworkTransform _networkTransform;

        public bool IsInVent => _inVent.Value;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _networkTransform = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _brain.VentEntered += OnVentEntered;
                _brain.VentExited += OnVentExited;
                return;
            }

            // 늦게 들어온 클라이언트는 이미 환풍구 안일 수 있다.
            _brain.SetVisible(!_inVent.Value);
            _inVent.OnValueChanged += OnInVentChanged;
        }

        public override void OnNetworkDespawn()
        {
            _brain.VentEntered -= OnVentEntered;
            _brain.VentExited -= OnVentExited;
            _inVent.OnValueChanged -= OnInVentChanged;
        }

        private void OnVentEntered(MonsterVent vent)
        {
            _inVent.Value = true;
            PlayVentPassingRpc(vent.Position);
        }

        // 나올 때는 위치를 순간 이동시켜 클라이언트에서 반대편 환풍구까지 미끄러져 보이지 않게 한다.
        private void OnVentExited(MonsterVent vent)
        {
            _networkTransform.Teleport(
                transform.position,
                transform.rotation,
                transform.localScale
            );
            _inVent.Value = false;
            PlayVentPassingRpc(vent.Position);
        }

        private void OnInVentChanged(bool wasInVent, bool inVent)
        {
            _brain.SetVisible(!inVent);
        }

        [Rpc(SendTo.NotServer)]
        private void PlayVentPassingRpc(Vector3 ventPosition)
        {
            foreach (MonsterVent vent in MonsterVent.Active)
            {
                if (
                    (vent.Position - ventPosition).sqrMagnitude
                    <= VentMatchDistance * VentMatchDistance
                )
                {
                    vent.PlayMonsterPassing();
                    return;
                }
            }
        }
    }
}
