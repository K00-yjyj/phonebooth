using System;
using System.Text;
using FactoryEscape.Escape;
using FactoryEscape.Missions;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Networking;

namespace FactoryEscape.Telemetry
{
    // 결과 화면이 뜰 때 내 결과(탈출 여부·닉네임)를 사이트 탈출 랭킹으로 보낸다. 각 피어가 자기 것만 보낸다.
    // 플레이어 ID는 이 PC에 한 번 만들어 저장한 값이다. Unity 익명 로그인 ID는 실행마다 프로필을 새로 만들어 매번 바뀐다.
    // 같은 판·같은 ID는 서버가 한 번만 센다. 에디터 판은 매치 로그처럼 기본으로 보내지 않는다.
    public static class GameResultReporter
    {
        private const string PlayerIdKey = "RankingPlayerId";
        private const string FallbackNickname = "작업자";

        public static void Send(RoundPlayerResult[] results, string matchId, string runId)
        {
            var settings = MatchTelemetrySettings.Load();
            NetworkManager network = NetworkManager.Singleton;
            if (
                settings == null
                || string.IsNullOrEmpty(settings.ResultUrl)
                || (Application.isEditor && !settings.UploadFromEditor)
                || network == null
            )
            {
                return;
            }

            for (int index = 0; index < results.Length; index++)
            {
                RoundPlayerResult result = results[index];
                if (result.Member.ClientId != network.LocalClientId)
                {
                    continue;
                }

                string nickname = result.Member.Nickname.ToString().Trim();
                bool escaped = result.Outcome == EscapeResultScreen.Outcome.Escaped;

                // 키 이름은 백엔드 GameResultRequest와 같다. 탈출 여부 뒤의 값은 랭킹 산정 방식을
                // 나중에 바꿀 때 지난 기록으로 다시 계산하려고 서버 원본에만 남긴다.
                var json = new StringBuilder("{");
                json.Append("\"matchId\":").Append(Quote(matchId));
                json.Append(",\"runId\":").Append(Quote(runId));
                json.Append(",\"playerId\":").Append(Quote(LocalPlayerId()));
                json.Append(",\"nickname\":")
                    .Append(Quote(nickname.Length > 0 ? nickname : FallbackNickname));
                json.Append(",\"escaped\":").Append(escaped ? "true" : "false");
                json.Append(",\"outcome\":").Append(Quote(OutcomeName(result.Outcome)));
                json.Append(",\"players\":").Append(results.Length);

                // 게임 씬은 판이 시작될 때 모두 함께 불러오므로 씬을 연 뒤 지난 시간을 판 길이로 본다.
                json.Append(",\"seconds\":").Append(Mathf.RoundToInt(Time.timeSinceLevelLoad));
                json.Append(",\"version\":").Append(Quote(Application.version));

                // 사이트 전적 목록은 방장 닉네임을 대표로 보여 준다.
                json.Append(",\"host\":").Append(network.IsHost ? "true" : "false");
                MissionDirector missions = MissionDirector.Instance;
                if (missions != null)
                {
                    json.Append(",\"difficulty\":").Append(missions.Difficulty);
                    json.Append(",\"missionsCompleted\":").Append(missions.Completed);
                    json.Append(",\"missionsTarget\":").Append(missions.Target);
                }

                // 개인 기록(S15P31E107-439). 백엔드 GameResultRequest와 키 이름이 같다.
                json.Append(",\"missionsDone\":").Append(result.MissionsDone);
                json.Append(",\"hits\":").Append(result.Hits);
                json.Append(",\"survivalSeconds\":").Append(result.SurvivalSeconds);
                json.Append(",\"distance\":").Append(result.Distance);
                json.Append(",\"callSeconds\":").Append(result.CallSeconds);

                // 칭호·부활·추격 기록(S15P31E107-462). 칭호는 결과 화면과 같은 계산으로 이 사람이 받은 종류 이름이다.
                json.Append(",\"mimicked\":").Append(result.Mimicked);
                json.Append(",\"chased\":").Append(result.Chased);
                json.Append(",\"diedInCall\":").Append(result.DiedInCall ? "true" : "false");
                json.Append(",\"revived\":").Append(result.Revived);
                json.Append(",\"revives\":").Append(result.Revives);
                json.Append(",\"deaths\":").Append(result.Deaths);
                json.Append(",\"titles\":[").Append(TitleNames(results, index)).Append(']');

                json.Append('}');
                Post(settings.ResultUrl, settings.ResultKey, json.ToString());
                return;
            }
        }

        // 이 사람이 받은 칭호 종류 이름을 JSON 문자열 목록으로. 동점이면 여럿이 같은 칭호를 받는다.
        private static string TitleNames(RoundPlayerResult[] results, int index)
        {
            var names = new StringBuilder();
            foreach (RoundTitle title in RoundTitles.Compute(results))
            {
                bool mine = false;
                for (int i = 0; i < title.Winners.Count; i++)
                {
                    if (title.Winners[i] == index)
                    {
                        mine = true;
                        break;
                    }
                }

                if (!mine)
                {
                    continue;
                }

                if (names.Length > 0)
                {
                    names.Append(',');
                }

                names.Append('"').Append(title.Kind).Append('"');
            }

            return names.ToString();
        }

        // 닉네임에 따옴표·역슬래시가 들어가도 JSON이 깨지지 않게 감싼다. 제어 문자는 서버가 거절한다.
        private static string Quote(string value)
        {
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        private static string OutcomeName(EscapeResultScreen.Outcome outcome)
        {
            return outcome switch
            {
                EscapeResultScreen.Outcome.Escaped => "escaped",
                EscapeResultScreen.Outcome.Dead => "dead",
                _ => "leftBehind",
            };
        }

        private static string LocalPlayerId()
        {
            string id = PlayerPrefs.GetString(PlayerIdKey, string.Empty);
            if (id.Length == 0)
            {
                id = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(PlayerIdKey, id);
                PlayerPrefs.Save();
            }

            return id;
        }

        private static void Post(string url, string key, string json)
        {
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
            };
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("X-Game-Key", key ?? string.Empty);

            // 로그인했으면 계정으로 쌓인다. 게스트는 헤더 없이 보내 원본에만 남는다.
            if (PlayerAccount.Token != null)
            {
                request.SetRequestHeader("Authorization", "Bearer " + PlayerAccount.Token);
            }
            request.SendWebRequest().completed += _ =>
            {
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning(
                        $"[GameResult] 랭킹 전송 실패: {request.responseCode} {request.error}"
                    );
                }

                request.Dispose();
            };
        }
    }
}
