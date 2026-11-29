using System.Net;
using System.Net.Sockets;
using LidarViewer.App.ViewModels;
using LidarViewer.Core.Streaming;

namespace LidarViewer.App.Tests;

public class PcapRecordingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "lvpcap-" + Guid.NewGuid().ToString("N"));

    public PcapRecordingTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public async Task LiveVelodyneStreamIsRecordedAsPlayablePcap()
    {
        var vm = new MainViewModel { LivePort = 34590, LiveProtocol = LiveProtocol.VelodyneVlp16 };
        vm.StartLiveCommand.Execute(null);
        Assert.True(vm.RecordsRawPackets);

        string path = Path.Combine(_dir, "live.pcap");
        vm.StartPcapRecording(path);
        Assert.True(vm.IsRecording);

        using var sender = new UdpClient();
        var target = new IPEndPoint(IPAddress.Loopback, 34590);
        byte[] velodyne = new byte[1206];
        velodyne[0] = 0xFF;
        velodyne[1] = 0xEE;
        await sender.SendAsync(velodyne, target);
        await sender.SendAsync(new byte[] { 1, 2, 3 }, target);

        for (int i = 0; i < 50 && vm.RecordedPacketCount < 2; i++)
            await Task.Delay(100);

        Assert.Equal("Nagrane pakiety: 2", vm.RecordInfo);

        await vm.StopRecordingAsync();
        string status = vm.Status;
        vm.StopLiveCommand.Execute(null);

        Assert.False(vm.IsRecording);
        Assert.Contains("2 pakiet", status);
        var packets = PcapReader.ReadUdpPackets(path).ToList();
        Assert.Equal(2, packets.Count);
        Assert.Equal(1206, packets[0].Payload.Length);
    }

    [Fact]
    public void PcapRecordingNeedsRunningReceiver()
    {
        var vm = new MainViewModel();

        vm.StartPcapRecording(Path.Combine(_dir, "x.pcap"));

        Assert.False(vm.IsRecording);
        Assert.StartsWith("Błąd", vm.Status);
    }

    [Fact]
    public void PcapRecordingIsRejectedForCustomProtocol()
    {
        var vm = new MainViewModel { LivePort = 34592, LiveProtocol = LiveProtocol.Wlasny };
        vm.StartLiveCommand.Execute(null);

        vm.StartPcapRecording(Path.Combine(_dir, "wlasny.pcap"));
        string status = vm.Status;
        vm.StopLiveCommand.Execute(null);

        Assert.False(vm.IsRecording);
        Assert.Contains("Velodyne", status);
        Assert.False(File.Exists(Path.Combine(_dir, "wlasny.pcap")));
    }

    [Fact]
    public async Task StopWarnsWhenNoVelodynePacketsWereRecorded()
    {
        var vm = new MainViewModel { LivePort = 34593, LiveProtocol = LiveProtocol.VelodyneVlp16 };
        vm.StartLiveCommand.Execute(null);
        vm.StartPcapRecording(Path.Combine(_dir, "pusty.pcap"));

        await vm.StopRecordingAsync();
        string status = vm.Status;
        vm.StopLiveCommand.Execute(null);

        Assert.StartsWith("Uwaga", status);
    }

    [Fact]
    public void StoppingLiveOrSwitchingProtocolEndsRecording()
    {
        var vm = new MainViewModel { LivePort = 34594, LiveProtocol = LiveProtocol.VelodyneVlp16 };
        vm.StartLiveCommand.Execute(null);
        vm.StartPcapRecording(Path.Combine(_dir, "a.pcap"));
        Assert.True(vm.IsRecording);

        vm.LiveProtocol = LiveProtocol.Wlasny;
        Assert.False(vm.IsRecording);
        Assert.False(vm.CanStartRecording);

        vm.LiveProtocol = LiveProtocol.VelodyneVlp16;
        Assert.True(vm.CanStartRecording);
        vm.StartPcapRecording(Path.Combine(_dir, "b.pcap"));
        Assert.True(vm.IsRecording);

        vm.StopLiveCommand.Execute(null);
        Assert.False(vm.IsRecording);
    }

    [Fact]
    public void CustomProtocolKeepsFrameRecording()
    {
        var vm = new MainViewModel { LivePort = 34591, LiveProtocol = LiveProtocol.Wlasny };
        vm.StartLiveCommand.Execute(null);

        Assert.False(vm.RecordsRawPackets);
        vm.StopLiveCommand.Execute(null);
    }
}
