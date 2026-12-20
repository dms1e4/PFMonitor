using System.Diagnostics;
using System.Text;

namespace PFMonitor.Setup;

internal sealed record ProcessResult(int ExitCode, string StdOut, string StdErr, bool TimedOut, string? StartError)
{
    public bool Started => StartError is null;
}

internal static class ProcessRunner
{
    public static string ResolveExecutable(string fileName)
    {
        if (!string.Equals(fileName, "powershell.exe", StringComparison.OrdinalIgnoreCase))
            return fileName;
        var full = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell",
            "v1.0",
            "powershell.exe");
        return File.Exists(full) ? full : fileName;
    }

    public static ProcessResult Run(
        string fileName,
        IEnumerable<string> arguments,
        string? workingDirectory = null,
        int timeoutMilliseconds = 120000)
    {
        fileName = ResolveExecutable(fileName);
        var isWindowsPowerShell = string.Equals(fileName, "powershell.exe", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(Path.GetFileName(fileName), "powershell.exe", StringComparison.OrdinalIgnoreCase);
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
        };
        // Se il wizard è avviato da PowerShell 7/CI, PSModulePath può contenere moduli incompatibili
        // con Windows PowerShell 5.1: lasciare che costruisca il percorso moduli predefinito.
        if (isWindowsPowerShell)
            startInfo.Environment.Remove("PSModulePath");
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        try
        {
            using var process = new Process { StartInfo = startInfo };
            var stdout = new StringBuilder();
            var stderr = new StringBuilder();
            using var stdoutDone = new ManualResetEventSlim(false);
            using var stderrDone = new ManualResetEventSlim(false);

            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data is null)
                {
                    stdoutDone.Set();
                    return;
                }
                lock (stdout)
                    stdout.AppendLine(e.Data);
            };
            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is null)
                {
                    stderrDone.Set();
                    return;
                }
                lock (stderr)
                    stderr.AppendLine(e.Data);
            };

            if (!process.Start())
                return new ProcessResult(-1, string.Empty, string.Empty, false, "Processo non avviato.");

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            var exited = process.WaitForExit(timeoutMilliseconds);
            if (!exited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                }
                catch
                {
                    // Il timeout viene riportato al chiamante.
                }
            }
            else
            {
                process.WaitForExit();
            }

            stdoutDone.Wait(2000);
            stderrDone.Wait(2000);

            string outText;
            lock (stdout)
                outText = stdout.ToString();
            string errText;
            lock (stderr)
                errText = stderr.ToString();
            return new ProcessResult(
                exited ? process.ExitCode : -1,
                outText,
                errText,
                !exited,
                null);
        }
        catch (Exception ex)
        {
            return new ProcessResult(-1, string.Empty, string.Empty, false, ex.Message);
        }
    }

    public static int RunVisibleConsole(string fileName, string arguments, string? workingDirectory = null)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = ResolveExecutable(fileName),
                Arguments = arguments,
                UseShellExecute = true,
                WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
            };
            using var process = Process.Start(startInfo);
            if (process is null)
                return -1;
            process.WaitForExit();
            return process.ExitCode;
        }
        catch
        {
            return -1;
        }
    }
}
