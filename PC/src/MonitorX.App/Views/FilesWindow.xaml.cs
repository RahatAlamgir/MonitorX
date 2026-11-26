using System.IO;
using System.Windows;
using Microsoft.Win32;
using MonitorX.App.ViewModels;

namespace MonitorX.App.Views;

public partial class FilesWindow : Window
{
    private readonly FilesViewModel _vm;

    public FilesWindow(FilesViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await _vm.NavigateAsync("");
    }

    private async void OnUp(object sender, RoutedEventArgs e) => await _vm.UpAsync();

    private async void OnRefresh(object sender, RoutedEventArgs e) => await _vm.RefreshAsync();

    private async void OnOpen(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (List.SelectedItem is FileItem item) await _vm.OpenAsync(item);
    }

    private async void OnDownload(object sender, RoutedEventArgs e)
    {
        if (List.SelectedItem is not FileItem { Entry.IsDir: false } item)
        {
            _vm.Message = "Select a file first (folders can't be downloaded).";
            return;
        }
        var dialog = new SaveFileDialog { FileName = item.Entry.Name };
        if (dialog.ShowDialog(this) != true) return;

        await using var target = File.Create(dialog.FileName);
        await _vm.DownloadAsync(item, target);
    }

    private async void OnUpload(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog();
        if (dialog.ShowDialog(this) != true) return;

        await using var source = File.OpenRead(dialog.FileName);
        await _vm.UploadAsync(source, Path.GetFileName(dialog.FileName));
    }
}
