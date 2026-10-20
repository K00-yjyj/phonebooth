using Unity.Netcode;

namespace FactoryEscape.Networking
{
    // 게임 씬에 하나 둔다. 서버가 시드를 정하고, 모든 피어가 그 시드로 같은 맵을 각자 만든다.
    // 벽·바닥만 이렇게 만들고 문·아이템·미션·괴물·엘리베이터처럼 상태가 바뀌는 것은 서버가 스폰해 동기화한다.
    public class MapSeedSync : NetworkBehaviour
    {
        private readonly NetworkVariable<int> _seed = new NetworkVariable<int>();

        public int Seed => _seed.Value;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _seed.Value = System.Environment.TickCount & 0x7fffffff;
            }

            // 클라이언트는 스폰될 때 서버가 정한 값을 이미 받아 둔 상태다.
#if UNITY_EDITOR
            TempMapGenerator.Generate(_seed.Value, IsServer);
#else
            UnityEngine.Debug.LogError(
                "[MapSeedSync] 임시 맵 생성기는 에디터 전용이라 빌드에서는 맵을 만들 수 없습니다."
            );
#endif
        }
    }
}
