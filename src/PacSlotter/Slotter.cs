using System.Buffers.Binary;

namespace PacSlotter;

public enum Kind { Ring = 2, Entrance = 4 }

public sealed record PacInfo(string Format, string? CurrentId);

/// <summary>Re-slots a WWE 2K19 character pac (chXXXXX.pac) the same way CCT 2019 does.</summary>
public static class Slotter
{
    const int IdOffset = 0x80F;        // last 5 chars of the 8-digit name in the first EMD entry
    const int IdStride = 0x10;
    const int HspcSizeOffset = 4100;   // big-endian count of 256-byte blocks
    const int HspcDataOffset = 6144;
    const int TemplateSize = 16384;

    /// <summary>slot 100-999 + (attire 1-10 as 0-9) + kind digit, e.g. 792/1/Ring = "79202".</summary>
    public static string MakeId(int slot, int attire, Kind kind)
    {
        if (slot is < 100 or > 999) throw new ArgumentOutOfRangeException(null, "Slot must be 100-999.");
        if (attire is < 1 or > 10) throw new ArgumentOutOfRangeException(null, "Attire must be 1-10.");
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(null, "Kind must be Ring or Entrance.");
        return $"{slot}{attire - 1}{(int)kind}";
    }

    /// <summary>Inverse of <see cref="MakeId"/>; null when the ID doesn't map to slot/attire/kind.</summary>
    public static (int Slot, int Attire, Kind Kind)? ParseId(string? id)
    {
        if (id is not { Length: 5 } || !id.All(char.IsAsciiDigit)) return null;
        var slot = int.Parse(id[..3]);
        var kind = (Kind)(id[4] - '0');
        if (slot < 100 || !Enum.IsDefined(kind)) return null;
        return (slot, id[3] - '0' + 1, kind);
    }

    /// <summary>Checks a pac the same way <see cref="Convert"/> will and reads its current ID (null for HSPC or an unreadable ID).</summary>
    public static PacInfo Inspect(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Pac file not found.", path);
        using var s = File.OpenRead(path);
        if (ReadHeader(s).Format == "HSPC") return new PacInfo("HSPC", null); // its ID comes from the built-in template
        RequireId(s);
        var id = ReadAt(s, IdOffset, 5, "");
        return new PacInfo("EPK8", id.All(b => char.IsAsciiDigit((char)b)) ? System.Text.Encoding.ASCII.GetString(id) : null);
    }

    /// <summary>Writes the re-slotted pac to <paramref name="output"/> (seekable, read/write).</summary>
    public static void Convert(Stream input, Stream output, string id)
    {
        if (id.Length != 5 || !id.All(char.IsAsciiDigit)) throw new ArgumentException("ID must be 5 digits.", nameof(id));

        var header = ReadHeader(input);
        if (header.Format == "EPK8")
        {
            input.Position = 0;
            input.CopyTo(output);
        }
        else
        {
            output.Write(Template());
            input.Position = HspcDataOffset;
            CopyExactly(input, output, header.HspcDataLength);
            WriteAt(output, 8, header.HspcSize!);
            WriteAt(output, 2072, header.HspcSize!);
        }

        var digits = System.Text.Encoding.ASCII.GetBytes(id);
        var pos = (long)IdOffset;
        RequireId(output);
        while (IsIdAt(output, pos))
        {
            WriteAt(output, pos, digits);
            pos += IdStride;
        }
        output.Flush();
    }

    /// <summary>
    /// Writes ch{id}.pac into <paramref name="outDir"/>. Returns its path, or null when it already
    /// exists and <paramref name="confirmOverwrite"/> says no. Never leaves a partial file.
    /// </summary>
    public static string? WriteSlotted(string inputPath, string outDir, string id, Func<string, bool> confirmOverwrite)
    {
        if (!File.Exists(inputPath)) throw new FileNotFoundException("Input pac not found.", inputPath);
        var outPath = Path.GetFullPath(Path.Combine(outDir, $"ch{id}.pac"));
        if (string.Equals(outPath, Path.GetFullPath(inputPath), StringComparison.OrdinalIgnoreCase))
            throw new IOException($"The output would overwrite the input file itself ({outPath}). Move the input pac somewhere else first.");
        var tmp = outPath + ".tmp";
        try
        {
            // convert first, so a bad input errors out before anyone is asked about overwriting
            using (var input = File.OpenRead(inputPath))
            using (var output = new FileStream(tmp, FileMode.Create, FileAccess.ReadWrite))
                Convert(input, output, id);
            if (File.Exists(outPath) && !confirmOverwrite(outPath)) return null;
            File.Move(tmp, outPath, overwrite: true);
            return outPath;
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    // CCT's templates/character_template.pac: 16 KB of zeros plus these header bytes.
    static byte[] Template()
    {
        var t = new byte[TemplateSize];
        "EPK8"u8.CopyTo(t);
        t[0x04] = 0x1C; t[0x09] = 0xE0; t[0x0A] = 0x11; t[0x0B] = 0x02; t[0x0C] = 0x07;
        "EMD "u8.CopyTo(t.AsSpan(0x800));
        t[0x804] = 0x04; t[0x806] = 0x01;
        "00000000"u8.CopyTo(t.AsSpan(0x80C));
        t[0x818] = 0xD9; t[0x819] = 0x11; t[0x81A] = 0x02;
        return t;
    }

    readonly record struct Header(string Format, byte[]? HspcSize, long HspcDataLength);

    static Header ReadHeader(Stream input)
    {
        var magic = ReadAt(input, 0, 4, "Not a pac file: it is smaller than 4 bytes.");
        switch (System.Text.Encoding.ASCII.GetString(magic))
        {
            case "EPK8":
                return new Header("EPK8", null, 0);
            case "HSPC":
                var size = ReadAt(input, HspcSizeOffset, 4, "HSPC pac is truncated (no size field).");
                var dataLen = (long)BinaryPrimitives.ReadUInt32BigEndian(size) * 256;
                if (input.Length < HspcDataOffset + dataLen) throw new InvalidDataException("HSPC pac is truncated (data shorter than its size field).");
                return new Header("HSPC", size, dataLen);
            default:
                throw new InvalidDataException("Not a WWE 2K19 character pac (expected EPK8 or HSPC header).");
        }
    }

    static void RequireId(Stream s)
    {
        if (!IsIdAt(s, IdOffset)) throw new InvalidDataException($"No character ID found at 0x{IdOffset:X}; this does not look like a character (ch) pac.");
    }

    // CCT treats any byte 0x30-0x3F as "an ID starts here".
    static bool IsIdAt(Stream s, long pos)
    {
        if (pos + 5 > s.Length) return false;
        s.Position = pos;
        return (s.ReadByte() & 0xF0) == 0x30;
    }

    static byte[] ReadAt(Stream s, long pos, int len, string error)
    {
        if (pos + len > s.Length) throw new InvalidDataException(error);
        var b = new byte[len];
        s.Position = pos;
        s.ReadExactly(b);
        return b;
    }

    static void WriteAt(Stream s, long pos, byte[] data)
    {
        s.Position = pos;
        s.Write(data);
    }

    static void CopyExactly(Stream from, Stream to, long count)
    {
        var buf = new byte[81920];
        while (count > 0)
        {
            var n = from.Read(buf, 0, (int)Math.Min(buf.Length, count));
            if (n == 0) throw new InvalidDataException("Unexpected end of file.");
            to.Write(buf, 0, n);
            count -= n;
        }
    }
}
