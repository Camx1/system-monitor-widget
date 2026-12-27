using System.Diagnostics;

namespace SystemWidget.Services;

public sealed class AutoStartService
{
    private const string TaskName = "SystemWidgetAutoStart";

    public bool IsEnabled()
    {
        try
        {
            var (exitCode, _, _) = RunSchtasks($"/Query /TN \"{TaskName}\"");
            return exitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public (bool Success, string? Error) SetEnabled(bool enable)
    {
        try
        {
            if (enable)
            {
                var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    return (false, "Не вдалося визначити шлях до SystemWidget.exe.");
                }

                var args = $"/Create /TN \"{TaskName}\" /TR \"\\\"{exePath}\\\"\" /SC ONLOGON /RL HIGHEST /F";
                var (exitCode, stdout, stderr) = RunSchtasks(args);
                if (exitCode == 0)
                {
                    return (true, null);
                }

                var msg = !string.IsNullOrWhiteSpace(stderr) ? stderr : stdout;
                return (false, string.IsNullOrWhiteSpace(msg) ? $"Код помилки schtasks: {exitCode}" : msg.Trim());
            }
            else
            {
                if (!IsEnabled())
                {
                    return (true, null);
                }

                var (exitCode, stdout, stderr) = RunSchtasks($"/Delete /TN \"{TaskName}\" /F");
                if (exitCode == 0)
                {
                    return (true, null);
                }

                var msg = !string.IsNullOrWhiteSpace(stderr) ? stderr : stdout;
                return (false, string.IsNullOrWhiteSpace(msg) ? $"Код помилки schtasks: {exitCode}" : msg.Trim());
            }
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static (int ExitCode, string StdOut, string StdErr) RunSchtasks(string arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit(3000);
        return (process.ExitCode, stdout, stderr);
    }
}
