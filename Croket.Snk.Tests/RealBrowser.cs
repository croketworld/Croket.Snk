using System.Diagnostics;

namespace Croket.Snk.Tests;

/// <summary>Sees whether a page reaches the real browser. Only in a Windows that is thrown away, because it closes the browsers.</summary>
internal static class RealBrowser
{
    private const string Names = "'msedge.exe','chrome.exe','firefox.exe','iexplore.exe'";

    public static void AssertOpens(string address, Action open, Action? seen = null)
    {
        if (Environment.GetEnvironmentVariable("CROKET_SNK_REAL") != "1")
            throw new InvalidOperationException("It closes the browsers: only in a Windows that is thrown away.");
        CloseAll();
        try
        {
            open();
            var commands = string.Empty;
            for (var clock = Stopwatch.StartNew(); clock.Elapsed.TotalSeconds < 60; Thread.Sleep(1000))
            {
                commands = Ask("$_.CommandLine");
                if (commands.Contains(address, StringComparison.Ordinal))
                    break;
            }

            Thread.Sleep(5000);
            seen?.Invoke();
            Assert.Contains(address, commands, StringComparison.Ordinal);
        }
        finally
        {
            CloseAll();
        }
    }

    private static void CloseAll() => Ask("Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue");

    private static string Ask(string each)
    {
        var start = new ProcessStartInfo("powershell.exe") { CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (var argument in new[] { "-NoProfile", "-Command", $"Get-CimInstance Win32_Process | Where-Object Name -in {Names} | ForEach-Object {{ {each} }}" })
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var text = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return text;
    }
}