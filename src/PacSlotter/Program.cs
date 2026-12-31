using System.Runtime.InteropServices;
using Avalonia;

namespace PacSlotter;

static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Scripted: PacSlotter <pac> <slot> <attire> <ring|entrance>  (no window, exit code 0/1)
        if (args.Length == 4 && int.TryParse(args[1], out _))
            return RunScripted(args);

        // Window; files dropped onto the exe arrive as args and are queued.
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();

    static int RunScripted(string[] args)
    {
        if (OperatingSystem.IsWindows()) AttachConsole(-1); // WinExe has no console of its own; write to the caller's
        var kind = args[3].Trim().ToUpperInvariant() switch
        {
            "R" or "RING" => Kind.Ring,
            "E" or "ENTRANCE" => Kind.Entrance,
            _ => (Kind)0,
        };
        try
        {
            var id = Slotter.MakeId(int.Parse(args[1]), int.TryParse(args[2], out var a) ? a : 0, kind);
            // shortcut: scripted runs never overwrite an existing output; use the window to replace files
            var written = Slotter.WriteSlotted(args[0], AppContext.BaseDirectory, id, _ => false);
            Console.WriteLine(written is null ? $"Skipped: ch{id}.pac already exists." : $"Done: {written}");
            return written is null ? 2 : 0;
        }
        catch (Exception e) when (e is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e is FileNotFoundException ? $"File not found: {args[0]}" : e.Message);
            Console.Error.WriteLine("Usage: PacSlotter <file.pac> <slot 100-999> <attire 1-10> <ring|entrance>");
            return 1;
        }
    }

    [DllImport("kernel32.dll")]
    static extern bool AttachConsole(int processId);
}
