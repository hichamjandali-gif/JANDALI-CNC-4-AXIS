using System.Text;
using JandaliCnc4Axis.Core.Controllers.Grbl;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class GrblProtocolTests
{
    [Fact]
    public void StandardProfile_IsThreeAxisAndValid()
    {
        var profile = GrblBoardProfile.Standard11H;
        Assert.True(profile.Validate().IsSuccess);
        Assert.Equal(new[] { GrblAxis.X, GrblAxis.Y, GrblAxis.Z }, profile.SupportedAxes);
        Assert.False(profile.SupportsFourthAxis);
    }

    [Theory]
    [InlineData(GrblFirmwareFamily.GrblHal)]
    [InlineData(GrblFirmwareFamily.FluidNc)]
    public void ExtendedFirmware_EnablesFourthAxisOnlyWhenProfileListsA(GrblFirmwareFamily firmware)
    {
        var profile = new GrblBoardProfile("extended", "Extended", firmware, 115200,
            new[] { GrblAxis.X, GrblAxis.Y, GrblAxis.Z, GrblAxis.A });
        Assert.True(profile.Validate().IsSuccess);
        Assert.True(profile.SupportsFourthAxis);
    }

    [Fact]
    public void StandardGrbl_CannotClaimFourthAxis()
    {
        var profile = new GrblBoardProfile("bad", "Bad standard", GrblFirmwareFamily.Grbl11, 115200,
            new[] { GrblAxis.X, GrblAxis.Y, GrblAxis.Z, GrblAxis.A });
        Assert.False(profile.Validate().IsSuccess);
        Assert.Equal("A_AXIS_UNSUPPORTED", profile.Validate().Code);
    }

    [Fact]
    public void Parser_ReadsStandardThreeAxisStatusAndFeed()
    {
        var parser = new GrblProtocolParser(GrblBoardProfile.Standard11H);
        var message = parser.Parse("<Run|MPos:1.25,-2,3|WCO:0.25,0,1|FS:1200,5000|Pn:XYZ>");

        Assert.Equal(GrblMessageKind.Status, message.Kind);
        Assert.Equal("Run", message.Status!.State);
        Assert.Equal(1.25, message.Status.MachinePosition![GrblAxis.X]);
        Assert.Equal(-2, message.Status.MachinePosition[GrblAxis.Y]);
        Assert.Equal(3, message.Status.MachinePosition[GrblAxis.Z]);
        Assert.Equal(1200, message.Status.FeedRate);
        Assert.Equal(5000, message.Status.SpindleRpm);
        Assert.Equal("XYZ", message.Status.Pins);
    }

    [Fact]
    public void Parser_ReadsFourthAxisOnlyForExtendedProfile()
    {
        var profile = new GrblBoardProfile("fluid", "FluidNC", GrblFirmwareFamily.FluidNc, 115200,
            new[] { GrblAxis.X, GrblAxis.Y, GrblAxis.Z, GrblAxis.A });
        var message = new GrblProtocolParser(profile).Parse("<Idle|MPos:1,2,3,45|FS:0,0>");
        Assert.Equal(45, message.Status!.MachinePosition![GrblAxis.A]);
    }

    [Theory]
    [InlineData("ok", GrblMessageKind.Ok, null)]
    [InlineData("error:20", GrblMessageKind.Error, 20)]
    [InlineData("ALARM:1", GrblMessageKind.Alarm, 1)]
    public void Parser_RecognizesAcknowledgementsErrorsAndAlarms(string line, GrblMessageKind kind, int? code)
    {
        var message = new GrblProtocolParser(GrblBoardProfile.Standard11H).Parse(line);
        Assert.Equal(kind, message.Kind);
        Assert.Equal(code, message.NumericCode);
    }

    [Fact]
    public void Parser_RecognizesStartupAndBracketMessages()
    {
        var parser = new GrblProtocolParser(GrblBoardProfile.Standard11H);
        Assert.Equal(GrblMessageKind.Startup, parser.Parse("Grbl 1.1h ['$' for help]").Kind);
        Assert.Equal(GrblMessageKind.Message, parser.Parse("[MSG:Reset to continue]").Kind);
    }

    [Fact]
    public void Parser_RejectsMalformedOrNonFiniteCoordinates()
    {
        var parser = new GrblProtocolParser(GrblBoardProfile.Standard11H);
        Assert.Throws<FormatException>(() => parser.Parse("<Idle|MPos:1,NaN,3>"));
        Assert.Throws<FormatException>(() => parser.Parse("<Idle|MPos:1,2,3,4,5>"));
    }

    [Fact]
    public async Task Loopback_IsolatedAndConnectsWithoutPhysicalIo()
    {
        await using var transport = new LoopbackGrblTransport();
        Assert.True(transport.IsIsolated);
        var result = await transport.OpenAsync();
        Assert.True(result.IsSuccess);
        Assert.True(transport.IsOpen);
        Assert.StartsWith("Grbl 1.1h", await transport.ReadLineAsync());
    }

    [Fact]
    public async Task Client_PollsStatusWithRealtimeQuestionMark()
    {
        await using var transport = new LoopbackGrblTransport();
        await using var client = new GrblControllerClient(transport, GrblBoardProfile.Standard11H);
        Assert.True((await client.ConnectAsync()).IsSuccess);

        var response = await client.PollStatusAsync();

        Assert.Equal(GrblMessageKind.Status, response!.Kind);
        Assert.Equal("Idle", response.Status!.State);
        Assert.True(client.IsBenchMode);
    }

    [Fact]
    public async Task Client_SendsFeedHoldAndCycleStartRealtimeCommands()
    {
        await using var transport = new LoopbackGrblTransport();
        await transport.OpenAsync();
        await transport.ReadLineAsync();
        await using var client = new GrblControllerClient(transport, GrblBoardProfile.Standard11H);

        await client.SendFeedHoldAsync();
        Assert.Equal("Hold:0", (await transport.ReadLineAsync())!.Split('|')[0].Trim('<'));
        await client.SendCycleStartAsync();
        Assert.StartsWith("<Idle", await transport.ReadLineAsync());
    }

    [Fact]
    public async Task Client_SoftResetUsesCtrlX()
    {
        await using var transport = new LoopbackGrblTransport();
        await transport.OpenAsync();
        await transport.ReadLineAsync();
        await using var client = new GrblControllerClient(transport, GrblBoardProfile.Standard11H);

        await client.SendSoftResetAsync();

        Assert.StartsWith("Grbl 1.1h", await transport.ReadLineAsync());
    }

    [Fact]
    public async Task Client_HomingIsSimulatedOnlyInLoopback()
    {
        await using var transport = new LoopbackGrblTransport();
        await using var client = new GrblControllerClient(transport, GrblBoardProfile.Standard11H);
        await client.ConnectAsync();

        var result = await client.HomeAsync();

        Assert.True(result.IsSuccess);
        Assert.Contains("simulated", result.Message);
    }

    [Fact]
    public async Task Client_ReadMessageParsesAlarmReports()
    {
        await using var transport = new LoopbackGrblTransport();
        await transport.OpenAsync();
        await transport.ReadLineAsync();
        transport.InjectLine("ALARM:1");
        await using var client = new GrblControllerClient(transport, GrblBoardProfile.Standard11H);

        var alarm = await client.ReadMessageAsync();

        Assert.Equal(GrblMessageKind.Alarm, alarm!.Kind);
        Assert.Equal(1, alarm.NumericCode);
    }

    [Fact]
    public async Task StatusPollingService_StopsWhenCancellationIsRequested()
    {
        await using var transport = new LoopbackGrblTransport();
        await using var client = new GrblControllerClient(transport, GrblBoardProfile.Standard11H);
        await client.ConnectAsync();
        using var cancellation = new CancellationTokenSource();
        var count = 0;
        var poller = new GrblStatusPollingService(client);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => poller.RunAsync(
            TimeSpan.FromMilliseconds(10),
            (_, _) =>
            {
                count++;
                if (count == 2) cancellation.Cancel();
                return Task.CompletedTask;
            },
            cancellation.Token));

        Assert.Equal(2, count);
    }

    [Fact]
    public void Profile_RejectsAmbiguousAxisOrdering()
    {
        var profile = new GrblBoardProfile("unordered", "Unordered", GrblFirmwareFamily.GrblHal, 115200,
            new[] { GrblAxis.X, GrblAxis.A, GrblAxis.Y, GrblAxis.Z });
        Assert.False(profile.Validate().IsSuccess);
    }

    [Fact]
    public async Task SerialTransport_IsHardLockedInPhase15()
    {
        await using var transport = new SerialPortGrblTransport("COM1");
        Assert.False(transport.IsIsolated);
        var open = await transport.OpenAsync();
        Assert.False(open.IsSuccess);
        Assert.Equal("PHYSICAL_IO_LOCKED", open.Code);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            transport.WriteAsync(new byte[] { (byte)'?' }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => transport.ReadLineAsync());
    }

    [Fact]
    public async Task Client_BlocksHomingOnNonIsolatedTransport()
    {
        await using var transport = new SerialPortGrblTransport("COM1");
        await using var client = new GrblControllerClient(transport, GrblBoardProfile.Standard11H);
        var result = await client.HomeAsync();
        Assert.False(result.IsSuccess);
        Assert.Equal("PHYSICAL_MOTION_LOCKED", result.Code);
    }
}
