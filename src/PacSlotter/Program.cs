using PacSlotter;

Console.Title = "WWE 2K19 Pac Slotter";
var outDir = AppContext.BaseDirectory;

// Scripted: PacSlotter <pac> <slot> <attire> <ring|entrance>
if (args.Length == 4 && int.TryParse(args[1], out _))
{
    try
    {
        var id = Slotter.MakeId(int.Parse(args[1]), ParseInt(args[2]) ?? 0, ParseKind(args[3]) ?? (Kind)0);
        return Slot(args[0], id) ? 0 : 1;
    }
    catch (ArgumentException e)
    {
        Error(e.Message);
        Console.WriteLine("Usage: PacSlotter <file.pac> <slot 100-999> <attire 1-10> <ring|entrance>");
        return 1;
    }
}

// Interactive: files dropped on the exe, or none (then ask for one).
Console.WriteLine("WWE 2K19 Pac Slotter");
Console.WriteLine($"Converted files are saved in: {outDir}");
var files = args.Length > 0 ? args : [Ask("Drag a .pac file onto this window, then press Enter:", s => s.Trim().Trim('"'))];
var ok = true;
foreach (var file in files)
{
    if (file is null) { ok = false; break; }
    Console.WriteLine();
    Console.WriteLine($"Pac: {file}");
    var slot = Ask("Slot number (100-999):", s => ParseInt(s) is int n and >= 100 and <= 999 ? n : (int?)null);
    var attire = slot is null ? null : Ask("Attire number (1-10):", s => ParseInt(s) is int n and >= 1 and <= 10 ? n : (int?)null);
    var kind = attire is null ? null : Ask("Ring or Entrance attire? (R/E):", ParseKind);
    if (kind is null) { ok = false; break; }
    ok &= Slot(file, Slotter.MakeId(slot!.Value, attire!.Value, kind.Value));
}
Console.WriteLine();
Console.WriteLine("Press Enter to close.");
Console.ReadLine();
return ok ? 0 : 1;

bool Slot(string file, string id)
{
    try
    {
        var written = Slotter.WriteSlotted(file, outDir, id, path =>
            Ask($"{Path.GetFileName(path)} already exists. Overwrite it? (Y/N):", s => s.Trim().ToUpperInvariant() switch
            {
                "Y" or "YES" => true,
                "N" or "NO" => false,
                _ => (bool?)null,
            }) == true);
        if (written is null) { Console.WriteLine("Skipped, the existing file was kept."); return true; }
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"Done: {written}");
        Console.ResetColor();
        return true;
    }
    catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
    {
        Error(e.Message);
        return false;
    }
}

// Re-asks until parse returns a value; returns null if input ends (window closed / stdin redirected).
static T? Ask<T>(string prompt, Func<string, T?> parse)
{
    while (true)
    {
        Console.Write(prompt + " ");
        var line = Console.ReadLine();
        if (line is null) return default;
        if (parse(line) is { } v && !(v is string s && s.Length == 0)) return v;
        Error("That's not a valid answer, try again.");
    }
}

static int? ParseInt(string s) => int.TryParse(s.Trim(), out var n) ? n : null;

static Kind? ParseKind(string s) => s.Trim().ToUpperInvariant() switch
{
    "R" or "RING" => Kind.Ring,
    "E" or "ENTRANCE" => Kind.Entrance,
    _ => null,
};

static void Error(string msg)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine(msg);
    Console.ResetColor();
}
