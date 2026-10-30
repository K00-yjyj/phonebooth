using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using Velopack;
#endif

namespace FactoryEscape.Core
{
    // Velopack 설치기는 설치·업데이트·제거 때 게임 exe를 특별 인자로 실행한다.
    // 그 인자를 가장 먼저 처리해야 하므로 씬보다 먼저 부른다. 에디터와 Windows 외 빌드에서는 하지 않는다.
    public static class VelopackStartup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Run()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                VelopackApp.Build().Run();
                // 설치기로 깔지 않고 빌드 폴더에서 바로 켜면 버전이 비어 있다(정상).
                var version = Velopack.Locators.VelopackLocator.Current.CurrentlyInstalledVersion;
                Debug.Log(
                    $"[Velopack] 시작 처리 완료. 설치 버전: {version?.ToString() ?? "설치본 아님"}"
                );
            }
            catch (System.Exception exception)
            {
                // 업데이트 기능이 실패해도 게임은 그대로 켠다.
                Debug.LogError($"[Velopack] 시작 처리 실패: {exception}");
            }
#endif
        }
    }
}
