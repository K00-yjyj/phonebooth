using System.Diagnostics;
using System.Text;

namespace UnityLint
{
    internal static class Git
    {
        internal static string Run(params string[] arguments)
        {
            var start = new ProcessStartInfo("git")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                UseShellExecute = false,
            };
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            using var process =
                Process.Start(start)
                ?? throw new InvalidOperationException("Git을 실행하지 못했습니다.");
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(error.GetAwaiter().GetResult().Trim());
            }

            return output.GetAwaiter().GetResult();
        }

        internal static string[] Paths(string output) =>
            output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }
}
