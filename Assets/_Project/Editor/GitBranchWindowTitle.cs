using System.IO;
using UnityEditor;
using UnityEngine;

// 에디터 창 제목줄에 현재 Git 브랜치를 표시한다.
[InitializeOnLoad]
internal static class GitBranchWindowTitle
{
    private const string BranchRefPrefix = "ref: refs/heads/";

    private static readonly string _headFilePath = Path.Combine(
        Directory.GetParent(Application.dataPath).FullName,
        ".git",
        "HEAD"
    );

    static GitBranchWindowTitle()
    {
        EditorApplication.updateMainWindowTitle += AppendBranchToTitle;
        // 외부 터미널에서 브랜치를 바꾼 뒤 Unity로 돌아오면 갱신한다.
        EditorApplication.focusChanged += hasFocus =>
        {
            if (hasFocus)
            {
                EditorApplication.UpdateMainWindowTitle();
            }
        };
        EditorApplication.UpdateMainWindowTitle();
    }

    private static void AppendBranchToTitle(ApplicationTitleDescriptor descriptor)
    {
        string branch = ReadCurrentBranch();
        if (branch != null)
        {
            descriptor.title += $" [{branch}]";
        }
    }

    private static string ReadCurrentBranch()
    {
        if (!File.Exists(_headFilePath))
        {
            return null;
        }

        string head = File.ReadAllText(_headFilePath).Trim();
        if (head.StartsWith(BranchRefPrefix))
        {
            return head.Substring(BranchRefPrefix.Length);
        }

        // 브랜치가 아닌 커밋을 체크아웃한 상태(detached HEAD)
        return head.Length >= 7 ? head.Substring(0, 7) : head;
    }
}
