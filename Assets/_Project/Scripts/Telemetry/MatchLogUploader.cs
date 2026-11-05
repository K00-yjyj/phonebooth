using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace FactoryEscape.Telemetry
{
    // 끝난 매치 로그를 백엔드에 한 번에 하나씩 올린다. 파일 읽기는 백그라운드, 전송은 UnityWebRequest 비동기라
    // 게임 프레임을 막지 않는다. 실패하면 파일을 남겨 두고 다음 실행 때 다시 올린다.
    public static class MatchLogUploader
    {
        private const int TimeoutSeconds = 30;
        private static readonly TimeSpan _liveFileGrace = TimeSpan.FromMinutes(2);

        private static readonly Queue<string> _pending = new Queue<string>();
        private static bool _sending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _pending.Clear();
            _sending = false;
        }

        // 지난 실행에서 못 올렸거나 기록 중에 꺼진 파일을 정리해 올린다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void UploadLeftovers()
        {
            var settings = MatchTelemetrySettings.Load();
            if (settings == null || !settings.Enabled)
            {
                return;
            }

            string folder = MatchLogFile.Folder;
            int keep = settings.MaxPendingFiles;
            Task.Run(() => PrepareLeftovers(folder, keep))
                .ContinueWith(
                    task =>
                    {
                        foreach (string path in task.Result)
                        {
                            Enqueue(path);
                        }
                    },
                    TaskScheduler.FromCurrentSynchronizationContext()
                );
        }

        public static void Enqueue(string path)
        {
            var settings = MatchTelemetrySettings.Load();
            if (
                settings == null
                || string.IsNullOrEmpty(settings.UploadUrl)
                || (Application.isEditor && !settings.UploadFromEditor)
            )
            {
                return;
            }

            _pending.Enqueue(path);
            SendNext(settings);
        }

        private static IReadOnlyList<string> PrepareLeftovers(string folder, int keep)
        {
            try
            {
                return CollectLeftovers(folder, keep);
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"[MatchLog] 남은 매치 로그 정리 실패: {exception.Message}");
                return System.Array.Empty<string>();
            }
        }

        private static IReadOnlyList<string> CollectLeftovers(string folder, int keep)
        {
            if (!Directory.Exists(folder))
            {
                return System.Array.Empty<string>();
            }

            // 지금 기록 중인 파일은 건드리지 않는다. 판 중간에 압축하면 앞부분만 올라가고 뒷부분이 새 파일로 갈라진다.
            // 같은 폴더를 쓰는 다른 프로세스(MPPM 클론·두 번째 에디터)가 기록 중일 수도 있어 최근에 쓰인 파일도 둔다(flush 5초).
            DateTime stale = DateTime.UtcNow - _liveFileGrace;
            foreach (
                string unfinished in Directory.GetFiles(folder, "*" + MatchLogFile.WritingExtension)
            )
            {
                if (
                    !MatchLogFile.IsActive(unfinished)
                    && File.GetLastWriteTimeUtc(unfinished) < stale
                )
                {
                    MatchLogFile.Compress(unfinished);
                }
            }

            var finished = Directory
                .GetFiles(folder, "*" + MatchLogFile.FinishedExtension)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .ToList();
            foreach (string old in finished.Skip(keep))
            {
                File.Delete(old);
            }

            return finished.Take(keep).ToList();
        }

        private static void SendNext(MatchTelemetrySettings settings)
        {
            if (_sending || _pending.Count == 0)
            {
                return;
            }

            _sending = true;
            string path = _pending.Dequeue();
            Task.Run(() => File.Exists(path) ? File.ReadAllBytes(path) : null)
                .ContinueWith(
                    task => Send(settings, path, task.IsFaulted ? null : task.Result),
                    TaskScheduler.FromCurrentSynchronizationContext()
                );
        }

        private static void Send(MatchTelemetrySettings settings, string path, byte[] body)
        {
            if (body == null || body.Length > settings.MaxUploadBytes)
            {
                if (body != null)
                {
                    Debug.LogWarning(
                        $"[MatchLog] 업로드 한도를 넘어 버립니다: {path} ({body.Length} B)"
                    );
                    TryDelete(path);
                }

                Done(settings);
                return;
            }

            var request = new UnityWebRequest(settings.UploadUrl, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(body),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            request.SetRequestHeader("Content-Type", "application/octet-stream");
            request.SendWebRequest().completed += _ =>
            {
                long code = request.responseCode;
                // 4xx는 다시 보내도 받지 않으므로 지운다. 연결 실패·5xx는 남겨 다음 실행 때 다시 보낸다.
                if (request.result == UnityWebRequest.Result.Success || (code >= 400 && code < 500))
                {
                    if (code >= 400)
                    {
                        Debug.LogWarning(
                            $"[MatchLog] 서버가 매치 로그를 거부했습니다({code}): {path}"
                        );
                    }

                    TryDelete(path);
                }
                else
                {
                    Debug.LogWarning(
                        $"[MatchLog] 업로드 실패, 다음 실행 때 다시 보냅니다: {request.error}"
                    );
                }

                request.Dispose();
                Done(settings);
            };
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (System.Exception exception)
                when (exception is IOException || exception is System.UnauthorizedAccessException)
            {
                Debug.LogWarning($"[MatchLog] 매치 로그 삭제 실패: {exception.Message}");
            }
        }

        private static void Done(MatchTelemetrySettings settings)
        {
            _sending = false;
            SendNext(settings);
        }
    }
}
