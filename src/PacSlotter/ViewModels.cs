using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PacSlotter;

public enum ItemState { Pending, Done, Skipped, Failed }

/// <summary>One pac in the queue, with its own target slot.</summary>
public partial class QueueItem : ObservableObject
{
    readonly MainViewModel _owner;

    public QueueItem(MainViewModel owner, string path, PacInfo info)
    {
        _owner = owner;
        Path = path;
        Info = info;
        if (Slotter.ParseId(info.CurrentId) is { } cur)
        {
            Attire = cur.Attire;
            IsEntrance = cur.Kind == Kind.Entrance;
        }
    }

    public string Path { get; }
    public string FileName => System.IO.Path.GetFileName(Path);
    public PacInfo Info { get; }
    public static int[] Attires { get; } = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

    public string CurrentLabel => Slotter.ParseId(Info.CurrentId) is { } c
        ? $"Now: slot {c.Slot} · attire {c.Attire} · {(c.Kind == Kind.Ring ? "ring" : "entrance")}"
        : Info.Format == "HSPC" ? "HSPC pac (will be rebuilt)" : Info.CurrentId is { } id ? $"Now: ID {id}" : "Now: unknown ID";

    [ObservableProperty] public partial string SlotText { get; set; } = "";
    [ObservableProperty] public partial int Attire { get; set; } = 1;
    [ObservableProperty] public partial bool IsEntrance { get; set; }
    [ObservableProperty] public partial ItemState State { get; set; }
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }

    public int? Slot => int.TryParse(SlotText.Trim(), out var s) && s is >= 100 and <= 999 ? s : null;
    public string? Id => Slot is { } s ? Slotter.MakeId(s, Attire, IsEntrance ? Kind.Entrance : Kind.Ring) : null;
    public string OutputName => Id is { } id ? $"ch{id}.pac" : "";

    public string StatusText => State switch
    {
        ItemState.Done => "✔ Saved",
        ItemState.Skipped => "Kept the existing file",
        ItemState.Failed => "✖ " + Message,
        _ => Error ?? "Ready",
    };

    public bool IsDone => State == ItemState.Done;
    public bool IsBad => State == ItemState.Failed || (State == ItemState.Pending && Error is not null);

    [RelayCommand]
    void RemoveSelf() => _owner.Remove(this);

    partial void OnSlotTextChanged(string value) => Edited();
    partial void OnAttireChanged(int value) => Edited();
    partial void OnIsEntranceChanged(bool value) => Edited();
    partial void OnStateChanged(ItemState value) => StatusChanged();
    partial void OnMessageChanged(string? value) => StatusChanged();
    partial void OnErrorChanged(string? value) => StatusChanged();

    void StatusChanged()
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsDone));
        OnPropertyChanged(nameof(IsBad));
    }

    void Edited()
    {
        State = ItemState.Pending;
        Message = null;
        OnPropertyChanged(nameof(OutputName));
        _owner.Revalidate();
    }
}

public partial class MainViewModel(string outputFolder) : ObservableObject
{
    public string OutputFolder { get; } = outputFolder;
    public ObservableCollection<QueueItem> Items { get; } = [];

    [ObservableProperty] public partial string? Notice { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; set; }

    public bool HasItems => Items.Count > 0;

    public bool CanConvert => !IsBusy
        && Items.Any(i => i.State != ItemState.Done)
        && Items.All(i => i.State == ItemState.Done || i.Error is null);

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanConvert));

    /// <summary>Adds dropped/picked paths; anything unusable is skipped and explained in <see cref="Notice"/>.</summary>
    public void AddFiles(IEnumerable<string> paths)
    {
        var skipped = new List<string>();
        foreach (var path in paths)
        {
            var name = System.IO.Path.GetFileName(path.TrimEnd('\\', '/'));
            if (Directory.Exists(path)) { skipped.Add($"{name} is a folder"); continue; }
            if (Items.Any(i => SamePath(i.Path, path))) { skipped.Add($"{name} is already in the list"); continue; }
            try
            {
                Items.Add(new QueueItem(this, path, Slotter.Inspect(path)));
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                skipped.Add($"{name}: {(e is FileNotFoundException ? "file not found" : e.Message)}");
            }
        }
        Notice = skipped.Count == 0 ? null : "Skipped " + string.Join("; ", skipped);
        Revalidate();
    }

    public void Remove(QueueItem item)
    {
        Items.Remove(item);
        Revalidate();
    }

    public void Clear()
    {
        Items.Clear();
        Notice = null;
        Revalidate();
    }

    public void Revalidate()
    {
        var pending = Items.Where(i => i.State != ItemState.Done).ToList();
        foreach (var item in pending)
        {
            item.Error = item.Slot is null ? (item.SlotText.Trim() == "" ? "Enter a slot (100-999)" : "Slot must be 100-999")
                : SamePath(System.IO.Path.Combine(OutputFolder, item.OutputName), item.Path) ? "This would overwrite the file itself; move it out of the PacSlotter folder"
                : pending.Count(o => o.OutputName == item.OutputName) > 1 ? $"Same as another row: {item.OutputName}"
                : null;
        }
        OnPropertyChanged(nameof(CanConvert));
        OnPropertyChanged(nameof(HasItems));
    }

    /// <summary>Converts every ready row in order. A failure on one row does not stop the rest.</summary>
    public async Task ConvertAllAsync(Func<string, Task<bool>> confirmOverwrite)
    {
        if (!CanConvert) return;
        IsBusy = true;
        try
        {
            foreach (var item in Items.Where(i => i.State != ItemState.Done && i.Error is null).ToList())
            {
                var outPath = System.IO.Path.Combine(OutputFolder, item.OutputName);
                if (File.Exists(outPath) && !await confirmOverwrite(outPath))
                {
                    item.State = ItemState.Skipped;
                    continue;
                }
                try
                {
                    var id = item.Id!;
                    await Task.Run(() => Slotter.WriteSlotted(item.Path, OutputFolder, id, _ => true));
                    item.State = ItemState.Done;
                }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    item.Message = e is FileNotFoundException ? "The file is gone (moved or deleted?)" : e.Message;
                    item.State = ItemState.Failed;
                }
            }
        }
        finally
        {
            IsBusy = false;
            Revalidate();
        }
    }

    static bool SamePath(string a, string b) =>
        string.Equals(System.IO.Path.GetFullPath(a), System.IO.Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
}
