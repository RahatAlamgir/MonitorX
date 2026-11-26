using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MonitorX.App.Views;

/// <summary>Shows the JPEG frames coming from the phone camera.</summary>
public partial class CameraWindow : Window
{
    private int _decoding;

    public CameraWindow() => InitializeComponent();

    /// <summary>Called from any thread. Frames that arrive while one is still decoding are skipped.</summary>
    public void ShowFrame(byte[] payload)
    {
        if (payload.Length < 2) return;
        if (Interlocked.Exchange(ref _decoding, 1) == 1) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            try
            {
                // payload = [rotation in quarter turns:1][JPEG]
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = new MemoryStream(payload, 1, payload.Length - 1);
                image.Rotation = (payload[0] & 3) switch
                {
                    1 => Rotation.Rotate90,
                    2 => Rotation.Rotate180,
                    3 => Rotation.Rotate270,
                    _ => Rotation.Rotate0,
                };
                image.EndInit();
                image.Freeze();
                Preview.Source = image;
                Hint.Visibility = Visibility.Collapsed;
            }
            catch (Exception) { /* a corrupt frame is just skipped */ }
            finally { Interlocked.Exchange(ref _decoding, 0); }
        });
    }
}
