using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;
using CompressionLevel = System.IO.Compression.CompressionLevel;

namespace FactoryEscape.Telemetry
{
    // 한 판의 매치 로그 파일. 쓰기와 압축은 스레드 풀에서 순서대로 실행해 메인 스레드가 디스크를 기다리지 않는다.
    internal sealed class MatchLogFile
    {
        public const string WritingExtension = ".jsonl";
        public const string FinishedExtension = ".jsonl.gz";

        private readonly string _path;
        private Task _writes = Task.CompletedTask;

        public MatchLogFile(string path)
        {
            _path = path;
        }

        public static string Folder => Path.Combine(Application.persistentDataPath, "matchlogs");

        public void Append(string chunk)
        {
            _writes = _writes.ContinueWith(
                _ => Run(() => File.AppendAllText(_path, chunk)),
                TaskScheduler.Default
            );
        }

        // 남은 쓰기가 끝난 뒤 압축한다. 결과는 압축 파일 경로이고, 실패하면 null이다.
        public Task<string> Finish()
        {
            return _writes.ContinueWith(_ => Compress(_path), TaskScheduler.Default);
        }

        public static string Compress(string path)
        {
            string finished = Path.ChangeExtension(path, null) + FinishedExtension;
            bool done = Run(() =>
            {
                CompressFile(path, finished);
                File.Delete(path);
            });
            return done ? finished : null;
        }

        private static void CompressFile(string source, string target)
        {
            using (var input = File.OpenRead(source))
            {
                using (var gzip = new GZipStream(File.Create(target), CompressionLevel.Optimal))
                {
                    input.CopyTo(gzip);
                }
            }
        }

        private static bool Run(Action io)
        {
            try
            {
                io();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[MatchLog] 매치 로그 파일 처리 실패: {exception.Message}");
                return false;
            }
        }
    }
}
