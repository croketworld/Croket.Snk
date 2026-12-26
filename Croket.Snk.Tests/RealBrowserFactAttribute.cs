namespace Croket.Snk.Tests;

/// <summary>A test that opens and closes the browser. It only runs in a Windows where CROKET_SNK_REAL is 1, such as a machine of GitHub.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class RealBrowserFactAttribute : FactAttribute
{
    public RealBrowserFactAttribute()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("CROKET_SNK_REAL") != "1")
            Skip = "It opens the browser: only in a Windows that is thrown away.";
    }
}
