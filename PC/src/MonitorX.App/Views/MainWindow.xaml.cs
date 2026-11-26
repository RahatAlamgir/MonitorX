using System.Collections.Specialized;
using System.Windows;
using MonitorX.App.ViewModels;
using MonitorX.Core.Engine;

namespace MonitorX.App.Views;

public partial class MainWindow : Window
{
    private readonly MonitorXEngine _engine = new();
    private readonly MainViewModel _vm;
    private CameraWindow? _camera;
    private FilesWindow? _files;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel(_engine);
        DataContext = _vm;

        _vm.OpenCameraRequested += ShowCamera;
        _vm.OpenFilesRequested += ShowFiles;
        _engine.CameraFrameReceived += frame => _camera?.ShowFrame(frame);
        // Scroll after the list has finished updating itself (doing it inside the event crashes the ListBox).
        ((INotifyCollectionChanged)_vm.LogLines).CollectionChanged += (_, _) =>
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
            {
                if (LogList.Items.Count > 0) LogList.ScrollIntoView(LogList.Items[^1]);
            });

        Loaded += (_, _) => _engine.Start();
        Closing += (_, _) => { _camera?.Close(); _files?.Close(); };
        Closed += async (_, _) => await _engine.DisposeAsync();
    }

    private void ShowCamera()
    {
        if (_camera == null)
        {
            _camera = new CameraWindow { Owner = this };
            _camera.Closed += (_, _) => _camera = null;
        }
        _camera.Show();
        _camera.Activate();
    }

    private void ShowFiles()
    {
        var session = _engine.Session;
        if (session == null) return;
        _files?.Close();
        _files = new FilesWindow(new FilesViewModel(session)) { Owner = this };
        _files.Closed += (_, _) => _files = null;
        _files.Show();
    }
}
