using JandaliCnc4Axis.Core.Controllers;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ControllerAbstractionTests
{
    [Fact]
    public void OfflineMock_ConnectsAndReturnsOfflineStatus()
    {
        var controller = new OfflineMockControllerAdapter();

        var connected = controller.ConnectAsync().GetAwaiter().GetResult();
        var status = controller.GetStatusAsync().GetAwaiter().GetResult();

        Assert.True(connected.IsSuccess);
        Assert.Equal(ControllerConnectionState.Connected, controller.ConnectionState);
        Assert.True(status.Result.IsSuccess);
        Assert.NotNull(status.Snapshot);
        Assert.True(status.Snapshot!.IsOfflineSimulation);
        Assert.Equal(ControllerMachineState.Idle, status.Snapshot.MachineState);
    }

    [Fact]
    public void OfflineMock_FeedHoldChangesOnlyMockState()
    {
        var controller = new OfflineMockControllerAdapter();
        controller.ConnectAsync().GetAwaiter().GetResult();

        var result = controller.FeedHoldAsync().GetAwaiter().GetResult();
        var status = controller.GetStatusAsync().GetAwaiter().GetResult();

        Assert.True(result.IsSuccess);
        Assert.True(status.Snapshot!.FeedHoldActive);
        Assert.Equal(ControllerMachineState.Hold, status.Snapshot.MachineState);
        Assert.True(status.Snapshot.IsOfflineSimulation);
    }

    [Fact]
    public void OfflineMock_ResetClearsMockAlarmAndHold()
    {
        var controller = new OfflineMockControllerAdapter();
        controller.ConnectAsync().GetAwaiter().GetResult();
        controller.RaiseAlarm("Test alarm");
        controller.FeedHoldAsync().GetAwaiter().GetResult();

        var result = controller.ResetAsync().GetAwaiter().GetResult();
        var status = controller.GetStatusAsync().GetAwaiter().GetResult();

        Assert.True(result.IsSuccess);
        Assert.Null(status.Snapshot!.Alarm);
        Assert.False(status.Snapshot.FeedHoldActive);
    }

    [Fact]
    public void OfflineMock_RejectsOperationsWhileDisconnected()
    {
        var controller = new OfflineMockControllerAdapter();

        Assert.False(controller.FeedHoldAsync().GetAwaiter().GetResult().IsSuccess);
        Assert.False(controller.ResetAsync().GetAwaiter().GetResult().IsSuccess);
        Assert.False(controller.GetStatusAsync().GetAwaiter().GetResult().Result.IsSuccess);
    }

    [Theory]
    [InlineData(MockControllerFault.ConnectionLoss, "CONNECTION_LOST")]
    [InlineData(MockControllerFault.Timeout, "TIMEOUT")]
    [InlineData(MockControllerFault.PartialResponse, "PARTIAL_RESPONSE")]
    public void OfflineMock_ReportsInjectedFaults(MockControllerFault fault, string expectedCode)
    {
        var controller = new OfflineMockControllerAdapter();
        controller.InjectNextFault(fault);

        var result = controller.ConnectAsync().GetAwaiter().GetResult();

        Assert.False(result.IsSuccess);
        Assert.Equal(expectedCode, result.Code);
        Assert.Equal(ControllerConnectionState.Faulted, controller.ConnectionState);
    }

    [Fact]
    public void OfflineMock_ConnectionLossCanRecoverByReconnect()
    {
        var controller = new OfflineMockControllerAdapter();
        controller.ConnectAsync().GetAwaiter().GetResult();
        controller.SimulateConnectionLoss();

        Assert.Equal(ControllerConnectionState.Faulted, controller.ConnectionState);
        Assert.True(controller.ConnectAsync().GetAwaiter().GetResult().IsSuccess);
        Assert.Equal(ControllerConnectionState.Connected, controller.ConnectionState);
    }

    [Fact]
    public void OfflineMock_StatusTimeoutDoesNotInventAResponse()
    {
        var controller = new OfflineMockControllerAdapter();
        controller.ConnectAsync().GetAwaiter().GetResult();
        controller.InjectNextFault(MockControllerFault.Timeout);

        var result = controller.GetStatusAsync().GetAwaiter().GetResult();

        Assert.False(result.Result.IsSuccess);
        Assert.Equal("TIMEOUT", result.Result.Code);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void OfflineMock_CancellationIsHonored()
    {
        var controller = new OfflineMockControllerAdapter();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            controller.ConnectAsync(cancellation.Token).GetAwaiter().GetResult());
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
    public void SafetyPolicy_RequiresEveryIndependentGate()
    {
        var policy = new ControllerSafetyPolicy
        {
            HardwareMotionEnabled = true,
            ControllerProfileVerified = true,
            ExternalHardwiredEmergencyStopVerified = false
        };

        Assert.False(policy.CanAuthorizePhysicalMotion);
        Assert.True((policy with { ExternalHardwiredEmergencyStopVerified = true })
            .CanAuthorizePhysicalMotion);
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
    public void OfflineMock_DisconnectReturnsToDisconnectedState()
    {
        var controller = new OfflineMockControllerAdapter();
        controller.ConnectAsync().GetAwaiter().GetResult();

        var result = controller.DisconnectAsync().GetAwaiter().GetResult();

        Assert.True(result.IsSuccess);
        Assert.Equal(ControllerConnectionState.Disconnected, controller.ConnectionState);
        Assert.False(controller.GetStatusAsync().GetAwaiter().GetResult().Result.IsSuccess);
    }

    [Fact]
    public void OfflineMock_InjectedFaultIsConsumedOnce()
    {
        var controller = new OfflineMockControllerAdapter();
        controller.ConnectAsync().GetAwaiter().GetResult();
        controller.InjectNextFault(MockControllerFault.PartialResponse);

        var failed = controller.GetStatusAsync().GetAwaiter().GetResult();
        var recovered = controller.GetStatusAsync().GetAwaiter().GetResult();

        Assert.Equal("PARTIAL_RESPONSE", failed.Result.Code);
        Assert.False(failed.Result.IsSuccess);
        Assert.True(recovered.Result.IsSuccess);
        Assert.NotNull(recovered.Snapshot);
    }

}
