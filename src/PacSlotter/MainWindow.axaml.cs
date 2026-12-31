using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PacSlotter;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(DragDrop.DragEnterEvent, (_, e) => SetDropHighlight(e.DataTransfer.Formats.Contains(DataFormat.File)));
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => SetDropHighlight(false));
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
            e.DragEffects = e.DataTransfer.Formats.Contains(DataFormat.File) && !Vm.IsBusy ? DragDropEffects.Copy : DragDropEffects.None);
        AddHandler(DragDrop.DropEvent, OnDrop);
        Opened += (_, _) => FocusFirstEmptySlot();
    }

    MainViewModel Vm => (MainViewModel)DataContext!;

    void OnDrop(object? sender, DragEventArgs e)
    {
        SetDropHighlight(false);
        if (Vm.IsBusy) return;
        var paths = e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
        if (paths is { Count: > 0 }) AddFiles(paths);
    }

    async void Browse_Click(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose character .pac files",
            AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType("WWE 2K19 pac") { Patterns = ["*.pac"] }, FilePickerFileTypes.All],
        });
        AddFiles(files.Select(f => f.TryGetLocalPath()).OfType<string>().ToList());
    }

    void AddFiles(List<string> paths)
    {
        Vm.AddFiles(paths);
        FocusFirstEmptySlot();
    }

    async void OpenFolder_Click(object? sender, RoutedEventArgs e) =>
        await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(Vm.OutputFolder));

    void Clear_Click(object? sender, RoutedEventArgs e) => Vm.Clear();

    async void Convert_Click(object? sender, RoutedEventArgs e) =>
        await Vm.ConvertAllAsync(path => ConfirmAsync($"{Path.GetFileName(path)} already exists.", "Do you want to replace it?"));

    void SetDropHighlight(bool on) =>
        DropOutline.Stroke = (IBrush)Application.Current!.Resources[on ? "Accent" : "CardBorder"]!;

    // Puts the cursor in the first row that still needs a slot, so the user can just start typing.
    void FocusFirstEmptySlot() => Dispatcher.UIThread.Post(() =>
        this.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault(t => t.Name == "SlotBox" && string.IsNullOrWhiteSpace(t.Text))?.Focus(),
        DispatcherPriority.Loaded);

    async Task<bool> ConfirmAsync(string title, string question)
    {
        var result = false;
        var dialog = new Window
        {
            Title = "Replace file?",
            Width = 420, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Background,
        };
        var yes = new Button { Content = "Replace", Classes = { "accent" } }; // not IsDefault: Enter must not overwrite
        var no = new Button { Content = "Keep old file", Classes = { "ghost" }, IsCancel = true };
        yes.Click += (_, _) => { result = true; dialog.Close(); };
        no.Click += (_, _) => dialog.Close();
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(22), Spacing = 8,
            Children =
            {
                new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 12, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Right, Children = { no, yes },
                },
            },
        };
        await dialog.ShowDialog(this);
        return result;
    }
}
