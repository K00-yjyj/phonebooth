using UnityEngine;

namespace FactoryEscape.Telemetry
{
    // 매치 로그(괴물 AI 학습용 플레이 기록) 설정. Resources/MatchTelemetry 에셋 하나만 읽는다.
    [CreateAssetMenu(
        menuName = "Factory Escape/Match Telemetry Settings",
        fileName = "MatchTelemetry"
    )]
    public sealed class MatchTelemetrySettings : ScriptableObject
    {
        private const string ResourcePath = "MatchTelemetry";

        [SerializeField]
        private bool _enabled = true;

        // 위치 샘플 간격. 추격 중에는 회피 움직임이 남도록 더 촘촘하게 찍는다.
        [SerializeField, Min(0.05f)]
        private float _idleSampleSeconds = 0.5f;

        [SerializeField, Min(0.05f)]
        private float _chaseSampleSeconds = 0.2f;

        // 메모리에 모은 줄을 이 간격으로 백그라운드 스레드에 넘겨 파일에 쓴다.
        [SerializeField, Min(1f)]
        private float _flushSeconds = 5f;

        [Header("Upload")]
        [SerializeField]
        private string _uploadUrl = "https://k15e107.p.ssafy.io/api/telemetry/matches";

        // 판마다 내 결과를 보내는 탈출 랭킹 주소(GameResultReporter). 에디터 판은 아래 설정을 따른다.
        [SerializeField]
        private string _resultUrl = "https://k15e107.p.ssafy.io/api/game/results";

        // 백엔드 app.game.result-key와 같은 값. exe를 뜯으면 보이므로 쉬운 조작만 막는다.
        [SerializeField]
        private string _resultKey;

        // 접속 실패·예외 보고 주소(ErrorReporter). 비우면 보내지 않는다. 에디터 판은 아래 설정을 따른다.
        [SerializeField]
        private string _errorUrl = "https://k15e107.p.ssafy.io/api/telemetry/errors";

        // 에디터 테스트 판이 학습 데이터에 섞이지 않게 기본은 끈다. 파일은 에디터에서도 남는다.
        [SerializeField]
        private bool _uploadFromEditor;

        // 서버(app.telemetry.max-bytes)와 웹 Nginx 기본 요청 한도(1 MB)에 맞춘다.
        [SerializeField, Min(1024)]
        private int _maxUploadBytes = 1024 * 1024;

        // 서버에 못 올린 파일을 이 개수까지만 남긴다. 넘으면 오래된 것부터 지운다.
        [SerializeField, Min(1)]
        private int _maxPendingFiles = 20;

        public bool Enabled => _enabled;
        public float IdleSampleSeconds => _idleSampleSeconds;
        public float ChaseSampleSeconds => _chaseSampleSeconds;
        public float FlushSeconds => _flushSeconds;
        public string UploadUrl => _uploadUrl;
        public string ResultUrl => _resultUrl;
        public string ResultKey => _resultKey;
        public string ErrorUrl => _errorUrl;
        public bool UploadFromEditor => _uploadFromEditor;
        public int MaxUploadBytes => _maxUploadBytes;
        public int MaxPendingFiles => _maxPendingFiles;

        public static MatchTelemetrySettings Load()
        {
            return Resources.Load<MatchTelemetrySettings>(ResourcePath);
        }
    }
}
