using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

namespace Croket.Snk;

public sealed class AssemblyReport
{
    public required string Path { get; init; }
    public required string SimpleName { get; init; }
    public Version? Version { get; init; }
    public bool IsManaged { get; init; }
    public bool HasPublicKey { get; init; }
    public bool StrongNameSigned { get; init; }
    public bool DelayOrPublicSigned => HasPublicKey && !StrongNameSigned;
    public byte[] PublicKey { get; init; } = [];
    public string? PublicKeyToken { get; init; }
    public bool HasEmbeddedPdb { get; init; }
    public string? ExternalPdbPath { get; init; }
    /// <summary>The file only has IL, without native code (mixed or ReadyToRun).</summary>
    public bool IsPureIL { get; init; }
    public List<string> Warnings { get; } = [];
    public Dictionary<string, string?> Attributes { get; } = new(StringComparer.Ordinal);
    public string? KeyContainer => Attributes.GetValueOrDefault("AssemblyKeyNameAttribute")?.Trim('"') is { Length: > 0 } name ? name : null;
    public string? TargetFramework => Attributes.GetValueOrDefault("TargetFrameworkAttribute")?.Split('"') is [_, var name, ..] ? name : null;
}

public static class AssemblyProbe
{
    public static AssemblyReport Probe(string path)
    {
        using var fs = File.OpenRead(path);
        using var pe = new PEReader(fs);
        if (!pe.HasMetadata || pe.PEHeaders.CorHeader is null)
            return new AssemblyReport { Path = path, SimpleName = System.IO.Path.GetFileNameWithoutExtension(path), IsManaged = false };

        var md = pe.GetMetadataReader();
        if (!md.IsAssembly) throw new InvalidDataException(Local.T("Es un módulo de .NET, no un ensamblado.", "It is a .NET module, not an assembly."));
        var def = md.GetAssemblyDefinition();
        var pk = md.GetBlobBytes(def.PublicKey);
        var cor = pe.PEHeaders.CorHeader;

        // Only a PDB next to the assembly can be read and written again with it.
        string pdb = System.IO.Path.ChangeExtension(path, ".pdb");
        bool codeView = false, embedded = false;
        foreach (var e in pe.ReadDebugDirectory())
        {
            if (e.Type == DebugDirectoryEntryType.EmbeddedPortablePdb) embedded = true;
            if (e.Type == DebugDirectoryEntryType.CodeView)
                codeView = true;
        }

        var r = new AssemblyReport
        {
            Path = path,
            SimpleName = md.GetString(def.Name),
            Version = def.Version,
            IsManaged = true,
            HasPublicKey = pk.Length > 0,
            PublicKey = pk,
            PublicKeyToken = pk.Length > 0 ? Convert.ToHexStringLower(StrongNameKey.TokenOf(pk)) : null,
            StrongNameSigned = cor.Flags.HasFlag(CorFlags.StrongNameSigned),
            HasEmbeddedPdb = embedded,
            IsPureIL = cor.Flags.HasFlag(CorFlags.ILOnly) && cor.ManagedNativeHeaderDirectory.Size == 0,
            ExternalPdbPath = codeView && File.Exists(pdb) ? pdb : null
        };

        ReadAttributesViaReflection(path, md, def, r);
        return r;
    }

    static void ReadAttributesViaReflection(string path, MetadataReader md, AssemblyDefinition def, AssemblyReport r)
    {
        // The core assembly depends on the target of the file.
        bool netcore = md.AssemblyReferences
            .Select(h => md.GetString(md.GetAssemblyReference(h).Name))
            .Any(n => n is "System.Runtime" or "System.Private.CoreLib");
        string core = netcore ? "System.Runtime" : "mscorlib";

        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.GetFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll"))
            files[System.IO.Path.GetFileNameWithoutExtension(f)] = f;
        foreach (var f in Directory.GetFiles(System.IO.Path.GetDirectoryName(path)!, "*.dll"))
            files[System.IO.Path.GetFileNameWithoutExtension(f)] = f;   // local files win
        files[System.IO.Path.GetFileNameWithoutExtension(path)] = path;

        try
        {
            using var mlc = new MetadataLoadContext(new PathAssemblyResolver(files.Values), core);
            var asm = mlc.LoadFromAssemblyPath(path);          // does not run its code
            foreach (var a in asm.GetCustomAttributesData())
            {
                string name = a.AttributeType.Name;
                var parts = new List<string>();
                foreach (var ca in a.ConstructorArguments) parts.Add(Fmt(ca.Value));
                foreach (var na in a.NamedArguments) parts.Add($"{na.MemberName}={Fmt(na.TypedValue.Value)}");
                r.Attributes[name] = string.Join(", ", parts);
            }
            return;
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or InvalidOperationException)
        {
            r.Warnings.Add(Local.T("Faltan dependencias junto al ensamblado, así que solo se ven los nombres de sus atributos.", "Some dependencies are not next to the assembly, so only the names of its attributes can be read.") + $" ({ex.GetType().Name})");
        }

        foreach (var h in def.GetCustomAttributes())
            r.Attributes.TryAdd(AttrTypeName(md, md.GetCustomAttribute(h)), null);
    }

    static string Fmt(object? v) => v switch
    {
        null => "null",
        string s => $"\"{s}\"",
        Type t => t.FullName ?? t.Name,
        Array a => "[" + string.Join(",", a.Cast<object?>().Select(Fmt)) + "]",
        _ => v.ToString() ?? ""
    };

    static string AttrTypeName(MetadataReader md, CustomAttribute a) => a.Constructor.Kind switch
    {
        HandleKind.MemberReference => ParentName(md, md.GetMemberReference((MemberReferenceHandle)a.Constructor).Parent),
        HandleKind.MethodDefinition => TypeDefName(md, md.GetMethodDefinition((MethodDefinitionHandle)a.Constructor).GetDeclaringType()),
        _ => "?"
    };

    static string ParentName(MetadataReader md, EntityHandle h) => h.Kind switch
    {
        HandleKind.TypeReference => Full(md, md.GetTypeReference((TypeReferenceHandle)h)),
        HandleKind.TypeDefinition => TypeDefName(md, (TypeDefinitionHandle)h),
        _ => "?"
    };

    static string Full(MetadataReader md, TypeReference tr)
    {
        return md.GetString(tr.Name);
    }
    static string TypeDefName(MetadataReader md, TypeDefinitionHandle h)
    {
        return md.GetString(md.GetTypeDefinition(h).Name);
    }
}