using FactoryEscape.Networking;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.UI
{
    // 화면에 보이는 플레이어 이름을 한 곳에서 만든다. 로비·ESC 메뉴·머리 위 이름표가 같이 쓴다.
    // 클라이언트 ID는 재접속마다 커지므로 지금은 로비 자리 번호로 "플레이어 N"을 만든다. 스팀을 붙이면 여기서 스팀 이름을 돌려준다.
    public static class PlayerNames
    {
        public static string FromSeat(int seat)
        {
            return string.Format(
                LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "contractPlayer"
                ),
                seat + 1
            );
        }

        // 게임 씬에서 쓴다. 서버가 나눠 준 자리를 아직 모르면 맨 뒤 자리로 보여 준다.
        public static string InGame(ulong clientId)
        {
            return FromSeat(
                PlayerSpawner.TryGetSeat(clientId, out var seat) ? seat : NetworkSession.MaxPlayers
            );
        }
    }
}
