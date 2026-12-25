using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace Croket.Snk;

public enum KeyScope { Machine, User }

public sealed record StoreResult(bool Existed, bool Installed, string Location, string Note);

public static class KeyStore
{
    /// <summary>Stores the key. Windows protects its own store; elsewhere the key is only stored encrypted, so it needs a password.</summary>
    public static StoreResult Ensure(string container, StrongNameKey key, KeyScope scope, bool force, bool dry, string? password = null)
        => OperatingSystem.IsWindows() ? Win.Ensure(container, key, scope, force, dry)
                                       : Nix.Ensure(container, key, scope, force, dry, password);

    public static StrongNameKey? TryExport(string container, KeyScope scope, string? password = null)
        => OperatingSystem.IsWindows() ? Win.TryExport(container, scope) : Nix.TryExport(container, scope, password);

    static void RejectDifferentKey(bool exists, bool same, bool force, string container)
    {
        if (exists && !same && !force)
            throw new InvalidOperationException(Local.T($"El contenedor '{container}' ya guarda otra clave. Usa --container para elegir otro nombre o --force-register para reemplazarla.", $"The container '{container}' already has another key. Use --container to choose another name or --force-register to replace it."));
    }

    [SupportedOSPlatform("windows")]
    static class Win
    {
        const string Provider = "Microsoft Strong Cryptographic Provider"; // the one that sn.exe uses

        static CspParameters Csp(string c, KeyScope s, bool existing) => new(1, Provider, c)
        {
            KeyNumber = (int)System.Security.Cryptography.KeyNumber.Signature,
            Flags = (s == KeyScope.Machine ? CspProviderFlags.UseMachineKeyStore : CspProviderFlags.NoFlags)
                  | (existing ? CspProviderFlags.UseExistingKey : CspProviderFlags.NoFlags)
        };

        static byte[]? Read(string c, KeyScope s)
        {
            try { using var rsa = new RSACryptoServiceProvider(Csp(c, s, true)); return rsa.ExportCspBlob(false); }
            catch (CryptographicException) { return null; }
        }

        public static StrongNameKey? TryExport(string c, KeyScope s)
        {
            try
            {
                using var rsa = new RSACryptoServiceProvider(Csp(c, s, true));
                return StrongNameKey.Parse(rsa.ExportCspBlob(true));
            }
            catch (CryptographicException) { return null; }
        }

        public static StoreResult Ensure(string c, StrongNameKey key, KeyScope s, bool force, bool dry)
        {
            if (!key.HasPrivate) throw new InvalidOperationException(Local.T("El archivo solo tiene la clave pública.", "The file only has the public key."));
            var current = Read(c, s);
            string loc = $"{(s == KeyScope.Machine ? "%ProgramData%\\Microsoft\\Crypto\\RSA\\MachineKeys" : "%APPDATA%\\Microsoft\\Crypto\\RSA")} :: {c}";
            bool same = current is not null && key.MatchesCspPublic(current);
            RejectDifferentKey(current is not null, same, force, c);
            if (same && !force)
                return new(true, false, loc, Local.T("ya estaba guardada", "it was already stored"));
            if (dry) return new(current is not null, false, loc, Local.T("simulación", "simulation"));

            try
            {
                using var rsa = new RSACryptoServiceProvider(Csp(c, s, false));
                rsa.PersistKeyInCsp = true;
                rsa.ImportCspBlob(key.PrivateBlob);
            }
            catch (CryptographicException e) when (s == KeyScope.Machine)
            {
                throw new UnauthorizedAccessException(Local.T("No se ha podido guardar para todo el equipo. Abre la consola como administrador o usa --scope user.", "It could not be stored for the whole computer. Open the console as administrator or use --scope user.") + " " + e.Message);
            }
            return new(current is not null, true, loc, current is null ? "" : Local.T("reemplaza a la anterior", "replaces the previous one"));
        }
    }

    [UnsupportedOSPlatform("windows")]
    static class Nix
    {
        static string Dir(KeyScope s) => s == KeyScope.Machine
            ? "/etc/croket-snk/keys"
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "croket-snk", "keys");

        static string FileFor(string c, KeyScope s)
        {
            foreach (var ch in Path.GetInvalidFileNameChars()) c = c.Replace(ch, '_');
            return Path.Combine(Dir(s), c + ".p8");
        }

        // The first versions stored the key without encryption.
        static string OldFileFor(string file) => Path.ChangeExtension(file, ".snk");

        public static StrongNameKey? TryExport(string c, KeyScope s, string? password)
        {
            string f = FileFor(c, s), old = OldFileFor(f);
            if (File.Exists(f))
                return StrongNameKey.LoadEncrypted(f, password ?? throw new InvalidOperationException(Local.T($"La clave '{c}' está guardada con contraseña. Indícala con --ask-password o en CROKET_SNK_PASSWORD.", $"The key '{c}' is stored with a password. Give it with --ask-password or in CROKET_SNK_PASSWORD.")));
            return File.Exists(old) ? StrongNameKey.Load(old) : null;
        }

        public static StoreResult Ensure(string c, StrongNameKey key, KeyScope s, bool force, bool dry, string? password)
        {
            string f = FileFor(c, s), old = OldFileFor(f);
            bool plain = File.Exists(old), exists = File.Exists(f) || plain;
            if (password is null)
                return new(exists, false, f, plain
                    ? Local.T($"hay una clave sin cifrar en {old}; indica una contraseña para cifrarla", $"there is a key without encryption in {old}; give a password to encrypt it")
                    : Local.T("no guardada: hace falta una contraseña (--ask-password)", "not stored: a password is needed (--ask-password)"));

            bool same = exists && TryExport(c, s, password)!.PublicKeyBlob.SequenceEqual(key.PublicKeyBlob);
            RejectDifferentKey(exists, same, force, c);
            if (same && !plain && !force)
                return new(true, false, f, Local.T("ya estaba guardada", "it was already stored"));
            if (dry) return new(exists, false, f, Local.T("simulación", "simulation"));
            try { Directory.CreateDirectory(Dir(s)); }
            catch (UnauthorizedAccessException) when (s == KeyScope.Machine)
            { throw new UnauthorizedAccessException(Local.T($"No tienes permiso para escribir en {Dir(s)}. Usa sudo o --scope user.", $"You cannot write to {Dir(s)}. Use sudo or --scope user.")); }
            string? copy = key.SaveEncrypted(f, password);
            if (plain && same && StrongNameKey.LoadEncrypted(f, password).PublicKeyBlob.SequenceEqual(key.PublicKeyBlob))
                File.Delete(old);
            return new(exists, true, f, Local.T("cifrada", "encrypted") + (copy is null ? "" : Local.T($"; la anterior queda en {copy}", $"; the previous one is in {copy}")));
        }
    }
}