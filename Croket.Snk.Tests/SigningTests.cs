using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;
using Mono.Cecil;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Croket.Snk.Tests;

/// <summary>They use real files and the real key store, always with containers of their own that are deleted at the end.</summary>
public sealed class SigningTests : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("croket-snk-").FullName;
    readonly string _container = "croket-snk-test-" + Guid.NewGuid().ToString("N");
    readonly string? _data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");

    public SigningTests() => Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(_folder, "data"));

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", _data);
        if (OperatingSystem.IsWindows()) DeleteContainer(_container);
        Directory.Delete(_folder, true);
    }

    [SupportedOSPlatform("windows")]
    static void DeleteContainer(string name)
    {
        try
        {
            using var rsa = new RSACryptoServiceProvider(new CspParameters(1, "Microsoft Strong Cryptographic Provider", name) { KeyNumber = (int)KeyNumber.Signature, Flags = CspProviderFlags.UseExistingKey });
            rsa.PersistKeyInCsp = false;
            rsa.Clear();
        }
        catch (CryptographicException) { /* The test did not create it. */ }
    }

    /// <summary>A real assembly, not signed and with its PDB.</summary>
    string Sample()
    {
        string source = typeof(StrongNamer).Assembly.Location, target = Path.Combine(_folder, "Croket.Snk.Core.dll");
        File.Copy(source, target);
        File.Copy(Path.ChangeExtension(source, ".pdb"), Path.ChangeExtension(target, ".pdb"));
        return target;
    }

    SignOptions Options(bool sign = true) => new() { Sign = sign, Scope = KeyScope.User, Container = _container, Password = "contraseña de prueba" };

    [Theory]
    [InlineData(1024)]
    [InlineData(2048)]
    [InlineData(4096)]
    public void SignsWithAValidSignatureAndKeepsTheOriginal(int bits)
    {
        string path = Sample();
        byte[] original = File.ReadAllBytes(path);
        var o = Options();
        o.Bits = bits;

        var r = StrongNamer.Process(path, o);

        Assert.True(r.Signed && r.SnkCreated && r.Registered && r.SignatureValid);
        Assert.Equal(original, File.ReadAllBytes(r.BackupPath!));
        Assert.Equal(r.NewToken, Convert.ToHexStringLower(AssemblyName.GetAssemblyName(path).GetPublicKeyToken()!));
        Assert.Equal(bits, StrongNameKey.Load(r.SnkPath!).BitLength);
        Assert.True(StrongNamer.Inspect(path).SignatureValid);
        Assert.Empty(Directory.GetDirectories(_folder, ".croket-snk-*"));
    }

    [Fact]
    public void AChangedByteMakesTheSignatureInvalid()
    {
        string path = Sample();
        StrongNamer.Process(path, Options());
        byte[] bytes = File.ReadAllBytes(path);
        bytes[bytes.Length / 2] ^= 1;
        File.WriteAllBytes(path, bytes);

        Assert.False(AssemblySigner.IsValid(path));
    }

    [Fact]
    public void ThePdbStillBelongsToTheAssembly()
    {
        string path = Sample();
        StrongNamer.Process(path, Options());

        using var a = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { ReadSymbols = true });
        Assert.Contains(a.MainModule.Types.SelectMany(static t => t.Methods), static m => m.DebugInformation.HasSequencePoints);
    }

    [Fact]
    public void TheKeyIsUsedAgainAndCanComeFromTheStore()
    {
        string path = Sample();
        var first = StrongNamer.Process(path, Options());
        var second = StrongNamer.Process(path, Options());
        Assert.False(second.SnkCreated || second.Registered);
        Assert.Equal(first.NewToken, second.NewToken);
        Assert.NotEqual(first.BackupPath, second.BackupPath);

        File.Delete(first.SnkPath!);
        var third = StrongNamer.Process(path, Options());
        Assert.Equal(first.NewToken, third.NewToken);
        Assert.Equal(first.NewToken, Convert.ToHexStringLower(StrongNameKey.Load(third.SnkPath!).PublicKeyToken));
    }

    [Fact]
    public void AnotherKeyIsOnlyUsedWithPermission()
    {
        string path = Sample();
        var first = StrongNamer.Process(path, Options());
        byte[] signed = File.ReadAllBytes(path), oldKey = File.ReadAllBytes(first.SnkPath!);
        var o = Options();
        o.ForceKey = true;

        Assert.Contains("--force-rekey", Assert.Throws<InvalidOperationException>(() => StrongNamer.Process(path, o)).Message, StringComparison.Ordinal);
        o.ForceRekey = true;
        Assert.Contains("--force-register", Assert.Throws<InvalidOperationException>(() => StrongNamer.Process(path, o)).Message, StringComparison.Ordinal);
        Assert.Equal(signed, File.ReadAllBytes(path));
        Assert.Equal(oldKey, File.ReadAllBytes(first.SnkPath!));

        o.ForceRegister = true;
        var r = StrongNamer.Process(path, o);
        Assert.True(r.SignatureValid);
        Assert.NotEqual(first.NewToken, r.NewToken);
        Assert.Equal(oldKey, File.ReadAllBytes(first.SnkPath + ".bak"));
    }

    [Fact]
    public void ASimulationWritesNothing()
    {
        string path = Sample();
        string[] before = Directory.GetFileSystemEntries(_folder);
        var o = Options();
        o.DryRun = true;

        var r = StrongNamer.Process(path, o);

        Assert.False(r.Signed || r.Registered);
        Assert.Equal(before, Directory.GetFileSystemEntries(_folder));
        Assert.Null(KeyStore.TryExport(_container, KeyScope.User));
    }

    [Fact]
    public void WithoutSignOnlyTheKeyIsCreated()
    {
        string path = Sample();
        byte[] before = File.ReadAllBytes(path);
        var o = Options(sign: false);
        o.PublicOnly = true;

        StrongNamer.Process(path, o);

        Assert.Equal(before, File.ReadAllBytes(path));
        string publicKey = Path.Combine(_folder, "Croket.Snk.Core.public.snk");
        Assert.False(StrongNameKey.Load(publicKey).HasPrivate);
        o.KeyPath = publicKey;
        Assert.Throws<InvalidOperationException>(() => StrongNamer.Process(path, o));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(_folder, "Croket.Snk.Core.snk")));
    }

    [Fact]
    public void OtherFilesAreRejectedWithoutChanges()
    {
        string text = Path.Combine(_folder, "a.dll"), damaged = Path.Combine(_folder, "b.snk"), native = Path.Combine(_folder, "native.dll");
        File.WriteAllText(text, "no");
        File.WriteAllBytes(damaged, [7, 2, 0, 0, 0, 36, 0, 0, 82, 83, 65, 50, 0, 4, 0, 0, 1, 0, 1, 0, 9, 9]);
        File.Copy(typeof(object).Assembly.Location, native);

        Assert.Throws<InvalidDataException>(() => StrongNamer.Inspect(text));
        Assert.Throws<FileNotFoundException>(() => StrongNamer.Inspect(Path.Combine(_folder, "none.dll")));
        Assert.Throws<InvalidDataException>(() => StrongNameKey.Load(damaged));
        var o = Options();
        o.ForceRekey = true;
        byte[] before = File.ReadAllBytes(native);
        Assert.Throws<InvalidDataException>(() => StrongNamer.Process(native, o));
        Assert.Equal(before, File.ReadAllBytes(native));
    }

    [Fact]
    public void TheConsoleSignsAndShowsJson()
    {
        string path = Sample(), log = Path.Combine(_folder, "a.log");
        var (code, output, _) = Run(path, "--scope", "user", "--container", _container, "--sign", "--json", "--log", log);

        Assert.Equal(0, code);
        using var json = JsonDocument.Parse(output);
        Assert.True(json.RootElement[0].GetProperty("SignatureValid").GetBoolean());
        Assert.Equal(".NETCoreApp,Version=v11.0", json.RootElement[0].GetProperty("TargetFramework").GetString());
        Assert.Contains("Croket.Snk.Core", File.ReadAllText(log), StringComparison.Ordinal);
        Assert.Equal(0, Run("--verify", path).Code);
    }

    [Fact]
    public void TheConsoleReportsErrorsInTheChosenLanguage()
    {
        string path = Sample();
        Assert.Equal(1, Run("--verify", path).Code);
        Assert.Equal(1, Run("none.dll").Code);
        var (code, _, error) = Run("--bits", "7", path, "--lang", "es");
        Assert.Equal(2, code);
        Assert.Contains("--bits admite", error, StringComparison.Ordinal);
        Assert.Contains("--bits needs", Run("--bits", "7", path, "--lang", "en").Error, StringComparison.Ordinal);
        Assert.Contains("Signs .NET", Run("--help", "--lang", "en").Output, StringComparison.Ordinal);
        Assert.Contains("Firma ensamblados", Run("--help", "--lang", "es").Output, StringComparison.Ordinal);
        Assert.Equal(2, Run("--sign").Code);
    }

    [Fact]
    public void OutsideWindowsTheKeyIsOnlyStoredEncrypted()
    {
        if (OperatingSystem.IsWindows()) return;
        string path = Sample();
        var o = Options();
        o.Password = null;
        Assert.False(StrongNamer.Process(path, o).Registered);
        string keys = Path.Combine(_folder, "data", "croket-snk", "keys"), file = Path.Combine(keys, _container + ".p8"), old = Path.Combine(keys, _container + ".snk");
        Assert.False(Directory.Exists(keys));

        // A key that an earlier version stored without encryption.
        string snk = Path.Combine(_folder, "Croket.Snk.Core.snk");
        Directory.CreateDirectory(keys);
        File.Copy(snk, old);
        Assert.Contains(old, StrongNamer.Process(path, o).StoreNote, StringComparison.Ordinal);
        var r = StrongNamer.Process(path, Options());
        Assert.True(r.Registered);
        Assert.False(File.Exists(old));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
        Assert.Equal(-1, File.ReadAllBytes(file).AsSpan().IndexOf(File.ReadAllBytes(snk).AsSpan(20, 32)));

        File.Delete(snk);
        Assert.Contains("--ask-password", Assert.Throws<InvalidOperationException>(() => StrongNamer.Process(path, o)).Message, StringComparison.Ordinal);
        o.Password = "otra";
        Assert.Throws<InvalidDataException>(() => StrongNamer.Process(path, o));
        Assert.Equal(r.NewToken, StrongNamer.Process(path, Options()).NewToken);
    }

    [Fact]
    public void StoreOnlyLeavesNoKeyFile()
    {
        string path = Sample();
        var o = Options();
        o.StoreOnly = true;
        var first = StrongNamer.Process(path, o);
        Assert.True(first.Registered && first.SignatureValid);
        Assert.Null(first.SnkPath);
        Assert.Equal(first.NewToken, StrongNamer.Process(path, o).NewToken);
        Assert.Empty(Directory.GetFiles(_folder, "*.snk"));
    }

    [Fact]
    public void SeveralAssembliesWithoutCopiesOrTextAndOneError()
    {
        string path = Sample(), other = Path.Combine(_folder, "Other.dll"), snk = Path.Combine(_folder, "own.snk"), log = Path.Combine(_folder, "a.log");
        File.Copy(path, other);

        var (code, output, error) = Run(path, "none.dll", other, "--sign", "--no-backup", "--silent", "--key", snk, "--scope", "user", "--container", _container, "--log", log, "--lang", "en");

        Assert.Equal((1, ""), (code, output));
        Assert.Contains("none.dll", error, StringComparison.Ordinal);
        Assert.True(AssemblySigner.IsValid(path) && AssemblySigner.IsValid(other));
        Assert.Equal(AssemblyName.GetAssemblyName(path).GetPublicKeyToken(), AssemblyName.GetAssemblyName(other).GetPublicKeyToken());
        Assert.Empty(Directory.GetFiles(_folder, "*.bak*"));
        Assert.Contains("[ERROR] none.dll", File.ReadAllText(log), StringComparison.Ordinal);
    }

    static (int Code, string Output, string Error) Run(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "croket-snk.dll"), .. arguments])
        { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, CreateNoWindow = true };
        using var p = Process.Start(start)!;
        p.StandardInput.Close();
        var error = p.StandardError.ReadToEndAsync();
        string output = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, output, error.Result);
    }
}