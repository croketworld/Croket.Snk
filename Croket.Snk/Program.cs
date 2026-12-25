using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Croket.Snk;

internal static class Program
{
    public const string SupportUrl = "https://github.com/croketworld/Croket.Snk/issues/new";
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length == 0 && !Console.IsInputRedirected) return Menu.Run();

        Options o;
        try { o = Options.Parse(args); }
        catch (ArgumentException e)
        {
            Console.Error.WriteLine("Error: " + e.Message + "\n");
            Console.Error.WriteLine(HelpText);
            return 2;
        }

        switch (o.Command)
        {
            case Command.Help: Console.WriteLine(HelpText); return 0;
            case Command.Version: Console.WriteLine("croket-snk " + typeof(Program).Assembly.GetName().Version!.ToString(3)); return 0;
            case Command.Menu: return Menu.Run();
            case Command.Support: OpenSupport(); return 0;
            default: return Run(o);
        }
    }

    static int Run(Options o)
    {
        o.Sign.Password = o.AskPassword ? AskPassword() : PasswordFromEnvironment;
        var reports = new List<RunReport>();
        var log = new StringBuilder();
        int code = 0;
        foreach (string target in o.Targets)
        {
            try
            {
                var r = o.Command == Command.Verify ? StrongNamer.Inspect(target) : StrongNamer.Process(target, o.Sign);
                reports.Add(r);
                log.AppendLine(Format(r));
                if (!o.Json && !o.Silent) Console.WriteLine(Format(r));
                if (o.Command == Command.Verify && !r.SignatureValid) code = 1;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                string error = $"[ERROR] {target}: {e.Message}";
                log.AppendLine(error);
                Console.Error.WriteLine(error);
                code = 1;
            }
        }
        if (o.Json) Console.WriteLine(JsonSerializer.Serialize(reports, Json));
        if (o.LogPath is null) return code;
        try { File.AppendAllText(o.LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}{Environment.NewLine}{log}"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine(Local.T($"No se puede escribir el registro: {e.Message}", $"The log cannot be written: {e.Message}"));
            return 1;
        }
        return code;
    }

    public static string? PasswordFromEnvironment => Environment.GetEnvironmentVariable("CROKET_SNK_PASSWORD") is { Length: > 0 } p ? p : null;

    /// <summary>Asks for the password of the stored key without showing it.</summary>
    public static string? AskPassword()
    {
        Console.Error.Write(Local.T("Contraseña de la clave guardada (vacía para no guardarla): ", "Password of the stored key (empty not to store it): "));
        string? text;
        if (Console.IsInputRedirected) text = Console.ReadLine()?.TrimStart('\uFEFF'); // Windows PowerShell adds it.
        else
        {
            var typed = new StringBuilder();
            while (Console.ReadKey(true) is { Key: not ConsoleKey.Enter } k)
            {
                if (k.Key != ConsoleKey.Backspace) { if (k.KeyChar != 0) typed.Append(k.KeyChar); }
                else if (typed.Length > 0) typed.Length--;
            }
            text = typed.ToString();
        }
        Console.Error.WriteLine();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>The report as text, in the current language.</summary>
    public static string Format(RunReport r)
    {
        var s = new StringBuilder().AppendLine($"── {r.SimpleName} {r.Version}  {r.TargetFramework}");
        void Line(string spanish, string english, string? value) => s.AppendLine($"   {Local.T(spanish, english),-12}: {value}");
        string state = r.WasSigned ? Local.T("firmado", "signed") : r.WasDelaySigned ? Local.T("con clave, pero sin firmar", "with a key, but not signed") : Local.T("sin firma", "not signed");
        Line("estado", "state", r.PreviousToken is null ? state : $"{state}, token {r.PreviousToken}");
        if (r.Container is null)
        {
            foreach (var a in r.Attributes ?? new Dictionary<string, string?>()) Line("atributo", "attribute", a.Value is null ? a.Key : $"{a.Key} = {a.Value}");
        }
        else
        {
            string made = r.DryRun ? Local.T("se crearía", "would be created") : Local.T("creada", "created");
            Line("clave", "key", $"{r.SnkPath ?? Local.T("solo en el almacén", "only in the store")} ({(r.SnkCreated ? made : Local.T("ya existía", "already existed"))})");
            Line("contenedor", "container", $"{r.Container} [{r.Scope}] {(r.Registered ? Local.T("guardada", "stored") : "")} {r.StoreNote}".TrimEnd());
            Line("firma", "signature", $"{(r.Signed ? Local.T("aplicada", "applied") : Local.T("no aplicada", "not applied"))}, token {r.NewToken}");
            if (r.BackupPath is not null) Line("copia", "copy", r.BackupPath);
        }
        if (r.WasSigned || r.Signed || r.Container is null)
            Line("válida", "valid", r.SignatureValid ? Local.T("sí", "yes") : "no");
        foreach (string w in r.Warnings) Line("aviso", "warning", w);
        return s.ToString();
    }

    public static void OpenSupport()
    {
        Console.WriteLine(SupportUrl);
        try { using var p = Process.Start(new ProcessStartInfo(SupportUrl) { UseShellExecute = true }); }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or PlatformNotSupportedException) { /* The address is on the screen. */ }
    }

    public static string HelpText => Local.T("""
        croket-snk <ensamblado> [más ensamblados] [opciones]

        Firma ensamblados de .NET (.dll y .exe) con un nombre seguro.

          --verify                Muestra el ensamblado y comprueba su firma, sin escribir nada
          --sign                  Firma el ensamblado y deja una copia .bak del original
          --key <ruta.snk>        Archivo de clave; si no lo indicas, junto al ensamblado y con su nombre
          --container <nombre>    Nombre con el que se guarda la clave; si no lo indicas, el del ensamblado
          --scope <machine|user>  Guardarla para todo el equipo, como administrador (predeterminado), o para ti
          --bits <1024|2048|4096> Tamaño de una clave nueva (predeterminado: 2048)
          --force-key             Crea una clave nueva aunque ya haya un archivo
          --force-register        Reemplaza la clave guardada aunque sea otra
          --force-rekey           Cambia la firma de un ensamblado que ya tiene otra
          --public-key-only       Guarda también la clave pública en <nombre>.public.snk
          --store-only            Guarda la clave nueva solo en el almacén, sin archivo .snk
          --ask-password          Pide la contraseña que cifra la clave guardada en Linux y macOS;
                                  también sirve la variable CROKET_SNK_PASSWORD
          --no-backup             No deja la copia .bak
          --dry-run               Muestra lo que haría, sin escribir nada
          --json                  Muestra el resultado en JSON
          --silent                Solo muestra los errores
          --log <archivo>         Añade a un archivo los resultados y los errores
          --lang <es|en>          Idioma
          --menu, --support, --version, --help

        Sin --sign ni --verify crea y guarda la clave, pero no cambia el ensamblado.
        """, """
        croket-snk <assembly> [more assemblies] [options]

        Signs .NET assemblies (.dll and .exe) with a strong name.

          --verify                Shows the assembly and checks its signature, without writing anything
          --sign                  Signs the assembly and keeps a .bak copy of the original
          --key <path.snk>        Key file; by default, next to the assembly and with its name
          --container <name>      Name used to store the key; by default, that of the assembly
          --scope <machine|user>  Stores it for the whole computer, as administrator (default), or for you
          --bits <1024|2048|4096> Size of a new key (default: 2048)
          --force-key             Creates a new key even if there is a file
          --force-register        Replaces the stored key even if it is another one
          --force-rekey           Changes the signature of an assembly that already has another one
          --public-key-only       Also saves the public key in <name>.public.snk
          --store-only            Keeps a new key only in the store, without a .snk file
          --ask-password          Asks for the password that encrypts the stored key on Linux and macOS;
                                  the CROKET_SNK_PASSWORD variable works too
          --no-backup             Does not keep the .bak copy
          --dry-run               Shows what it would do, without writing anything
          --json                  Shows the result as JSON
          --silent                Only shows errors
          --log <file>            Adds the results and the errors to a file
          --lang <es|en>          Language
          --menu, --support, --version, --help

        Without --sign or --verify it creates and stores the key, but does not change the assembly.
        """);
}