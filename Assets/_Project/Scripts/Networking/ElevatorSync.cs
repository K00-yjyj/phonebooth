using System.Linq;
using FactoryEscape.Escape;
using FactoryEscape.Monster;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Networking
{
    // 게임 씬에 하나 둔다. 엘리베이터는 시드로 각자 만든 맵 안에 있어서 직접 네트워크 오브젝트가 될 수 없으므로,
    // 버튼 요청을 서버가 받아 허락한 것만 모든 피어에서 같은 순서로 실행시킨다.
    // 플레이어 위치는 소유자가 정하므로 탑승자 순간 이동도 각 피어가 자기 플레이어에게 직접 한다.
    public class ElevatorSync : NetworkBehaviour
    {
        public static ElevatorSync Instance { get; private set; }

        public override void OnNetworkSpawn()
        {
            Instance = this;
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Request(ElevatorShaft shaft, int floor)
        {
            RequestFloorRpc(IndexOf(shaft), floor);
        }

        [Rpc(SendTo.Server)]
        private void RequestFloorRpc(int shaftIndex, int floor, RpcParams rpcParams = default)
        {
            if (
                !NetworkManager.ConnectedClients.TryGetValue(
                    rpcParams.Receive.SenderClientId,
                    out var client
                )
                || client.PlayerObject == null
            )
            {
                return;
            }

            var target = client.PlayerObject.GetComponent<MonsterTarget>();
            if (target != null && !target.IsAlive)
            {
                return;
            }

            var shaft = ShaftAt(shaftIndex);
            if (shaft == null || shaft.IsMoving)
            {
                return;
            }

            RunFloorRpc(shaftIndex, floor);
        }

        [Rpc(SendTo.Everyone)]
        private void RunFloorRpc(int shaftIndex, int floor)
        {
            var shaft = ShaftAt(shaftIndex);
            if (shaft != null)
            {
                shaft.Run(floor);
            }
        }

        // 시작 엘리베이터는 맵에 하나뿐이다. 전원이 나갔는지는 서버만 판단하고, 문은 모든 피어에서 함께 닫는다.
        public void CloseEntryDoor()
        {
            if (IsServer)
            {
                CloseEntryDoorRpc();
            }
        }

        [Rpc(SendTo.Everyone)]
        private void CloseEntryDoorRpc()
        {
            var entry = FindAnyObjectByType<ElevatorEntrySequence>();
            if (entry != null)
            {
                entry.CloseForGood();
            }
        }

        // 탈출 목표를 채우면 MissionDirector(서버)가 부른다. 닫혀 있던 시작 엘리베이터 문을 모든 피어에서 다시 연다.
        public void ReopenEntryDoor()
        {
            if (IsServer)
            {
                ReopenEntryDoorRpc();
            }
        }

        [Rpc(SendTo.Everyone)]
        private void ReopenEntryDoorRpc()
        {
            var entry = FindAnyObjectByType<ElevatorEntrySequence>();
            if (entry != null)
            {
                entry.Reopen();
            }
        }

        // 모든 피어가 같은 맵을 만들므로 위치 순서로 같은 엘리베이터를 가리킬 수 있다.
        private static ElevatorShaft[] Shafts()
        {
            return FindObjectsByType<ElevatorShaft>(FindObjectsSortMode.None)
                .OrderBy(shaft => Mathf.Round(shaft.transform.position.x))
                .ThenBy(shaft => Mathf.Round(shaft.transform.position.z))
                .ThenBy(shaft => Mathf.Round(shaft.transform.position.y))
                .ToArray();
        }

        private static int IndexOf(ElevatorShaft shaft)
        {
            return System.Array.IndexOf(Shafts(), shaft);
        }

        private static ElevatorShaft ShaftAt(int index)
        {
            var shafts = Shafts();
            return index >= 0 && index < shafts.Length ? shafts[index] : null;
        }
    }
}
