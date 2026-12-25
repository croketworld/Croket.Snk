namespace Croket.Snk;

/// <summary>What to do with an assembly and its key.</summary>
public sealed class SignOptions
{
    public string? Container { get; set; }
    public string? KeyPath { get; set; }
    public int Bits { get; set; } = 2048;
    public KeyScope Scope { get; set; } = KeyScope.Machine;
    public bool Sign { get; set; }
    public bool ForceKey { get; set; }
    public bool ForceRegister { get; set; }
    public bool ForceRekey { get; set; }
    public bool PublicOnly { get; set; }
    /// <summary>A new key is only kept in the store, without a .snk file.</summary>
    public bool StoreOnly { get; set; }
    /// <summary>Encrypts the stored key outside Windows.</summary>
    public string? Password { get; set; }
    public bool DryRun { get; set; }
    public bool Backup { get; set; } = true;
}

/// <summary>What has been found and done.</summary>
public sealed record RunReport
{
    public required string Assembly { get; init; }
    public required string SimpleName { get; init; }
    public string? Version { get; init; }
    public string? TargetFramework { get; init; }
    public string? PreviousToken { get; init; }
    public bool WasSigned { get; init; }
    public bool WasDelaySigned { get; init; }
    public bool SignatureValid { get; init; }
    public string? SnkPath { get; init; }
    public string? Container { get; init; }
    public string? Scope { get; init; }
    public bool SnkCreated { get; init; }
    public bool Registered { get; init; }
    public string? StoreLocation { get; init; }
    public string? StoreNote { get; init; }
    public bool Signed { get; init; }
    public bool DryRun { get; init; }
    public string? NewToken { get; init; }
    public string? BackupPath { get; init; }
    public IReadOnlyDictionary<string, string?>? Attributes { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>Reads, keeps the key of, and signs assemblies.</summary>
public static class StrongNamer
{
    /// <summary>Shows the assembly and checks its signature. It does not create or store any key.</summary>
    public static RunReport Inspect(string path)
    {
        var info = Probe(path = Path.GetFullPath(path));
        return Report(path, info, AssemblySigner.IsValid(path));
    }

    /// <summary>Finds or creates the key, stores it and, if asked, signs the assembly.</summary>
    public static RunReport Process(string path, SignOptions o)
    {
        path = Path.GetFullPath(path);
        var info = Probe(path);
        string folder = Path.GetDirectoryName(path)!, stem = Path.GetFileNameWithoutExtension(path);
        string snk = o.KeyPath is null ? Path.Combine(folder, stem + ".snk") : Path.GetFullPath(o.KeyPath);
        string container = o.Container ?? info.KeyContainer ?? info.SimpleName;

        // The key comes from the file, from the store or is new, in that order.
        if (o.StoreOnly && o.Password is null && !OperatingSystem.IsWindows())
            throw new InvalidOperationException(Local.T("Para guardar la clave solo en el almacén hace falta una contraseña (--ask-password).", "Keeping the key only in the store needs a password (--ask-password)."));
        bool created = o.ForceKey || !File.Exists(snk);
        var key = !created ? StrongNameKey.Load(snk)
            : (o.ForceKey ? null : KeyStore.TryExport(container, o.Scope, o.Password)) ?? StrongNameKey.Create(o.Bits);
        if (!key.HasPrivate)
            throw new InvalidOperationException(Local.T($"{snk} solo tiene la clave pública. Para firmar hace falta la privada.", $"{snk} only has the public key. Signing needs the private one."));

        if (info.HasPublicKey && !info.PublicKey.SequenceEqual(key.PublicKeyBlob))
        {
            string warning = Local.T("El ensamblado ya lleva otra clave. Firmarlo cambia su identidad y los programas que lo usan dejan de encontrarlo.", "The assembly already has another key. Signing it changes its identity, and the programs that use it will not find it.");
            if (o.Sign && !o.ForceRekey)
                throw new InvalidOperationException(warning + " " + Local.T("Confírmalo con --force-rekey.", "Confirm it with --force-rekey."));
            info.Warnings.Add(warning);
        }

        // It goes before writing files, because it can reject the key.
        var store = KeyStore.Ensure(container, key, o.Scope, o.ForceRegister, o.DryRun, o.Password);
        if (created && !o.StoreOnly && !o.DryRun && key.Save(snk) is { } oldKey)
            info.Warnings.Add(Local.T($"La clave anterior queda en {oldKey}", $"The previous key is in {oldKey}"));
        if (o.PublicOnly && !o.DryRun)
            File.WriteAllBytes(Path.Combine(folder, stem + ".public.snk"), key.PublicKeyBlob);

        bool sign = o.Sign && !o.DryRun;
        string? copy = sign ? AssemblySigner.Sign(path, key, o.Backup, info) : null;
        return Report(path, info, AssemblySigner.IsValid(path)) with
        {
            SnkPath = created && o.StoreOnly ? null : snk,
            Container = container,
            Scope = o.Scope == KeyScope.Machine ? "machine" : "user",
            SnkCreated = created,
            Registered = store.Installed,
            StoreLocation = store.Location,
            StoreNote = store.Note,
            Signed = sign,
            DryRun = o.DryRun,
            BackupPath = copy,
            NewToken = Convert.ToHexStringLower(key.PublicKeyToken)
        };
    }

    static AssemblyReport Probe(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException(Local.T("El archivo no existe.", "The file does not exist."), path);
        AssemblyReport info;
        try { info = AssemblyProbe.Probe(path); }
        catch (BadImageFormatException) { info = new AssemblyReport { Path = path, SimpleName = "" }; }
        return info.IsManaged ? info : throw new InvalidDataException(Local.T("No es un ensamblado de .NET.", "It is not a .NET assembly."));
    }

    static RunReport Report(string path, AssemblyReport info, bool valid) => new()
    {
        Assembly = path,
        SimpleName = info.SimpleName,
        Version = info.Version?.ToString(),
        TargetFramework = info.TargetFramework,
        PreviousToken = info.PublicKeyToken,
        WasSigned = info.StrongNameSigned,
        WasDelaySigned = info.DelayOrPublicSigned,
        SignatureValid = valid,
        Attributes = info.Attributes,
        Warnings = info.Warnings
    };
}