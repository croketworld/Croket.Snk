using System.Diagnostics;

namespace Croket.Snk.Tests;

/// <summary>The real program with the real browser. Only in a Windows that is thrown away, with CROKET_SNK_REAL=1.</summary>
public sealed class RealBrowserTests
{
    const string Page = "https://github.com/croketworld/Croket.Snk/issues/new";

    [RealBrowserFact]
    public void SupportOpensTheBrowser() => RealBrowser.AssertOpens(Page, static () => Run("--support"));

    [RealBrowserFact]
    public void TheMenuOpensTheBrowser() => RealBrowser.AssertOpens(Page, static () => Run("--menu", "6", "0"));

    static void Run(string argument, params string[] answers)
    {
        string program = Path.Combine(AppContext.BaseDirectory, typeof(Program).Assembly.GetName().Name + ".dll");
        using var process = Process.Start(new ProcessStartInfo("dotnet", $"\"{program}\" {argument}") { CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true })!;
        foreach (string answer in answers) process.StandardInput.WriteLine(answer);
        process.StandardInput.Close();
        string text = process.StandardOutput.ReadToEnd();
        Assert.True(process.WaitForExit(30_000), "The program did not end.");
        Assert.Equal(0, process.ExitCode);
        Assert.Contains(Page, text, StringComparison.Ordinal);
    }
}
