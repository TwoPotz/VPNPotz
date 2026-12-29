using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VPNPotz.Core;

public record ProcessResult(int ExitCode, string StdOut, string StdErr, bool TimedOut);

public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, TimeSpan timeout, CancellationToken ct);
}

public sealed class ProcessRunner : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, TimeSpan timeout, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var exited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var process = new Process
        {
            EnableRaisingEvents = true,
            StartInfo = new ProcessStartInfo(file, string.Join(" ", args.Select(Quote)))
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };
        process.Exited += (_, _) => exited.TrySetResult(true);
        var stdout = new Output();
        var stderr = new Output();
        process.OutputDataReceived += (_, e) => stdout.Add(e.Data);
        process.ErrorDataReceived += (_, e) => stderr.Add(e.Data);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var stopTimer = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (await Task.WhenAny(exited.Task, Task.Delay(timeout, stopTimer.Token)) == exited.Task)
        {
            stopTimer.Cancel();
            // A background program started by the CLI can hold the pipes open, so do not wait for long.
            await Task.WhenAny(Task.WhenAll(stdout.Closed, stderr.Closed), Task.Delay(1000));
            return new(process.ExitCode, stdout.Text, stderr.Text, false);
        }

        // Only the CLI itself: it may have started the Windscribe app.
        try { process.Kill(); }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }
        ct.ThrowIfCancellationRequested();
        return new(-1, "", "", true);
    }

    sealed class Output
    {
        readonly StringBuilder text = new();
        readonly TaskCompletionSource<bool> closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Closed => closed.Task;
        public string Text { get { lock (text) return text.ToString(); } }
        public void Add(string? line)
        {
            if (line is null) closed.TrySetResult(true);
            else lock (text) text.Append(line).Append('\n');
        }
    }

    /// <summary>Windows argv quoting. .NET Framework has no ProcessStartInfo.ArgumentList.</summary>
    public static string Quote(string arg)
    {
        if (arg.Length > 0 && arg.IndexOfAny([' ', '\t', '\n', '\v', '"']) < 0) return arg;
        var sb = new StringBuilder("\"");
        var slashes = 0;
        foreach (var c in arg)
        {
            if (c == '\\') { slashes++; continue; }
            sb.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
            slashes = 0;
        }
        return sb.Append('\\', slashes * 2).Append('"').ToString();
    }
}
