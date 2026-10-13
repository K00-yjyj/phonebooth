using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace UnityLint
{
    internal sealed record Finding(string Rule, int Line, int Column, string Message);

    internal static class CodeRules
    {
        internal static IEnumerable<Finding> Analyze(string source, IEnumerable<string> symbols)
        {
            var tree = CSharpSyntaxTree.ParseText(
                source,
                new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols)
            );
            var root = tree.GetRoot();
            foreach (
                var error in tree.GetDiagnostics()
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
            )
            {
                var position = error.Location.GetLineSpan().StartLinePosition;
                yield return new Finding(
                    error.Id,
                    position.Line + 1,
                    position.Character + 1,
                    error.GetMessage()
                );
            }

            foreach (var node in root.DescendantNodes())
            {
                var statement = node switch
                {
                    IfStatementSyntax conditional => conditional.Statement,
                    ElseClauseSyntax alternative
                        when alternative.Statement is not IfStatementSyntax =>
                        alternative.Statement,
                    ForStatementSyntax loop => loop.Statement,
                    CommonForEachStatementSyntax loop => loop.Statement,
                    WhileStatementSyntax loop => loop.Statement,
                    DoStatementSyntax loop => loop.Statement,
                    UsingStatementSyntax resource => resource.Statement,
                    LockStatementSyntax monitor => monitor.Statement,
                    _ => null,
                };
                if (statement != null && statement is not BlockSyntax)
                {
                    yield return At(
                        statement,
                        "UL002",
                        "조건문·반복문 본문에 중괄호를 사용하세요."
                    );
                }

                if (node is CatchClauseSyntax caught && caught.Block.Statements.Count == 0)
                {
                    yield return At(
                        caught,
                        "UL003",
                        "빈 catch로 예외를 숨기지 마세요. 처리하거나 다시 던지세요."
                    );
                }

                var named = node switch
                {
                    BaseTypeDeclarationSyntax type => type.Identifier,
                    DelegateDeclarationSyntax type => type.Identifier,
                    MethodDeclarationSyntax method => method.Identifier,
                    PropertyDeclarationSyntax property => property.Identifier,
                    EventDeclarationSyntax eventMember => eventMember.Identifier,
                    EnumMemberDeclarationSyntax member => member.Identifier,
                    _ => default,
                };
                if (named.RawKind != 0 && !IsPascalCase(named.ValueText))
                {
                    yield return At(
                        node,
                        "UL004",
                        $"타입·메서드·프로퍼티 이름은 PascalCase로 작성하세요: {named.ValueText}"
                    );
                }

                if (
                    node is ParameterSyntax parameter
                    && !(
                        parameter.Parent?.Parent is RecordDeclarationSyntax
                            ? IsPascalCase(parameter.Identifier.ValueText)
                            : IsCamelCase(parameter.Identifier.ValueText)
                    )
                )
                {
                    yield return At(
                        node,
                        "UL004",
                        $"매개변수 이름은 camelCase로 작성하세요: {parameter.Identifier.ValueText}"
                    );
                }

                if (node is VariableDeclaratorSyntax variable)
                {
                    var name = variable.Identifier.ValueText;
                    if (variable.Parent?.Parent is FieldDeclarationSyntax field)
                    {
                        var isConstant = field.Modifiers.Any(SyntaxKind.ConstKeyword);
                        var isPrivate = !field.Modifiers.Any(modifier =>
                            modifier.IsKind(SyntaxKind.PublicKeyword)
                            || modifier.IsKind(SyntaxKind.ProtectedKeyword)
                            || modifier.IsKind(SyntaxKind.InternalKeyword)
                        );
                        var valid =
                            isConstant || !isPrivate
                                ? IsPascalCase(name)
                                : name.StartsWith('_') && name.Length > 1 && IsCamelCase(name[1..]);
                        if (!valid)
                        {
                            yield return At(
                                node,
                                "UL004",
                                $"필드 이름을 확인하세요: {name}. private는 _camelCase, 상수·공개 필드는 PascalCase입니다."
                            );
                        }
                    }
                    else if (
                        variable.Parent?.Parent is EventFieldDeclarationSyntax
                        && !IsPascalCase(name)
                    )
                    {
                        yield return At(
                            node,
                            "UL004",
                            $"이벤트 이름은 PascalCase로 작성하세요: {name}"
                        );
                    }
                    else if (
                        variable.Parent?.Parent is LocalDeclarationStatementSyntax local
                        && local.Modifiers.Any(SyntaxKind.ConstKeyword)
                    )
                    {
                        if (!IsPascalCase(name))
                        {
                            yield return At(
                                node,
                                "UL004",
                                $"지역 상수 이름은 PascalCase로 작성하세요: {name}"
                            );
                        }
                    }
                    else if (
                        variable.Parent?.Parent is not EventFieldDeclarationSyntax
                        && !IsCamelCase(name)
                    )
                    {
                        yield return At(
                            node,
                            "UL004",
                            $"지역 변수 이름은 camelCase로 작성하세요: {name}"
                        );
                    }
                }

                if (node is FieldDeclarationSyntax exposed && IsMutableUnityField(exposed))
                {
                    yield return At(
                        node,
                        "UL005",
                        "Unity 컴포넌트의 변경 가능한 public 필드는 캡슐화하세요. Inspector 값은 [SerializeField] private로 선언하세요."
                    );
                }

                if (
                    node is ConditionalExpressionSyntax choice
                    && choice.Ancestors().OfType<ConditionalExpressionSyntax>().Any()
                )
                {
                    yield return At(
                        node,
                        "UL006",
                        "중첩 삼항식을 읽기 쉬운 if 또는 switch로 풀어 쓰세요."
                    );
                }

                if (node is FileScopedNamespaceDeclarationSyntax)
                {
                    yield return At(
                        node,
                        "UL007",
                        "Unity C# 9에서는 중괄호를 사용하는 namespace를 작성하세요."
                    );
                }
            }
        }

        internal static bool IsGenerated(string source) =>
            CSharpSyntaxTree
                .ParseText(source)
                .GetRoot()
                .GetLeadingTrivia()
                .Any(trivia =>
                    (
                        trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                        || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
                    )
                    && (
                        trivia
                            .ToString()
                            .Contains("<auto-generated", StringComparison.OrdinalIgnoreCase)
                        || trivia
                            .ToString()
                            .Contains("<autogenerated", StringComparison.OrdinalIgnoreCase)
                    )
                );

        private static bool IsMutableUnityField(FieldDeclarationSyntax field) =>
            field.Modifiers.Any(SyntaxKind.PublicKeyword)
            && !field.Modifiers.Any(SyntaxKind.StaticKeyword)
            && !field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword)
            && !field.Modifiers.Any(SyntaxKind.ConstKeyword)
            && field.Parent is ClassDeclarationSyntax owner
            && owner.BaseList?.Types.Any(baseType =>
                baseType.Type.ToString().Split('.').Last() is "MonoBehaviour" or "ScriptableObject"
            ) == true;

        private static bool IsPascalCase(string name) =>
            name.Length > 0 && char.IsUpper(name[0]) && !name.Contains('_');

        private static bool IsCamelCase(string name) =>
            name == "_" || (name.Length > 0 && char.IsLower(name[0]) && !name.Contains('_'));

        private static Finding At(SyntaxNode node, string rule, string message)
        {
            var position = node.GetLocation().GetLineSpan().StartLinePosition;
            return new Finding(rule, position.Line + 1, position.Character + 1, message);
        }
    }
}
