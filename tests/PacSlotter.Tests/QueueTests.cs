namespace PacSlotter.Tests;

public class QueueTests
{
    static readonly string Demo = Path.Combine(AppContext.BaseDirectory, "ch79202_demo.pac");

    readonly string _dir;
    readonly string _out;
    readonly MainViewModel _vm;

    public QueueTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "queue tëst " + Guid.NewGuid().ToString("N"));
        _out = Path.Combine(_dir, "out");
        Directory.CreateDirectory(_out);
        _vm = new MainViewModel(_out);
    }

    string Pac(string name)
    {
        var p = Path.Combine(_dir, name);
        File.Copy(Demo, p);
        return p;
    }

    static Task<bool> Never(string _) => throw new Exception("no overwrite prompt expected");

    // ---- adding ----

    [Fact]
    public void Adding_a_pac_prefills_attire_and_kind_from_its_current_id_but_not_the_slot()
    {
        _vm.AddFiles([Pac("victoria.pac")]);

        var item = Assert.Single(_vm.Items);
        Assert.Equal("victoria.pac", item.FileName);
        Assert.Equal("79202", item.Info.CurrentId);
        Assert.Equal(1, item.Attire);
        Assert.False(item.IsEntrance);
        Assert.Equal("", item.SlotText);
        Assert.NotNull(item.Error);
        Assert.False(_vm.CanConvert);
    }

    [Fact]
    public void Invalid_missing_folders_and_duplicates_are_skipped_with_a_notice()
    {
        var good = Pac("good.pac");
        var bad = Path.Combine(_dir, "bad.pac");
        File.WriteAllText(bad, "nope");
        var folder = Directory.CreateDirectory(Path.Combine(_dir, "a folder")).FullName;

        _vm.AddFiles([good, bad, folder, Path.Combine(_dir, "missing.pac"), good]);

        Assert.Single(_vm.Items);
        Assert.Contains("bad.pac", _vm.Notice);
        Assert.Contains("a folder", _vm.Notice);
        Assert.Contains("missing.pac", _vm.Notice);
        Assert.Contains("already in the list", _vm.Notice);

        _vm.AddFiles([good]);
        Assert.Single(_vm.Items);
    }

    [Fact]
    public void Adding_only_good_files_clears_the_notice()
    {
        _vm.AddFiles([Path.Combine(_dir, "missing.pac")]);
        Assert.NotNull(_vm.Notice);
        _vm.AddFiles([Pac("a.pac")]);
        Assert.Null(_vm.Notice);
    }

    // ---- validation ----

    [Theory]
    [InlineData("", false)]
    [InlineData("99", false)]
    [InlineData("1000", false)]
    [InlineData("abc", false)]
    [InlineData(" 500 ", true)]
    [InlineData("500", true)]
    public void Slot_must_be_100_to_999(string slot, bool ok)
    {
        _vm.AddFiles([Pac("a.pac")]);
        _vm.Items[0].SlotText = slot;
        Assert.Equal(ok, _vm.Items[0].Error is null);
        Assert.Equal(ok, _vm.CanConvert);
        Assert.Equal(ok ? "ch50002.pac" : "", _vm.Items[0].OutputName);
    }

    [Fact]
    public void Output_name_follows_attire_and_kind()
    {
        _vm.AddFiles([Pac("a.pac")]);
        var item = _vm.Items[0];
        item.SlotText = "500";
        item.Attire = 10;
        item.IsEntrance = true;
        Assert.Equal("ch50094.pac", item.OutputName);
    }

    [Fact]
    public void Two_rows_with_the_same_output_are_both_flagged_until_one_changes()
    {
        _vm.AddFiles([Pac("a.pac"), Pac("b.pac")]);
        _vm.Items[0].SlotText = "500";
        _vm.Items[1].SlotText = "500";

        Assert.Contains("ch50002.pac", _vm.Items[0].Error);
        Assert.Contains("ch50002.pac", _vm.Items[1].Error);
        Assert.False(_vm.CanConvert);

        _vm.Items[1].Attire = 2;
        Assert.Null(_vm.Items[0].Error);
        Assert.Null(_vm.Items[1].Error);
        Assert.True(_vm.CanConvert);
    }

    [Fact]
    public void A_row_that_would_overwrite_its_own_input_is_flagged()
    {
        var src = Path.Combine(_out, "ch50002.pac");
        File.Copy(Demo, src);
        _vm.AddFiles([src]);
        _vm.Items[0].SlotText = "500";
        Assert.NotNull(_vm.Items[0].Error);
        Assert.False(_vm.CanConvert);
    }

    [Fact]
    public void Empty_queue_cannot_convert() => Assert.False(_vm.CanConvert);

    [Fact]
    public void Removing_a_row_revalidates_the_rest()
    {
        _vm.AddFiles([Pac("a.pac"), Pac("b.pac")]);
        _vm.Items[0].SlotText = "500";
        _vm.Items[1].SlotText = "500";
        _vm.Remove(_vm.Items[1]);
        Assert.Null(_vm.Items[0].Error);
        Assert.True(_vm.CanConvert);
    }

    // ---- converting ----

    [Fact]
    public async Task Convert_all_writes_every_row_and_marks_them_done()
    {
        _vm.AddFiles([Pac("a.pac"), Pac("b.pac")]);
        _vm.Items[0].SlotText = "500";
        _vm.Items[1].SlotText = "610";
        _vm.Items[1].IsEntrance = true;

        await _vm.ConvertAllAsync(Never);

        Assert.True(File.Exists(Path.Combine(_out, "ch50002.pac")));
        Assert.True(File.Exists(Path.Combine(_out, "ch61004.pac")));
        Assert.All(_vm.Items, i => Assert.Equal(ItemState.Done, i.State));
        Assert.False(_vm.CanConvert); // nothing left to do
    }

    [Fact]
    public async Task Existing_output_asks_and_no_keeps_the_old_file()
    {
        File.WriteAllText(Path.Combine(_out, "ch50002.pac"), "keep me");
        _vm.AddFiles([Pac("a.pac")]);
        _vm.Items[0].SlotText = "500";
        var asked = new List<string>();

        await _vm.ConvertAllAsync(p => { asked.Add(Path.GetFileName(p)); return Task.FromResult(false); });

        Assert.Equal(["ch50002.pac"], asked);
        Assert.Equal("keep me", File.ReadAllText(Path.Combine(_out, "ch50002.pac")));
        Assert.Equal(ItemState.Skipped, _vm.Items[0].State);
    }

    [Fact]
    public async Task Existing_output_yes_replaces_it()
    {
        File.WriteAllText(Path.Combine(_out, "ch50002.pac"), "old");
        _vm.AddFiles([Pac("a.pac")]);
        _vm.Items[0].SlotText = "500";

        await _vm.ConvertAllAsync(_ => Task.FromResult(true));

        Assert.Equal(ItemState.Done, _vm.Items[0].State);
        Assert.Equal("EPK8", Slotter.Inspect(Path.Combine(_out, "ch50002.pac")).Format);
    }

    [Fact]
    public async Task One_failure_does_not_stop_the_queue()
    {
        var gone = Pac("gone.pac");
        _vm.AddFiles([gone, Pac("b.pac")]);
        _vm.Items[0].SlotText = "500";
        _vm.Items[1].SlotText = "610";
        File.Delete(gone);

        await _vm.ConvertAllAsync(Never);

        Assert.Equal(ItemState.Failed, _vm.Items[0].State);
        Assert.False(string.IsNullOrEmpty(_vm.Items[0].Message));
        Assert.Equal(ItemState.Done, _vm.Items[1].State);
        Assert.Empty(Directory.GetFiles(_out, "*.tmp"));
    }

    [Fact]
    public async Task Busy_while_converting_and_cannot_start_twice()
    {
        File.WriteAllText(Path.Combine(_out, "ch50002.pac"), "old");
        _vm.AddFiles([Pac("a.pac")]);
        _vm.Items[0].SlotText = "500";
        bool? busyDuring = null, canDuring = null;

        await _vm.ConvertAllAsync(_ => { busyDuring = _vm.IsBusy; canDuring = _vm.CanConvert; return Task.FromResult(true); });

        Assert.True(busyDuring);
        Assert.False(canDuring);
        Assert.False(_vm.IsBusy);
    }

    [Fact]
    public async Task Editing_a_done_row_makes_it_pending_again()
    {
        _vm.AddFiles([Pac("a.pac")]);
        _vm.Items[0].SlotText = "500";
        await _vm.ConvertAllAsync(Never);

        _vm.Items[0].SlotText = "501";
        Assert.Equal(ItemState.Pending, _vm.Items[0].State);
        Assert.True(_vm.CanConvert);
    }

    [Fact]
    public async Task Rows_with_errors_are_not_converted()
    {
        _vm.AddFiles([Pac("a.pac"), Pac("b.pac")]);
        _vm.Items[0].SlotText = "500";
        // row 2 left without a slot

        Assert.False(_vm.CanConvert);
        await _vm.ConvertAllAsync(Never);
        Assert.Empty(Directory.GetFiles(_out));
    }
}
