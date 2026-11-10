using System;
using System.Linq;
using System.Threading.Tasks;
using FactoryEscape.Telemetry;
using Unity.Services.Qos;
using Unity.Services.Relay;
using UnityEngine;

namespace FactoryEscape.Networking
{
    // 방장이 쓸 Relay 지역을 지연 시간으로 고른다. 지역을 비워 두면 SDK가 QoS로 고르지만, 측정이 실패하면(UDP가 막힌 망 등)
    // 기본 지역인 미국 중부로 할당돼 한국에서 핑이 100~200ms가 된다. 측정이 안 되면 한국에서 가장 가까운 도쿄로 보낸다.
    public static class RelayRegionSelector
    {
        // 서울 지역은 없다. 2026-11-09 한국 측정: 도쿄 39ms, 싱가포르 85ms, 미국 중부 180ms.
        public const string FallbackRegion = "asia-northeast1";

        public static async Task<string> ChooseAsync()
        {
            try
            {
                var regions = await RelayService.Instance.ListRegionsAsync();
                var ids = regions.Select(region => region.Id).ToList();
                var results = await QosService.Instance.GetSortedRelayQosResultsAsync(ids);
                var best = results.FirstOrDefault();
                if (best != null)
                {
                    Debug.Log(
                        $"[RelayRegion] QoS 최저 지연 지역 {best.Region} ({best.AverageLatencyMs}ms, 손실 {best.PacketLossPercent * 100f:0}%)"
                    );
                    return best.Region;
                }

                Debug.LogWarning(
                    $"[RelayRegion] QoS 결과가 없어 대체 지역 {FallbackRegion}으로 할당합니다."
                );
                ErrorReporter.ReportRelay($"QoS 결과 없음, 대체 지역 {FallbackRegion}");
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    $"[RelayRegion] QoS 측정 실패({exception.Message}). 대체 지역 {FallbackRegion}으로 할당합니다."
                );
                ErrorReporter.ReportRelay(
                    $"QoS 측정 실패({exception.Message}), 대체 지역 {FallbackRegion}"
                );
            }

            return FallbackRegion;
        }
    }
}
