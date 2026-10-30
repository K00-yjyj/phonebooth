using System.Text;
using CSharpier.Core;
using CSharpier.Core.CSharp;

namespace UnityLint
{
    internal static class Program
    {
        private const string HooksPath = "tools/git-hooks";

        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            try
            {
                var root = Path.GetFullPath(Git.Run("rev-parse", "--show-toplevel").Trim());
                Directory.SetCurrentDirectory(root);
                var settings = Settings.Load(root);
                var formatter = Settings
                    .Read<FormatSettings>(Path.Combine(root, "tools/unity-lint/config/format.json"))
                    .ToOptions();
                var command = args.FirstOrDefault() ?? "check";
                switch (command)
                {
                    case "install":
                        return Install(root);
                    case "staged":
                        return Check(
                            Git.Paths(
                                    Git.Run(
                                        "diff",
                                        "--cached",
                                        "--name-only",
                                        "--diff-filter=ACMR",
                                        "-z"
                                    )
                                )
                                .Where(settings.Includes)
                                .Select(path => (path, Git.Run("show", $":{path}"))),
                            settings,
                            formatter,
                            "커밋할 스테이징 코드"
                        );
                    case "push":
                        return CheckPush(
                            args.ElementAtOrDefault(1) ?? "origin",
                            settings,
                            formatter
                        );
                    case "check":
                    case "format":
                        var paths =
                            args.Length > 1
                                ? args.Skip(1).Select(path => SafePath(root, path))
                                : Git.Paths(
                                        Git.Run(
                                            "ls-files",
                                            "--cached",
                                            "--others",
                                            "--exclude-standard",
                                            "-z"
                                        )
                                    )
                                    .Where(settings.Includes);
                        var files = paths.Distinct().Where(File.Exists).ToArray();
                        if (command == "format")
                        {
                            foreach (var path in files)
                            {
                                var source = File.ReadAllText(path);
                                if (CodeRules.IsGenerated(source))
                                {
                                    continue;
                                }

                                var formatted = Format(source, formatter);
                                if (source != formatted)
                                {
                                    File.WriteAllText(path, formatted, new UTF8Encoding(false));
                                    Console.WriteLine($"포맷 수정: {path}");
                                }
                            }
                        }

                        return Check(
                            files.Select(path => (path, File.ReadAllText(path))),
                            settings,
                            formatter,
                            "작업 폴더 코드"
                        );
                    default:
                        throw new InvalidOperationException(
                            "명령: install | check [파일] | format [파일] | staged | push [remote]"
                        );
                }
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"Unity lint 실행 실패: {error.Message}");
                Console.Error.WriteLine("설치·사용 방법: docs/development/code-quality.md");
                return 2;
            }
        }

        private static string SafePath(string root, string path)
        {
            var absolute = Path.GetFullPath(path);
            if (
                !absolute.StartsWith(
                    root + Path.DirectorySeparatorChar,
                    OperatingSystem.IsWindows()
                        ? StringComparison.OrdinalIgnoreCase
                        : StringComparison.Ordinal
                )
                || !absolute.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                || !File.Exists(absolute)
            )
            {
                throw new InvalidOperationException(
                    $"프로젝트 안의 존재하는 C# 파일을 지정하세요: {path}"
                );
            }

            return Path.GetRelativePath(root, absolute).Replace('\\', '/');
        }

        private static int Install(string root)
        {
            var existing = Git.Run("config", "--default", "", "--get", "core.hooksPath").Trim();
            if (existing.Length > 0 && existing != HooksPath && existing != ".githooks")
            {
                throw new InvalidOperationException(
                    $"기존 hooksPath를 보존했습니다: {existing}. 기존 훅에서 {HooksPath}를 연결하세요."
                );
            }

            foreach (var name in new[] { "pre-commit", "pre-push" })
            {
                var oldHook = Git.Run("rev-parse", "--git-path", $"hooks/{name}").Trim();
                if (existing.Length == 0 && File.Exists(oldHook))
                {
                    throw new InvalidOperationException(
                        $"기존 훅을 보존했습니다: {oldHook}. 기존 훅에서 {HooksPath}를 연결하세요."
                    );
                }
            }

            foreach (var name in new[] { "pre-commit", "pre-push", "run-lint" })
            {
                var path = Path.Combine(root, HooksPath, name);
                if (!File.Exists(path) || File.ReadAllText(path).Contains('\r'))
                {
                    throw new InvalidOperationException(
                        $"훅 파일이 없거나 LF 줄바꿈이 아닙니다: {path}"
                    );
                }

                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(
                        path,
                        File.GetUnixFileMode(path)
                            | UnixFileMode.UserExecute
                            | UnixFileMode.GroupExecute
                            | UnixFileMode.OtherExecute
                    );
                }
            }

            Git.Run("config", "--local", "core.hooksPath", HooksPath);
            Console.WriteLine(
                "설치 완료: 이 clone에서 커밋·푸시 전 Unity C#·Java·TypeScript 검사가 실행됩니다."
            );
            return 0;
        }

        private static int CheckPush(
            string remote,
            Settings settings,
            CodeFormatterOptions formatter
        )
        {
            var commits = new HashSet<string>(StringComparer.Ordinal);
            string? line;
            while ((line = Console.ReadLine()) != null)
            {
                var update = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (update.Length != 4)
                {
                    throw new InvalidOperationException("pre-push 입력 형식을 확인하세요.");
                }

                var local = update[1];
                var previous = update[3];
                if (local.All(character => character == '0'))
                {
                    continue;
                }

                local = Git.Run("rev-parse", $"{local}^{{commit}}").Trim();

                var arguments = new List<string>
                {
                    "rev-list",
                    "--reverse",
                    local,
                    "--not",
                    $"--remotes={remote}",
                };
                if (!previous.All(character => character == '0'))
                {
                    // Missing remote objects must stop the push rather than silently reduce coverage.
                    Git.Run("cat-file", "-e", $"{previous}^{{commit}}");
                    arguments.Add(previous);
                }

                foreach (
                    var commit in Git.Run(arguments.ToArray())
                        .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                )
                {
                    commits.Add(commit.Trim());
                }
            }

            var failed = false;
            var checkedBlobs = new HashSet<string>(StringComparer.Ordinal);
            foreach (var commit in commits)
            {
                var paths = Git.Paths(Git.Run("ls-tree", "-r", "--name-only", "-z", commit))
                    .Where(settings.Includes);
                var files = new List<(string Path, string Source)>();
                foreach (var path in paths)
                {
                    var blob = Git.Run("rev-parse", $"{commit}:{path}").Trim();
                    if (checkedBlobs.Add(path + "\0" + blob))
                    {
                        files.Add((path, Git.Run("show", $"{commit}:{path}")));
                    }
                }

                failed |= Check(files, settings, formatter, $"푸시할 커밋 {commit[..8]}") != 0;
            }

            if (commits.Count == 0)
            {
                Console.WriteLine("Unity lint: 검사할 새 커밋이 없습니다.");
            }

            return failed ? 1 : 0;
        }

        private static int Check(
            IEnumerable<(string Path, string Source)> files,
            Settings settings,
            CodeFormatterOptions formatter,
            string label
        )
        {
            var count = 0;
            var failures = 0;
            foreach (var (path, source) in files)
            {
                if (CodeRules.IsGenerated(source))
                {
                    continue;
                }

                count++;
                var findings = settings
                    .PreprocessorSymbolSets.SelectMany(symbols =>
                        CodeRules.Analyze(source, symbols)
                    )
                    .Where(finding => !settings.DisabledRules.Contains(finding.Rule))
                    .Distinct()
                    .ToList();
                if (
                    !findings.Any(finding =>
                        finding.Rule.StartsWith("CS", StringComparison.Ordinal)
                    )
                    && !settings.DisabledRules.Contains("UL001")
                    && source != Format(source, formatter)
                )
                {
                    findings.Insert(
                        0,
                        new Finding(
                            "UL001",
                            1,
                            1,
                            "공용 포맷과 다릅니다. format 명령을 실행한 뒤 다시 stage 하세요."
                        )
                    );
                }

                foreach (var finding in findings)
                {
                    Console.Error.WriteLine(
                        $"{path}({finding.Line},{finding.Column}): error {finding.Rule}: {finding.Message}"
                    );
                    failures++;
                }
            }

            Console.WriteLine($"Unity lint: {label}, C# {count}개 검사, 오류 {failures}개.");
            return failures == 0 ? 0 : 1;
        }

        private static string Format(string source, CodeFormatterOptions options)
        {
            var result = CSharpFormatter.Format(source, options);
            if (result.ErrorDiagnostics.Any())
            {
                throw new InvalidOperationException(
                    "C# 구문 오류를 먼저 수정하세요: "
                        + result.ErrorDiagnostics.First().GetMessage()
                );
            }

            return result.Code;
        }
    }
}
