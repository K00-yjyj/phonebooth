using Unity.Netcode;

namespace FactoryEscape.Networking
{
    // 게임 씬에 하나 둔다. 서버가 시드를 정하고, 모든 피어가 그 시드로 같은 맵을 각자 만든다.
    // 벽·바닥만 이렇게 만들고 문·아이템·미션·괴물·엘리베이터처럼 상태가 바뀌는 것은 서버가 스폰해 동기화한다.
    public class MapSeedSync : NetworkBehaviour
    {
        private readonly NetworkVariable<int> _seed = new NetworkVariable<int>();

        // 단계(완료한 판 수 + 1)에 따라 나오는 맵 종류가 다르다. 완료한 판 수는 서버만 알아 함께 보낸다.
        private readonly NetworkVariable<int> _stage = new NetworkVariable<int>(1);

        // 트레일러 촬영처럼 매번 같은 맵이 필요할 때 호스트 시작 전에 정한다. 0이면 평소처럼 무작위다.
        public static int SeedOverride;

        public int Seed => _seed.Value;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _seed.Value =
                    SeedOverride != 0 ? SeedOverride : System.Environment.TickCount & 0x7fffffff;
                _stage.Value = RoundContinuation.CompletedRounds + 1;
            }

            // 클라이언트는 스폰될 때 서버가 정한 값을 이미 받아 둔 상태다.
            TempMapGenerator.Generate(_seed.Value, IsServer, _stage.Value);
        }
    }
}
