using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FactoryEscape.UI
{
    internal static class LobbyChatFilter
    {
        // 문맥에 따라 쓰이는 단어보다 명확한 욕설·비하 표현과 자주 쓰이는 변형을 등록한다.
        private static readonly string[] _expressions =
        {
            "씨발",
            "시발",
            "씨팔",
            "씨바",
            "씨발아",
            "시발아",
            "씨발놈",
            "시발놈",
            "씨발년",
            "시발년",
            "ㅅㅂ",
            "ㅆㅂ",
            "시1발",
            "씨1발",
            "개새끼",
            "개새끼야",
            "개자식",
            "씹새끼",
            "씹새끼야",
            "병신",
            "병신아",
            "병신같은",
            "좆같아",
            "좆같다",
            "좆같은",
            "좆밥",
            "좆까",
            "존나",
            "존나게",
            "지랄",
            "지랄마",
            "지랄하네",
            "미친놈",
            "미친놈아",
            "미친년",
            "미친년아",
            "느금마",
            "니애미",
            "니애비",
            "장애충",
            "한남충",
            "한녀충",
            "김치녀",
            "맘충",
            "짱깨",
            "쪽바리",
            "fuck",
            "fucks",
            "fucking",
            "fucker",
            "fuckers",
            "f*ck",
            "fuk",
            "fck",
            "motherfucker",
            "motherfuckers",
            "shit",
            "sh*t",
            "bullshit",
            "bitch",
            "bitches",
            "b!tch",
            "asshole",
            "assholes",
            "dickhead",
            "cunt",
            "retard",
            "retarded",
            "nigger",
            "niggers",
            "faggot",
            "faggots",
            "chink",
            "kike",
        };

        private const string WordCharacter = @"[\p{L}\p{M}\p{N}]";
        private const string OptionalSeparator = @"[\p{Zs}._*·~!?-]{0,3}";
        private static readonly Regex _formatCharacters = new(@"\p{Cf}");
        private static readonly Regex _blocked = new(
            $"(?<!{WordCharacter})(?:{string.Join("|", _expressions.Select(BuildPattern))})(?!{WordCharacter})",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        );

        public static bool ContainsBlockedExpression(string message)
        {
            var normalized = _formatCharacters
                .Replace(message, "")
                .Normalize(NormalizationForm.FormKC);
            return _blocked.IsMatch(normalized);
        }

        private static string BuildPattern(string expression)
        {
            return string.Join(
                OptionalSeparator,
                expression
                    .Normalize(NormalizationForm.FormKC)
                    .Select(c => Regex.Escape(c.ToString()))
            );
        }
    }
}
