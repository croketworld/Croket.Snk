using System.Globalization;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Croket.Snk.Tests;

/// <summary>The options, the menu and the assemblies that need special care.</summary>
public sealed class ConsoleTests : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("croket-snk-console-").FullName;
    readonly string? _data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
    readonly CultureInfo _culture = CultureInfo.CurrentUICulture;
    readonly TextReader _in = Console.In;
    readonly TextWriter _out = Console.Out;

    public ConsoleTests()
    {
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(_folder, "data"));
        Local.TryUse("en");
    }

    public void Dispose()
    {
        Console.SetIn(_in);
        Console.SetOut(_out);
        CultureInfo.CurrentUICulture = _culture;
        CultureInfo.DefaultThreadCurrentUICulture = null;
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", _data);
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void EveryOptionIsRead()
    {
        var o = Croket.Snk.Options.Parse(["a.dll", "--sign", "--key", "k.snk", "--container", "c", "--scope", "machine", "--bits", "4096", "--force-key", "--force-register", "--force-rekey",
            "--public-key-only", "--store-only", "--ask-password", "--no-backup", "--dry-run", "--json", "--silent", "--log", "a.log", "--", "--b.dll"]);

        Assert.Equal(["a.dll", "--b.dll"], o.Targets);
        Assert.Equal(("k.snk", "c", KeyScope.Machine, 4096, "a.log"), (o.Sign.KeyPath, o.Sign.Container, o.Sign.Scope, o.Sign.Bits, o.LogPath));
        Assert.True(o.Sign.Sign && o.Sign.ForceKey && o.Sign.ForceRegister && o.Sign.ForceRekey && o.Sign.PublicOnly && o.Sign.StoreOnly && o.Sign.DryRun);
        Assert.True(o.AskPassword && o.Json && o.Silent);
        Assert.False(o.Sign.Backup);
    }

    [Fact]
    public void WithoutOptionsNothingIsForced()
    {
        var o = Croket.Snk.Options.Parse(["a.dll"]);

        Assert.Equal((Command.Process, KeyScope.Machine, 2048, true), (o.Command, o.Sign.Scope, o.Sign.Bits, o.Sign.Backup));
        Assert.False(o.Sign.Sign || o.Sign.ForceKey || o.Sign.ForceRegister || o.Sign.ForceRekey || o.Sign.StoreOnly || o.Sign.DryRun);
    }

    [Theory]
    [InlineData("path of the assembly")]
    [InlineData("unknown option", "a.dll", "--nothing")]
    [InlineData("needs a value", "a.dll", "--key")]
    [InlineData("--scope needs", "a.dll", "--scope", "all")]
    [InlineData("--lang needs", "a.dll", "--lang", "fr")]
    [InlineData("--bits needs", "a.dll", "--bits", "-1024")]
    public void WrongOptionsAreExplained(string expected, params string[] arguments) =>
        Assert.Contains(expected, Assert.Throws<ArgumentException>(() => Croket.Snk.Options.Parse(arguments)).Message, StringComparison.Ordinal);

    [Fact]
    public void TheMenuShowsSimulatesAndGoesOnAfterAnError()
    {
        string path = Sample();
        byte[] before = File.ReadAllBytes(path);

        var (code, screen) = Menu("1", $"\"{path}\"", "2", path, "", "1", "none.dll", "1", "", "9", "4", "5", "0");

        Assert.Equal(0, code);
        Assert.Contains("not signed", screen, StringComparison.Ordinal);
        Assert.Contains("would be created", screen, StringComparison.Ordinal);
        Assert.Contains("The file does not exist", screen, StringComparison.Ordinal);
        Assert.Contains("not in the menu", screen, StringComparison.Ordinal);
        Assert.Contains("--force-rekey", screen, StringComparison.Ordinal);
        Assert.Contains("Idioma: español", screen, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Empty(Directory.GetFiles(_folder, "*.snk"));
        Assert.Equal(0, Menu("1").Code);
        Assert.DoesNotContain("not in the menu", Menu("\uFEFF0").Screen, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmbeddedPdbIsKept()
    {
        string path = Sample(embedded: true);
        var key = StrongNameKey.Create(2048);

        AssemblySigner.Sign(path, key, backup: false, AssemblyProbe.Probe(path));

        Assert.True(AssemblySigner.IsValid(path));
        Assert.True(AssemblyProbe.Probe(path).HasEmbeddedPdb);
        using var a = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true, ReadSymbols = true, SymbolReaderProvider = new EmbeddedPortablePdbReaderProvider() });
        Assert.Contains(a.MainModule.Types.SelectMany(static t => t.Methods), static m => m.DebugInformation.HasSequencePoints);
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Fact]
    public void AnAssemblyWithAKeyButNotSignedIsRecognisedAndCompleted()
    {
        var key = StrongNameKey.Create(2048);
        string path = Sample(publicKey: key.PublicKeyBlob);
        var before = StrongNamer.Inspect(path);
        Assert.True(before.WasDelaySigned && !before.WasSigned && !before.SignatureValid);

        string? copy = AssemblySigner.Sign(path, key, backup: true, AssemblyProbe.Probe(path));

        var after = StrongNamer.Inspect(path);
        Assert.True(after.WasSigned && after.SignatureValid);
        Assert.Equal(before.PreviousToken, after.PreviousToken);
        Assert.Equal(path + ".bak", copy);
    }

    [Fact]
    public void AKeySurvivesItsFileAndItsPassword()
    {
        var key = StrongNameKey.Create(2048);
        string plain = Path.Combine(_folder, "a.snk"), encrypted = Path.Combine(_folder, "a.p8");
        Assert.Null(key.Save(plain));
        key.SaveEncrypted(encrypted, "ñandú 1");

        Assert.Equal(key.PrivateBlob, StrongNameKey.Load(plain).PrivateBlob);
        Assert.Equal(key.PublicKeyBlob, StrongNameKey.LoadEncrypted(encrypted, "ñandú 1").PublicKeyBlob);
        Assert.Throws<InvalidDataException>(() => StrongNameKey.LoadEncrypted(encrypted, "nandu 1"));
        Assert.Equal(plain + ".bak", StrongNameKey.Create(1024).Save(plain));
        Assert.Equal(key.PrivateBlob, StrongNameKey.Load(plain + ".bak").PrivateBlob);
    }

    string Sample(bool embedded = false, byte[]? publicKey = null)
    {
        string source = typeof(StrongNamer).Assembly.Location, target = Path.Combine(_folder, "Croket.Snk.Core.dll");
        if (!embedded && publicKey is null) { File.Copy(source, target); return target; }
        using var a = AssemblyDefinition.ReadAssembly(source, new ReaderParameters { InMemory = true, ReadSymbols = true });
        if (publicKey is not null) (a.Name.PublicKey, a.Name.HasPublicKey) = (publicKey, true);
        a.Write(target, embedded ? new WriterParameters { WriteSymbols = true, SymbolWriterProvider = new EmbeddedPortablePdbWriterProvider() } : new WriterParameters());
        return target;
    }

    static (int Code, string Screen) Menu(params string[] keys)
    {
        using var output = new StringWriter();
        using var input = new StringReader(string.Join('\n', keys));
        Console.SetOut(output);
        Console.SetIn(input);
        return (Croket.Snk.Menu.Run(), output.ToString());
    }
}
