using System.Globalization;

namespace Croket.Snk;

internal enum Command { Process, Verify, Help, Version, Menu, Support }

internal sealed class Options
{
    public List<string> Targets { get; } = [];
    public SignOptions Sign { get; } = new();
    public Command Command { get; private set; }
    public bool AskPassword { get; private set; }
    public bool Json { get; private set; }
    public bool Silent { get; private set; }
    public string? LogPath { get; private set; }

    public static Options Parse(string[] args)
    {
        // The language goes first, so that the errors use it too.
        int l = Array.IndexOf(args, "--lang");
        if (l >= 0 && !Local.TryUse(l + 1 < args.Length ? args[l + 1] : null))
            throw new ArgumentException(Local.T("--lang admite es o en", "--lang needs es or en"));

        var o = new Options();
        bool paths = false;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string Next() => ++i < args.Length ? args[i] : throw new ArgumentException(Local.T($"falta el valor de {a}", $"{a} needs a value"));
            if (paths || !a.StartsWith('-')) { o.Targets.Add(a); continue; }
            switch (a)
            {
                case "--": paths = true; break;
                case "-h" or "--help" or "-?": o.Command = Command.Help; return o;
                case "--version": o.Command = Command.Version; return o;
                case "--menu": o.Command = Command.Menu; return o;
                case "--support": o.Command = Command.Support; return o;
                case "--verify": o.Command = Command.Verify; break;
                case "--container": o.Sign.Container = Next(); break;
                case "--key": o.Sign.KeyPath = Next(); break;
                case "--bits":
                    if (!int.TryParse(Next(), NumberStyles.None, CultureInfo.InvariantCulture, out int bits) || bits is not (1024 or 2048 or 4096))
                        throw new ArgumentException(Local.T("--bits admite 1024, 2048 o 4096", "--bits needs 1024, 2048 or 4096"));
                    o.Sign.Bits = bits; break;
                case "--scope":
                    o.Sign.Scope = Next().ToUpperInvariant() switch
                    {
                        "MACHINE" => KeyScope.Machine,
                        "USER" => KeyScope.User,
                        _ => throw new ArgumentException(Local.T("--scope admite user o machine", "--scope needs user or machine"))
                    };
                    break;
                case "--sign": o.Sign.Sign = true; break;
                case "--force-key": o.Sign.ForceKey = true; break;
                case "--force-register": o.Sign.ForceRegister = true; break;
                case "--force-rekey": o.Sign.ForceRekey = true; break;
                case "--public-key-only": o.Sign.PublicOnly = true; break;
                case "--store-only": o.Sign.StoreOnly = true; break;
                case "--ask-password": o.AskPassword = true; break;
                case "--no-backup": o.Sign.Backup = false; break;
                case "--dry-run": o.Sign.DryRun = true; break;
                case "--json": o.Json = true; break;
                case "--silent": o.Silent = true; break;
                case "--log": o.LogPath = Next(); break;
                case "--lang": Next(); break;
                default: throw new ArgumentException(Local.T($"opción desconocida: {a}", $"unknown option: {a}"));
            }
        }
        return o.Targets.Count > 0 ? o : throw new ArgumentException(Local.T("falta la ruta del ensamblado", "the path of the assembly is missing"));
    }
}