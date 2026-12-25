using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Croket.Snk;

/// <summary>Writes and checks the strong name signature of an assembly.</summary>
public static class AssemblySigner
{
    /// <summary>Signs the assembly. The original only changes when the new file is complete and its signature is valid.</summary>
    /// <returns>The copy of the original, or null.</returns>
    public static string? Sign(string path, StrongNameKey key, bool backup, AssemblyReport info)
    {
        if (!info.IsPureIL)
            throw new InvalidDataException(Local.T("El ensamblado tiene código nativo (mixto o ReadyToRun) y al reescribirlo se perdería.", "The assembly has native code (mixed or ReadyToRun), which would be lost."));

        // The PDB takes the name of the assembly, so the new files are written in a folder of their own.
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(path)!, $".croket-snk-{Guid.NewGuid():N}")).FullName;
        string signed = Path.Combine(folder, Path.GetFileName(path));
        try
        {
            bool symbols = info.HasEmbeddedPdb || info.ExternalPdbPath is not null;
            try { Write(path, signed, key, symbols, info.HasEmbeddedPdb); }
            catch (Exception e) when (symbols && e is BadImageFormatException or InvalidOperationException or SymbolsNotMatchingException or SymbolsNotFoundException)
            {
                info.Warnings.Add(Local.T("No se han podido conservar los símbolos de depuración (PDB).", "The debugging symbols (PDB) could not be kept."));
                symbols = false;
                Write(path, signed, key, false, false);
            }

            if (!IsValid(signed))
                throw new CryptographicException(Local.T("La firma nueva no es válida. El original no ha cambiado.", "The new signature is not valid. The original has not changed."));

            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(signed, File.GetUnixFileMode(path));
            string? copy = null;
            if (backup) File.Copy(path, copy = FreeName(path + ".bak"));
            if (symbols && info.ExternalPdbPath is { } pdb && File.Exists(Path.ChangeExtension(signed, ".pdb")))
            {
                if (backup) File.Copy(pdb, FreeName(pdb + ".bak"));
                File.Move(Path.ChangeExtension(signed, ".pdb"), pdb, overwrite: true);
            }
            File.Move(signed, path, overwrite: true);
            return copy;
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    static void Write(string source, string target, StrongNameKey key, bool symbols, bool embedded)
    {
        var read = new ReaderParameters { InMemory = true, ReadSymbols = symbols };
        if (symbols) read.SymbolReaderProvider = embedded ? new EmbeddedPortablePdbReaderProvider() : new PortablePdbReaderProvider();
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(source));
        read.AssemblyResolver = resolver;
        using var assembly = AssemblyDefinition.ReadAssembly(source, read);

        // An inherited enhanced strong name would make the new signature invalid.
        foreach (var a in assembly.CustomAttributes.Where(a => a.AttributeType.FullName == "System.Reflection.AssemblySignatureKeyAttribute").ToArray())
            assembly.CustomAttributes.Remove(a);

        assembly.Name.PublicKey = key.PublicKeyBlob;
        assembly.Name.HasPublicKey = true;
        var write = new WriterParameters { StrongNameKeyBlob = key.PrivateBlob, WriteSymbols = symbols };
        if (symbols) write.SymbolWriterProvider = embedded ? new EmbeddedPortablePdbWriterProvider() : new PortablePdbWriterProvider();
        assembly.Write(target, write);
    }

    /// <summary>Checks that the content of the assembly is the one that was signed.</summary>
    public static bool IsValid(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        using var pe = new PEReader(new MemoryStream(file));
        var headers = pe.PEHeaders;
        if (headers.CorHeader is not { } cor || headers.PEHeader is not { } optional || cor.StrongNameSignatureDirectory.Size == 0) return false;
        var metadata = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);
        byte[] publicKey = metadata.GetBlobBytes(metadata.GetAssemblyDefinition().PublicKey);
        if (publicKey.Length <= 32 || !headers.TryGetDirectoryOffset(cor.StrongNameSignatureDirectory, out int start)) return false;
        int length = cor.StrongNameSignatureDirectory.Size;
        byte[] signature = file[start..(start + length)];
        if (signature.All(static b => b == 0)) return false;
        Array.Reverse(signature);

        // The checksum and the certificate can change after signing, so they count as zeros.
        Array.Clear(file, headers.PEHeaderStartOffset + 64, 4);
        Array.Clear(file, headers.PEHeaderStartOffset + (optional.Magic == PEMagic.PE32Plus ? 112 : 96) + 32, 8);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(file, 0, headers.PEHeaderStartOffset + headers.CoffHeader.SizeOfOptionalHeader + (headers.SectionHeaders.Length * 40));
        foreach (var section in headers.SectionHeaders)
        {
            int first = section.PointerToRawData, last = first + section.SizeOfRawData;
            if (start >= first && start < last)
            {
                hash.AppendData(file, first, start - first);
                first = start + length;
            }
            hash.AppendData(file, first, last - first);
        }

        using var rsa = new RSACryptoServiceProvider();
        rsa.ImportCspBlob(publicKey[12..]);
        return rsa.VerifyHash(hash.GetHashAndReset(), signature, HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1);
    }

    /// <summary>Gets a name that no file uses.</summary>
    public static string FreeName(string path)
    {
        string free = path;
        for (int i = 1; File.Exists(free); i++) free = path + i;
        return free;
    }
}