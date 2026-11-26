using MonitorX.Core.Input;
using MonitorX.Core.Net;
using MonitorX.Core.Settings;
using MonitorX.Core.Usb;

namespace MonitorX.Core.Tests.Misc;

public class MiscTests
{
    [Fact]
    public void AdbParser_ReadsDevices()
    {
        const string text = """
            * daemon started successfully
            List of devices attached
            R58M123ABC             device usb:1-2 product:o1s model:SM_G991B device:o1s transport_id:1
            ZX1             unauthorized usb:1-3 transport_id:2

            """;
        var devices = AdbParser.ParseDevices(text);

        Assert.Equal(2, devices.Count);
        Assert.True(devices[0].IsReady);
        Assert.Equal("SM G991B", devices[0].Model);
        Assert.False(devices[1].IsReady);
    }

    [Fact]
    public void TouchMapper_AccountsForLetterbox()
    {
        // 1920x1080 monitor shown in a 1280x1280 square frame → bars of 280px top and bottom.
        Assert.Null(TouchMapper.ToMonitorPixels(0.5f, 0.05f, 1920, 1080, 1280, 1280));
        var centre = TouchMapper.ToMonitorPixels(0.5f, 0.5f, 1920, 1080, 1280, 1280);
        Assert.Equal((960, 540), centre);
        Assert.Equal((0, 0), TouchMapper.ToMonitorPixels(0f, 0.21875f, 1920, 1080, 1280, 1280));
    }

    [Fact]
    public void TouchMapper_FullFrameIsLinear()
    {
        Assert.Equal((960, 540), TouchMapper.ToMonitorPixels(0.5f, 0.5f, 1920, 1080, 1920, 1080));
    }

    [Fact]
    public void SettingsStore_SavesLoadsAndCreatesPin()
    {
        var path = Path.Combine(Path.GetTempPath(), $"monitorx-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SettingsStore(path);
            var first = store.Load();
            Assert.Equal(6, first.PairingPin.Length);

            first.Fps = 90;
            first.CameraEnabled = true;
            store.Save(first);

            var second = store.Load();
            Assert.Equal(90, second.Fps);
            Assert.True(second.CameraEnabled);
            Assert.Equal(first.PairingPin, second.PairingPin);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SettingsStore_CorruptFile_FallsBackToDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"monitorx-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{ not json");
        try { Assert.Equal(60, new SettingsStore(path).Load().Fps); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void RequiresEncoderRestart_OnlyForVideoChanges()
    {
        var a = new StreamSettings();
        var b = a.Clone();
        b.CameraEnabled = true;
        b.TouchInput = false;
        Assert.False(a.RequiresEncoderRestart(b));
        b.Fps = 30;
        Assert.True(a.RequiresEncoderRestart(b));
    }

    [Fact]
    public void Beacon_MessageFormat()
    {
        Assert.Equal("MONITORX1|MY PC|27183", System.Text.Encoding.UTF8.GetString(DiscoveryBeacon.BuildMessage("MY|PC", 27183)));
    }

    [Fact]
    public void PairingLink_RoundTrips()
    {
        var text = PairingLink.Build([System.Net.IPAddress.Parse("192.168.1.20"), System.Net.IPAddress.Parse("10.0.0.5")], 27183, "123456");
        Assert.Equal("monitorx://connect?h=192.168.1.20,10.0.0.5&p=27183&k=123456", text);

        Assert.True(PairingLink.TryParse(text, out var hosts, out var port, out var pin));
        Assert.Equal(["192.168.1.20", "10.0.0.5"], hosts);
        Assert.Equal(27183, port);
        Assert.Equal("123456", pin);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("monitorx://connect?p=27183&k=1")]
    [InlineData("monitorx://connect?h=1.2.3.4&p=99999&k=1")]
    [InlineData("not a link")]
    public void PairingLink_RejectsBadInput(string text)
    {
        Assert.False(PairingLink.TryParse(text, out _, out _, out _));
    }

    [Fact]
    public void BroadcastAddress_IsComputedFromMask()
    {
        var b = NetworkInfoHelper.Broadcast(System.Net.IPAddress.Parse("192.168.1.42"), System.Net.IPAddress.Parse("255.255.255.0"));
        Assert.Equal("192.168.1.255", b.ToString());
    }
}
