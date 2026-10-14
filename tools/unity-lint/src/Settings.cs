using System.Text.Json;
using CSharpier.Core;

namespace UnityLint
{
    internal sealed class Settings
    {
        public string[] ExcludedPaths { get; set; } = [];
        public string[] DisabledRules { get; set; } = [];
        public string[][] PreprocessorSymbolSets { get; set; } =
        [
            [],
            ["UNITY_EDITOR"],
        ];

        internal static readonly string[] RuleIds =
        [
            "UL001",
            "UL002",
            "UL003",
            "UL004",
            "UL005",
            "UL006",
            "UL007",
        ];

        internal static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            UnmappedMemberHandling = System
                .Text
                .Json
                .Serialization
                .JsonUnmappedMemberHandling
                .Disallow,
        };

        internal static Settings Load(string root)
        {
            var settings = Read<Settings>(Path.Combine(root, "tools/unity-lint/config/rules.json"));
            if (settings.DisabledRules.Any(id => !RuleIds.Contains(id)))
            {
                throw new InvalidOperationException(
                    "tools/unity-lint/config/rules.json에 알 수 없는 규칙 ID가 있습니다."
                );
            }

            if (
                settings.ExcludedPaths.Any(path =>
                    !path.StartsWith("Assets/", StringComparison.Ordinal)
                    || path.Contains("..", StringComparison.Ordinal)
                    || path.Contains('*')
                    || path.Contains('\\')
                )
            )
            {
                throw new InvalidOperationException(
                    "excludedPaths에는 Assets/ 아래의 파일 또는 /로 끝나는 폴더 경로를 지정하세요."
                );
            }

            if (settings.PreprocessorSymbolSets.Length == 0)
            {
                throw new InvalidOperationException("전처리 심볼 조합은 적어도 하나 필요합니다.");
            }

            return settings;
        }

        internal bool Includes(string path) =>
            path.StartsWith("Assets/", StringComparison.Ordinal)
            && path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            && !path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
            && !path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            && !ExcludedPaths.Any(excluded =>
                excluded.EndsWith('/')
                    ? path.StartsWith(excluded, StringComparison.Ordinal)
                    : path.Equals(excluded, StringComparison.Ordinal)
            );

        internal static T Read<T>(string path) =>
            JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidOperationException($"설정이 비어 있습니다: {path}");
    }

    internal sealed class FormatSettings
    {
        public int PrintWidth { get; set; } = 100;
        public int IndentSize { get; set; } = 4;
        public bool UseTabs { get; set; }
        public string EndOfLine { get; set; } = "lf";

        internal CodeFormatterOptions ToOptions()
        {
            if (PrintWidth < 1 || IndentSize < 1)
            {
                throw new InvalidOperationException(
                    "printWidth와 indentSize는 양의 정수로 지정하세요."
                );
            }

            return new CodeFormatterOptions
            {
                Width = PrintWidth,
                IndentSize = IndentSize,
                IndentStyle = UseTabs ? IndentStyle.Tabs : IndentStyle.Spaces,
                EndOfLine = Enum.Parse<EndOfLine>(EndOfLine, ignoreCase: true),
            };
        }
    }
}
