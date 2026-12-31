using System.Buffers.Binary;
using System.Text;

namespace PacSlotter.Tests;

public class SlotterTests
{
    static readonly string Demo = Path.Combine(AppContext.BaseDirectory, "ch79202_demo.pac");
    static byte[] DemoBytes() => File.ReadAllBytes(Demo);

    static byte[] Run(byte[] input, string id)
    {
        using var output = new MemoryStream();
        Slotter.Convert(new MemoryStream(input), output, id);
        return output.ToArray();
    }

    static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "pacslotter tëst " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    // ---- ID ----

    [Theory]
    [InlineData(792, 1, Kind.Ring, "79202")]
    [InlineData(500, 10, Kind.Entrance, "50094")]
    [InlineData(100, 1, Kind.Ring, "10002")]
    [InlineData(999, 10, Kind.Entrance, "99994")]
    public void MakeId_concatenates_slot_attire_kind(int slot, int attire, Kind kind, string id) =>
        Assert.Equal(id, Slotter.MakeId(slot, attire, kind));

    [Theory]
    [InlineData(99, 1)]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(1000, 1)]
    [InlineData(500, 0)]
    [InlineData(500, 11)]
    public void MakeId_rejects_out_of_range(int slot, int attire) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Slotter.MakeId(slot, attire, Kind.Ring));

    [Fact]
    public void MakeId_rejects_unknown_kind() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Slotter.MakeId(500, 1, (Kind)3));

    [Theory]
    [InlineData("1234")]
    [InlineData("123456")]
    [InlineData("12a45")]
    [InlineData("")]
    public void Convert_rejects_bad_id(string id) =>
        Assert.Throws<ArgumentException>(() => Run(DemoBytes(), id));

    // ---- EPK8 ----

    [Fact]
    public void Epk8_only_the_five_id_bytes_change()
    {
        var input = DemoBytes();
        var output = Run(input, "50012");
        Assert.Equal(input.Length, output.Length);
        Assert.Equal("00050012", Encoding.ASCII.GetString(output, 0x80C, 8));
        for (var i = 0; i < input.Length; i++)
            if (i < 0x80F || i > 0x813) Assert.True(input[i] == output[i], $"byte 0x{i:X} changed");
    }

    [Fact]
    public void Epk8_same_id_is_byte_identical() =>
        Assert.Equal(DemoBytes(), Run(DemoBytes(), "79202"));

    [Fact]
    public void Epk8_every_following_digit_entry_is_patched_like_cct()
    {
        var input = DemoBytes();
        Encoding.ASCII.GetBytes("79202").CopyTo(input, 0x81F); // CCT steps 0x10 while it sees an ASCII 0x3X byte
        var output = Run(input, "50012");
        Assert.Equal("50012", Encoding.ASCII.GetString(output, 0x80F, 5));
        Assert.Equal("50012", Encoding.ASCII.GetString(output, 0x81F, 5));
        Assert.Equal(0, output[0x82F]);
    }

    [Fact]
    public void Epk8_without_id_is_rejected()
    {
        var input = DemoBytes();
        input[0x80F] = 0;
        Assert.Throws<InvalidDataException>(() => Run(input, "50012"));
    }

    [Fact]
    public void Epk8_too_short_for_id_is_rejected() =>
        Assert.Throws<InvalidDataException>(() => Run(DemoBytes()[..0x812], "50012"));

    // ---- other inputs ----

    [Fact]
    public void Unknown_magic_is_rejected()
    {
        var input = DemoBytes();
        Encoding.ASCII.GetBytes("ZIP!").CopyTo(input, 0);
        Assert.Throws<InvalidDataException>(() => Run(input, "50012"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Empty_or_tiny_input_is_rejected(int len) =>
        Assert.Throws<InvalidDataException>(() => Run(new byte[len], "50012"));

    // ---- HSPC ----

    static byte[] Hspc(int blocks, int payloadLen)
    {
        var d = new byte[6144 + payloadLen];
        Encoding.ASCII.GetBytes("HSPC").CopyTo(d, 0);
        BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(4100), (uint)blocks);
        for (var i = 6144; i < d.Length; i++) d[i] = (byte)(i * 7);
        return d;
    }

    [Fact]
    public void Hspc_is_rebuilt_on_the_template_like_cct()
    {
        var input = Hspc(blocks: 3, payloadLen: 3 * 256 + 50); // trailing bytes past the declared size are dropped
        var output = Run(input, "50012");

        Assert.Equal(16384 + 768, output.Length);
        Assert.Equal("EPK8", Encoding.ASCII.GetString(output, 0, 4));
        Assert.Equal(input.AsSpan(4100, 4).ToArray(), output.AsSpan(8, 4).ToArray());
        Assert.Equal(input.AsSpan(4100, 4).ToArray(), output.AsSpan(2072, 4).ToArray());
        Assert.Equal("EMD ", Encoding.ASCII.GetString(output, 0x800, 4));
        Assert.Equal("00050012", Encoding.ASCII.GetString(output, 0x80C, 8));
        Assert.Equal(input.AsSpan(6144, 768).ToArray(), output.AsSpan(16384).ToArray());
    }

    [Fact]
    public void Hspc_with_truncated_payload_is_rejected() =>
        Assert.Throws<InvalidDataException>(() => Run(Hspc(blocks: 3, payloadLen: 700), "50012"));

    [Fact]
    public void Hspc_too_short_for_header_is_rejected() =>
        Assert.Throws<InvalidDataException>(() => Run(Hspc(1, 256)[..4102], "50012"));

    // ---- files ----

    [Fact]
    public void WriteSlotted_writes_ch_id_pac_and_keeps_original()
    {
        var dir = TempDir();
        var src = Path.Combine(dir, "my mod ✓.pac");
        File.Copy(Demo, src);
        var outDir = Path.Combine(dir, "out");
        Directory.CreateDirectory(outDir);

        var written = Slotter.WriteSlotted(src, outDir, "50012", _ => throw new Exception("no prompt expected"));

        Assert.Equal(Path.Combine(outDir, "ch50012.pac"), written);
        Assert.Equal(Run(DemoBytes(), "50012"), File.ReadAllBytes(written!));
        Assert.Equal(DemoBytes(), File.ReadAllBytes(src));
        Assert.Single(Directory.GetFiles(outDir));
    }

    [Fact]
    public void WriteSlotted_existing_output_is_kept_when_user_says_no()
    {
        var dir = TempDir();
        var existing = Path.Combine(dir, "ch50012.pac");
        File.WriteAllText(existing, "keep me");

        Assert.Null(Slotter.WriteSlotted(Demo, dir, "50012", _ => false));
        Assert.Equal("keep me", File.ReadAllText(existing));
    }

    [Fact]
    public void WriteSlotted_existing_output_is_replaced_when_user_says_yes()
    {
        var dir = TempDir();
        File.WriteAllText(Path.Combine(dir, "ch50012.pac"), "old");

        var written = Slotter.WriteSlotted(Demo, dir, "50012", _ => true);
        Assert.Equal(Run(DemoBytes(), "50012"), File.ReadAllBytes(written!));
    }

    [Fact]
    public void WriteSlotted_failure_leaves_no_files_behind()
    {
        var dir = TempDir();
        var bad = Path.Combine(dir, "bad.pac");
        File.WriteAllText(bad, "not a pac at all");
        var outDir = Path.Combine(dir, "out");
        Directory.CreateDirectory(outDir);

        Assert.Throws<InvalidDataException>(() => Slotter.WriteSlotted(bad, outDir, "50012", _ => true));
        Assert.Empty(Directory.GetFiles(outDir));
    }

    [Fact]
    public void WriteSlotted_bad_input_errors_before_any_overwrite_prompt()
    {
        var dir = TempDir();
        var bad = Path.Combine(dir, "bad.pac");
        File.WriteAllText(bad, "not a pac at all");
        File.WriteAllText(Path.Combine(dir, "ch50012.pac"), "keep me");

        Assert.Throws<InvalidDataException>(() =>
            Slotter.WriteSlotted(bad, dir, "50012", _ => throw new Exception("must not ask about overwriting")));
        Assert.Equal("keep me", File.ReadAllText(Path.Combine(dir, "ch50012.pac")));
        Assert.Equal(2, Directory.GetFiles(dir).Length);
    }

    [Fact]
    public void WriteSlotted_refuses_to_overwrite_its_own_input()
    {
        var dir = TempDir();
        var src = Path.Combine(dir, "ch50012.pac");
        File.Copy(Demo, src);

        Assert.Throws<IOException>(() => Slotter.WriteSlotted(src, dir, "50012", _ => true));
        Assert.Equal(DemoBytes(), File.ReadAllBytes(src));
    }

    [Fact]
    public void WriteSlotted_missing_input_throws() =>
        Assert.Throws<FileNotFoundException>(() => Slotter.WriteSlotted(Path.Combine(TempDir(), "nope.pac"), TempDir(), "50012", _ => true));
}
