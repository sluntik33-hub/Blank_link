using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace BlankLink.Client;

internal sealed partial class Engine(string bin) : IDisposable
{
    private Process? process;
    private SafeFileHandle? job;
    internal event Action? Exited;
    internal Strategy? Current { get; private set; }
    internal string? LastInterruption { get; private set; }
    internal bool Running => process is { HasExited: false };
    internal int? Pid => Running ? process?.Id : null;

    internal async Task StartAsync(Strategy profile, CancellationToken token)
    {
        Stop();
        var info = new ProcessStartInfo(Path.Combine(bin, "winws2.exe"))
        {
            WorkingDirectory = bin, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardError = true, RedirectStandardOutput = true
        };

        foreach (string argument in profile.Arguments)
            info.ArgumentList.Add(argument);

        // Only the bundled engine and Windows libraries are needed in this process.
        info.Environment.Clear();
        info.Environment["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        info.Environment["WINDIR"] = info.Environment["SystemRoot"];
        info.Environment["PATH"] = bin + ";" + Environment.SystemDirectory;
        info.Environment["TEMP"] = bin;
        info.Environment["TMP"] = bin;

        try
        {
            job = Job.Create();
            process = Process.Start(info) ?? throw new InvalidOperationException("Не удалось запустить winws2.");
            if (!Job.AssignProcessToJobObject(job, process.SafeHandle) && !process.HasExited)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            var stderr = DrainAsync(process.StandardError, 800);
            _ = DrainAsync(process.StandardOutput, 0);
            process.Exited += (_, _) => Exited?.Invoke();
            process.EnableRaisingEvents = true;

            await Task.Delay(700, token);
            if (!Running)
            {
                string detail = (await stderr.WaitAsync(token)).Trim();
                string reason=detail.Contains("WinDivert",StringComparison.OrdinalIgnoreCase)
                    ? " Проверьте драйвер WinDivert и другие сетевые программы." : "";
                LastInterruption=$"{profile.Code} · ошибка запуска {process.ExitCode} · {DateTime.UtcNow:u}";
                throw new InvalidOperationException($"winws2 завершился с кодом {process.ExitCode}."+reason);
            }

            Current = profile;
        }
        catch
        {
            Stop();
            throw;
        }
    }

    internal void Stop()
    {
        // Check before disposing the job, so normal stops are never counted as failures.
        if (Current is { } profile && process is { HasExited:true })
            LastInterruption=$"{profile.Code} · код выхода {process.ExitCode} · {DateTime.UtcNow:u}";
        Current = null;
        job?.Dispose();
        job = null;
        if (process is null)
            return;

        try
        {
            if (!process.WaitForExit(150))
                process.Kill(entireProcessTree: true);

            if (!process.WaitForExit(2000))
                throw new InvalidOperationException("winws2 продолжает работать после остановки.");
        }
        finally
        {
            process.Dispose();
            process = null;
        }
    }

    private static async Task<string> DrainAsync(StreamReader reader, int limit)
    {
        var buffer = new char[1024];
        var tail = new System.Text.StringBuilder(limit);
        try
        {
            int count;
            while ((count = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false)) != 0)
            {
                if (limit == 0)
                    continue;
                tail.Append(buffer, 0, count);
                if (tail.Length > limit)
                    tail.Remove(0, tail.Length - limit);
            }
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        return tail.ToString();
    }

    public void Dispose() => Stop();

    private static class Job
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimits
        {
            public long ProcessTime, JobTime;
            public uint Flags;
            public nuint MinimumWorkingSet, MaximumWorkingSet;
            public uint ActiveProcesses;
            public nuint Affinity;
            public uint PriorityClass, SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Limits
        {
            public BasicLimits Basic;
            public ulong ReadOperations, WriteOperations, OtherOperations;
            public ulong ReadBytes, WriteBytes, OtherBytes;
            public nuint ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string? name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(SafeFileHandle job,
            int infoClass, ref Limits information, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

        internal static SafeFileHandle Create()
        {
            var handle = CreateJobObject(IntPtr.Zero, null);
            var limits = new Limits { Basic = new BasicLimits { Flags = 0x2000 } };
            if (!handle.IsInvalid && SetInformationJobObject(handle, 9, ref limits, (uint)Marshal.SizeOf<Limits>()))
                return handle;

            int error = Marshal.GetLastWin32Error();
            handle.Dispose();
            throw new Win32Exception(error);
        }
    }
}
