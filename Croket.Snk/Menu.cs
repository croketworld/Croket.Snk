namespace Croket.Snk;

/// <summary>The menu that opens when there are no arguments.</summary>
internal static class Menu
{
    public static int Run()
    {
        while (true)
        {
            Console.WriteLine();
            Console.WriteLine("croket-snk");
            Console.WriteLine(Local.T("""
                  1  Ver un ensamblado y comprobar su firma
                  2  Simular la firma
                  3  Firmar
                  4  Ayuda
                  5  Idioma: español
                  6  Informar de un problema
                  0  Salir
                """, """
                  1  Show an assembly and check its signature
                  2  Simulate signing
                  3  Sign
                  4  Help
                  5  Language: English
                  6  Report a problem
                  0  Exit
                """));
            Console.Write(Local.T("Opción: ", "Option: "));
            switch (Console.ReadLine()?.TrimStart('\uFEFF').Trim())
            {
                case "1": Do(static path => StrongNamer.Inspect(path)); break;
                case "2": Do(static path => StrongNamer.Process(path, new SignOptions { Sign = true, Scope = KeyScope.User, DryRun = true, KeyPath = AskKey() })); break;
                case "3": Do(static path => StrongNamer.Process(path, new SignOptions { Sign = true, Scope = KeyScope.User, KeyPath = AskKey(), Password = OperatingSystem.IsWindows() ? null : Program.PasswordFromEnvironment ?? Program.AskPassword() })); break;
                case "4": Console.WriteLine(Program.HelpText); break;
                case "5": Local.TryUse(Local.IsSpanish ? "en" : "es"); break;
                case "6": Program.OpenSupport(); break;
                case "0" or null: return 0;
                default: Console.WriteLine(Local.T("Esa opción no está en el menú.", "That option is not in the menu.")); break;
            }
        }
    }

    static void Do(Func<string, RunReport> action)
    {
        string? path = Ask(Local.T("Ruta del ensamblado (vacía para volver): ", "Path of the assembly (empty to go back): "));
        if (path is null) return;
        try { Console.WriteLine(Program.Format(action(path))); }
        catch (Exception e) when (e is not OutOfMemoryException) { Console.WriteLine("Error: " + e.Message); }
    }

    static string? AskKey() => Ask(Local.T("Archivo de clave .snk (vacío para usar o crear el del ensamblado): ", ".snk key file (empty to use or create that of the assembly): "));

    static string? Ask(string question)
    {
        Console.Write(question);
        string? text = Console.ReadLine()?.Trim().Trim('"');
        return string.IsNullOrEmpty(text) ? null : text;
    }
}