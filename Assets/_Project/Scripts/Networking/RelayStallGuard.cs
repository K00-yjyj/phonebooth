using UnityEngine;

namespace FactoryEscape.Networking
{
    // WSS(UDP가 막힌 망)로 접속한 동안만 둔다. WSS는 메인 스레드가 3초 이상 멈추면 Relay 서버가 연결을 끊는데,
    // 접속 60초 안에 끊기면 Transport가 30초 동안 연결된 척 남아 방이 목록에 살아 있는데도 아무도 들어오지 못한다.
    // 그래서 멈춘 길이를 직접 재서 끊긴 것으로 보고 방을 나간다. DTLS는 7초도 버텨 감시하지 않는다.
    internal sealed class RelayStallGuard : MonoBehaviour
    {
        // 측정상 2.5초까지는 연결이 살았고 3초부터 끊겼다.
        private const float StallSeconds = 3f;

        private void Update()
        {
            float stalled = Time.unscaledDeltaTime;
            if (stalled >= StallSeconds)
            {
                NetworkSession.OnRelayStalled(stalled);
            }
        }
    }
}
