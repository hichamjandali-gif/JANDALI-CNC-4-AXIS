using JandaliCnc4Axis.Core.Controllers;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ControllerAbstractionTests
{
    [Fact]
    public async Task OfflineMock_ConnectsAndReturnsOfflineStatus()
    {
        var controller = new OfflineMockControllerAdapter();

        var connected = await controller.ConnectAsync();
        var status = await controller.GetStatusAsync();

        Assert.True(connected.IsSuccess);
        Assert.Equal(ControllerConnectionState.Connected, controller.ConnectionState);
        Assert.True(status.Result.IsSuccess);
        Assert.NotNull(status.Snapshot);
        Assert.True(status.Snapshot!.IsOfflineSimulation);
        Assert.Equal(ControllerMachineState.Idle, status.Snapshot.MachineState);
    }

    [Fact]
    public async Task OfflineMock_FeedHoldChangesOnlyMockState()
    {
        var controller = new OfflineMockControllerAdapter();
        await controller.ConnectAsync();

        var result = await controller.FeedHoldAsync();
        var status = await controller.GetStatusAsync();

        Assert.True(result.IsSuccess);
        Assert.True(status.Snapshot!.FeedHoldActive);
        Assert.Equal(ControllerMachineState.Hold, status.Snapshot.MachineState);
        Assert.True(status.Snapshot.IsOfflineSimulation);
    }

    [Fact]
    public async Task OfflineMock_ResetClearsMockAlarmAndHold()
    {
        var controller = new OfflineMockControllerAdapter();
        await controller.ConnectAsync();
        controller.RaiseAlarm("Test alarm");
        await controller.FeedHoldAsync();

        var result = await controller.ResetAsync();
        var status = await controller.GetStatusAsync();

        Assert.True(result.IsSuccess);
        Assert.Null(status.Snapshot!.Alarm);
        Assert.False(status.Snapshot.FeedHoldActive);
    }

    [Fact]
    public async Task OfflineMock_RejectsOperationsWhileDisconnected()
    {
        var controller = new OfflineMockControllerAdapter();

        Assert.False((await controller.FeedHoldAsync()).IsSuccess);
        Assert.False((await controller.ResetAsync()).IsSuccess);
        Assert.False((await controller.GetStatusAsync()).Result.IsSuccess);
    }

    [Theory]
    [InlineData(MockControllerFault.ConnectionLoss, "CONNECTION_LOST")]
    [InlineData(MockControllerFault.Timeout, "TIMEOUT")]
    [InlineData(MockControllerFault.PartialResponse, "PARTIAL_RESPONSE")]
    public async Task OfflineMock_ReportsInjectedFaults(MockControllerFault fault, string expectedCode)
    {
        var controller = new OfflineMockControllerAdapter();
        controller.InjectNextFault(fault);

        var result = await controller.ConnectAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(expectedCode, result.Code);
        Assert.Equal(ControllerConnectionState.Faulted, controller.ConnectionState);
    }

    [Fact]
    public async Task OfflineMock_ConnectionLossCanRecoverByReconnect()
    {
        var controller = new OfflineMockControllerAdapter();
        await controller.ConnectAsync();
        controller.SimulateConnectionLoss();

        Assert.Equal(ControllerConnectionState.Faulted, controller.ConnectionState);
        Assert.True((await controller.ConnectAsync()).IsSuccess);
        Assert.Equal(ControllerConnectionState.Connected, controller.ConnectionState);
    }

    [Fact]
    public async Task OfflineMock_StatusTimeoutDoesNotInventAResponse()
    {
        var controller = new OfflineMockControllerAdapter();
        await controller.ConnectAsync();
        controller.InjectNextFault(MockControllerFault.Timeout);

        var result = await controller.GetStatusAsync();

        Assert.False(result.Result.IsSuccess);
        Assert.Equal("TIMEOUT", result.Result.Code);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public async Task OfflineMock_CancellationIsHonored()
    {
        var controller = new OfflineMockControllerAdapter();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => controller.ConnectAsync(cancellation.Token));
    }

    [Fact]
    public void SafetyPolicy_DefaultNeverAuthorizesPhysicalMotion()
    {
        var policy = ControllerSafetyPolicy.OfflineDefault;

        Assert.False(policy.HardwareMotionEnabled);
        Assert.False(policy.ControllerProfileVerified);
        Assert.False(policy.ExternalHardwiredEmergencyStopVerified);
        Assert.False(policy.CanAuthorizePhysicalMotion);
    }

    [Fact]
    public void SafetyPolicy_RequiresEveryIndependentGateButPhase14StillBlocksMotion()
    {
        var policy = new ControllerSafetyPolicy
        {
            HardwareMotionEnabled = true,
            ControllerProfileVerified = true,
            ExternalHardwiredEmergencyStopVerified = false
        };

        Assert.False(policy.PrerequisitesSatisfied);
        Assert.False(policy.CanAuthorizePhysicalMotion);

        var allPrerequisites = policy with { ExternalHardwiredEmergencyStopVerified = true };
        Assert.True(allPrerequisites.PrerequisitesSatisfied);
        Assert.False(allPrerequisites.CanAuthorizePhysicalMotion);
    }

    [Fact]
    public void AdapterContract_ExposesNoMotionOrRawCommandMethod()
    {
        var methodNames = typeof(IControllerAdapter).GetMethods().Select(method => method.Name);

        Assert.DoesNotContain(methodNames, name => name.Contains("Move", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(methodNames, name => name.Contains("Jog", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(methodNames, name => name.Contains("Spindle", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(methodNames, name => name.Contains("SendCommand", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task OfflineMock_DisconnectReturnsToDisconnectedState()
    {
        var controller = new OfflineMockControllerAdapter();
        await controller.ConnectAsync();

        var result = await controller.DisconnectAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(ControllerConnectionState.Disconnected, controller.ConnectionState);
        Assert.False((await controller.GetStatusAsync()).Result.IsSuccess);
    }

    [Fact]
    public async Task OfflineMock_InjectedFaultIsConsumedOnce()
    {
        var controller = new OfflineMockControllerAdapter();
        await controller.ConnectAsync();
        controller.InjectNextFault(MockControllerFault.PartialResponse);

        var failed = await controller.GetStatusAsync();
        var recovered = await controller.GetStatusAsync();

        Assert.Equal("PARTIAL_RESPONSE", failed.Result.Code);
        Assert.False(failed.Result.IsSuccess);
        Assert.True(recovered.Result.IsSuccess);
        Assert.NotNull(recovered.Snapshot);
    }
}
