using System.Collections.ObjectModel;
using System.IO;
using MonitorX.App.Infrastructure;
using MonitorX.Core.Net;
using MonitorX.Core.Protocol.Messages;

namespace MonitorX.App.ViewModels;

public sealed class FileItem
{
    public FileItem(FileEntry e) { Entry = e; }
    public FileEntry Entry { get; }
    public string Name => Entry.IsDir ? "📁 " + Entry.Name : "📄 " + Entry.Name;
    public string SizeText => Entry.IsDir ? "" : FormatSize(Entry.Size);
    public string ModifiedText => Entry.Modified <= 0 ? "" : DateTimeOffset.FromUnixTimeMilliseconds(Entry.Modified).LocalDateTime.ToString("g");

    private static string FormatSize(long b) =>
        b < 1024 ? $"{b} B" : b < 1024 * 1024 ? $"{b / 1024.0:0.#} KB" : b < 1024L * 1024 * 1024 ? $"{b / 1048576.0:0.#} MB" : $"{b / 1073741824.0:0.##} GB";
}

/// <summary>Browses the phone's storage over the active session.</summary>
public sealed class FilesViewModel : ViewModelBase
{
    private readonly PhoneSession _session;
    private string _path = "";
    private string _message = "";
    private bool _busy;

    public ObservableCollection<FileItem> Items { get; } = new();

    public string Path { get => _path; private set => Set(ref _path, value); }
    public string Message { get => _message; set => Set(ref _message, value); }
    public bool Busy { get => _busy; set => Set(ref _busy, value); }

    public FilesViewModel(PhoneSession session) => _session = session;

    public async Task NavigateAsync(string path)
    {
        Busy = true;
        Message = "Loading…";
        try
        {
            var r = await _session.ListFilesAsync(path);
            if (r.Error != null) { Message = r.Error; return; }
            Items.Clear();
            foreach (var e in r.Entries.OrderByDescending(x => x.IsDir).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                Items.Add(new FileItem(e));
            Path = r.Path;
            Message = $"{Items.Count} items";
        }
        catch (Exception ex) { Message = ex.Message; }
        finally { Busy = false; }
    }

    public Task RefreshAsync() => NavigateAsync(Path);

    public Task UpAsync()
    {
        int i = Path.TrimEnd('/').LastIndexOf('/');
        return i <= 0 ? NavigateAsync("") : NavigateAsync(Path[..i]);
    }

    public Task OpenAsync(FileItem item) => item.Entry.IsDir ? NavigateAsync(Join(item.Entry.Name)) : Task.CompletedTask;

    public string Join(string name) => string.IsNullOrEmpty(Path) ? name : Path.TrimEnd('/') + "/" + name;

    public async Task DownloadAsync(FileItem item, Stream target)
    {
        Busy = true;
        try
        {
            var progress = new Progress<long>(n => Message = $"Downloading {item.Entry.Name}: {n / 1024} KB");
            await _session.DownloadAsync(Join(item.Entry.Name), target, progress);
            Message = $"Saved {item.Entry.Name}.";
        }
        catch (Exception ex) { Message = "Download failed: " + ex.Message; }
        finally { Busy = false; }
    }

    public async Task UploadAsync(Stream source, string fileName)
    {
        Busy = true;
        try
        {
            var progress = new Progress<long>(n => Message = $"Uploading {fileName}: {n / 1024} KB");
            await _session.UploadAsync(source, Join(fileName), progress);
            Message = $"Uploaded {fileName}.";
            await RefreshAsync();
        }
        catch (Exception ex) { Message = "Upload failed: " + ex.Message; }
        finally { Busy = false; }
    }
}
