using System;
using System.Collections;
using FactoryEscape.Telemetry;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace FactoryEscape.Networking
{
    // 사이트 계정 로그인 상태. 로그인한 계정 이름은 고정하고, 게스트는 로비에서 이름을 바꿀 수 있다.
    // 사이트에 로그인한 채 GAME START를 누르면 phonebooth://play?code=… 로 켜지고, 그 1회용 코드를 세션 토큰으로 바꿔 저장한다.
    // 사이트에서 코드 없이 실행하면 게스트다. 게임을 직접 실행할 때만 저장한 토큰을 서버에 확인한다.
    // 그래도 게스트면 시작화면이 로그인 창(LoginPanel)을 띄워 계정 로그인이나 게스트 입장을 고르게 한다.
    // 게스트 결과는 서버 원본에만 남고 사이트 랭킹·전적에는 보이지 않는다.
    public static class PlayerAccount
    {
        public enum LoginResult
        {
            Success,
            WrongCredentials,
            NetworkError,
            Timeout,
        }

        private const string SiteUrl = "https://k15e107.p.ssafy.io";
        private const string ApiUrl = SiteUrl + "/api";
        private const string LaunchScheme = "phonebooth://";
        private const string TokenKey = "AccountToken";
        private const string GuestNumberKey = "GuestNumber";
        private const int TimeoutSeconds = 5;

        public static string Nickname { get; private set; }

        // 로그인했으면 세션 토큰, 게스트면 null. 결과 전송에 Authorization으로 붙인다.
        public static string Token { get; private set; }

        public static bool IsGuest => Token == null;

        // 시작 시 실행 코드·저장 토큰 확인이 끝났는지. 끝나기 전에는 로그인 창을 띄우지 않는다.
        public static bool SignInFinished { get; private set; }

        // 이번 실행에서 게스트 입장을 골랐거나 로그아웃했다. 다시 켜기 전까지 로그인 창을 자동으로 띄우지 않는다.
        public static bool GuestChosen { get; private set; }

        public static bool NeedsLoginPrompt => SignInFinished && IsGuest && !GuestChosen;

        public static string SignupUrl => SiteUrl + "/signup";

        public static event Action Changed;

        public static void ChooseGuest()
        {
            GuestChosen = true;
            Changed?.Invoke();
        }

        // 사이트 계정 이메일·비밀번호로 로그인한다. 성공하면 토큰을 저장해 다음 직접 실행에서도 이어진다.
        public static IEnumerator Login(string email, string password, Action<LoginResult> done)
        {
            var body = new JObject { ["email"] = email, ["password"] = password };
            using var request = new UnityWebRequest(
                ApiUrl + "/auth/login",
                UnityWebRequest.kHttpVerbPOST
            )
            {
                uploadHandler = new UploadHandlerRaw(
                    System.Text.Encoding.UTF8.GetBytes(
                        body.ToString(Newtonsoft.Json.Formatting.None)
                    )
                ),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            request.SetRequestHeader("Content-Type", "application/json");
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                var session = JObject.Parse(request.downloadHandler.text);
                string token = (string)session["token"];
                PlayerPrefs.SetString(TokenKey, token);
                PlayerPrefs.Save();
                SignedIn(token, (string)session["user"]?["nickname"]);
                done(Token != null ? LoginResult.Success : LoginResult.NetworkError);
            }
            else if (request.responseCode == 401 || request.responseCode == 400)
            {
                done(LoginResult.WrongCredentials);
            }
            else if (
                request.result == UnityWebRequest.Result.ConnectionError
                && request.error != null
                && request.error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0
            )
            {
                done(LoginResult.Timeout);
            }
            else
            {
                Debug.LogWarning(
                    $"[PlayerAccount] 로그인 실패: {request.responseCode} {request.error}"
                );
                done(LoginResult.NetworkError);
            }
        }

        // 서버 세션을 끝내고 저장 토큰을 지워 게스트로 돌아간다. 서버 응답이 없어도 로컬은 지운다.
        public static IEnumerator Logout()
        {
            string token = Token;
            Token = null;
            GuestChosen = true;
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.Save();
            Nickname = GuestNickname();
            Changed?.Invoke();

            if (token == null)
            {
                yield break;
            }

            using var request = new UnityWebRequest(
                ApiUrl + "/auth/logout",
                UnityWebRequest.kHttpVerbPOST
            )
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            request.SetRequestHeader("Authorization", "Bearer " + token);
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[PlayerAccount] 로그아웃 요청 실패: {request.responseCode}");
            }
        }

        // 게스트 이름은 이번 실행 동안 유지한다. 사이트 로그인 완료 시에는 계정 이름으로 교체된다.
        public static bool TrySetGuestNickname(string nickname)
        {
            if (!IsGuest || nickname == null)
            {
                return false;
            }

            var value = nickname.Trim();
            if (!LobbyRoster.IsValidNickname(value))
            {
                return false;
            }

            if (Nickname != value)
            {
                Nickname = value;
                Changed?.Invoke();
            }

            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            Nickname = GuestNickname();
            Token = null;

            // 에디터 테스트는 게스트로 둔다. 사이트 계정 기록이 테스트 판으로 섞이지 않게 한다.
            if (Application.isEditor)
            {
                SignInFinished = true;
                return;
            }

            var runner = new GameObject("[PlayerAccount]");
            UnityEngine.Object.DontDestroyOnLoad(runner);
            runner.hideFlags = HideFlags.HideInHierarchy;
            runner
                .AddComponent<Runner>()
                .StartCoroutine(SignIn(runner, Environment.GetCommandLineArgs()));
        }

        private static IEnumerator SignIn(GameObject runner, string[] arguments)
        {
            string code = LaunchCode(arguments, out bool fromSite);
            if (code != null)
            {
                yield return Exchange(code);
            }

            // 사이트 비로그인 실행이나 실행 코드 실패를 예전 계정의 자동 로그인으로 바꾸지 않는다.
            if (!fromSite && Token == null && PlayerPrefs.HasKey(TokenKey))
            {
                yield return Resume(PlayerPrefs.GetString(TokenKey));
            }

            SignInFinished = true;
            Changed?.Invoke();
            UnityEngine.Object.Destroy(runner);
        }

        // 1회용 코드를 세션 토큰으로 바꾼다. 실패하면 게스트로 남는다.
        private static IEnumerator Exchange(string code)
        {
            string json = "{\"code\":\"" + code.Replace("\"", string.Empty) + "\"}";
            using var request = new UnityWebRequest(
                ApiUrl + "/auth/launch-code/exchange",
                UnityWebRequest.kHttpVerbPOST
            )
            {
                uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            request.SetRequestHeader("Content-Type", "application/json");
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[PlayerAccount] 실행 코드 로그인 실패: {request.responseCode}");
                ErrorReporter.ReportIssue(
                    "account",
                    $"실행 코드 로그인 실패 {request.responseCode} {request.error}"
                );
                yield break;
            }

            var session = JObject.Parse(request.downloadHandler.text);
            string token = (string)session["token"];
            PlayerPrefs.SetString(TokenKey, token);
            PlayerPrefs.Save();
            SignedIn(token, (string)session["user"]?["nickname"]);
        }

        // 저장한 토큰이 아직 살아 있는지 확인하고 지금 닉네임을 받는다. 401이면 지우고 게스트로 남는다.
        private static IEnumerator Resume(string token)
        {
            using var request = UnityWebRequest.Get(ApiUrl + "/auth/me");
            request.timeout = TimeoutSeconds;
            request.SetRequestHeader("Authorization", "Bearer " + token);
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                SignedIn(token, (string)JObject.Parse(request.downloadHandler.text)["nickname"]);
            }
            else if (request.responseCode == 401)
            {
                PlayerPrefs.DeleteKey(TokenKey);
                PlayerPrefs.Save();
            }
            else
            {
                // 만료(401)는 정상이고, 그 밖의 실패는 서버·망 문제라 남긴다. 이번 실행은 게스트로 간다.
                ErrorReporter.ReportIssue(
                    "account",
                    $"토큰 확인 실패 {request.responseCode} {request.error}"
                );
            }
        }

        private static void SignedIn(string token, string nickname)
        {
            if (string.IsNullOrWhiteSpace(nickname))
            {
                return;
            }

            Token = token;
            Nickname = nickname.Trim();
            Debug.Log($"[PlayerAccount] 계정으로 로그인: {Nickname}");
            Changed?.Invoke();
        }

        // 설치기가 등록한 주소로 켜지면 명령줄에 phonebooth://play?code=… 가 그대로 들어온다.
        private static string LaunchCode(string[] arguments, out bool fromSite)
        {
            fromSite = false;
            foreach (string arg in arguments)
            {
                if (!arg.StartsWith(LaunchScheme, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                fromSite = true;
                int start = arg.IndexOf("code=", StringComparison.Ordinal);
                if (start < 0)
                {
                    return null;
                }

                string code = arg.Substring(start + "code=".Length);
                int end = code.IndexOfAny(new[] { '&', '/', '"' });
                return Uri.UnescapeDataString(end >= 0 ? code.Substring(0, end) : code);
            }

            return null;
        }

        private static string GuestNickname()
        {
            if (!PlayerPrefs.HasKey(GuestNumberKey))
            {
                PlayerPrefs.SetInt(GuestNumberKey, UnityEngine.Random.Range(1000, 10000));
                PlayerPrefs.Save();
            }

            return "guest" + PlayerPrefs.GetInt(GuestNumberKey);
        }

        // 정적 클래스에서 코루틴을 돌리기 위한 빈 컴포넌트.
        private sealed class Runner : MonoBehaviour { }
    }
}
