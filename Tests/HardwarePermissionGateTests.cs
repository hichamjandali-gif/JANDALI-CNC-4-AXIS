using JandaliCnc4Axis.Core.Safety;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class HardwarePermissionGateTests
{
    private static HardwareSafetySnapshot Ready() =>
        new(true, true, true, true, true, true, true);

    [Fact]
    public void AllowsOnlyWhenEveryPrerequisiteIsTrue()
    {
        var result = new HardwarePermissionGate().Evaluate(Ready());
        Assert.True(result.Allowed);
        Assert.Equal("PERMISSION_CHECKS_PASSED", result.Code);
        Assert.Contains("physical output remains disabled", result.Reason);
    }

    [Theory]
    [InlineData(false, true, true, true, true, true, true, "PROFILE_UNVERIFIED")]
    [InlineData(true, false, true, true, true, true, true, "LIMIT_SWITCH_FAULT")]
    [InlineData(true, true, false, true, true, true, true, "LIMIT_SIGNAL_LOST")]
    [InlineData(true, true, true, false, true, true, true, "HOMING_REQUIRED")]
    [InlineData(true, true, true, true, false, true, true, "ESTOP_CHAIN_OPEN")]
    [InlineData(true, true, true, true, true, false, true, "CONTROLLER_LINK_LOST")]
    [InlineData(true, true, true, true, true, true, false, "OPERATOR_ENABLE_REQUIRED")]
    public void DeniesWhenAnyPrerequisiteIsMissing(bool profile, bool limits, bool signal,
        bool homed, bool estop, bool link, bool enabled, string expected) =>
        Assert.Equal(expected, new HardwarePermissionGate().Evaluate(
            new HardwareSafetySnapshot(profile, limits, signal, homed, estop, link, enabled)).Code);

    [Theory]
    [InlineData(SafetyFault.EmergencyStop)]
    [InlineData(SafetyFault.LimitSwitchFault)]
    [InlineData(SafetyFault.LimitSignalLost)]
    [InlineData(SafetyFault.ControllerSignalLost)]
    [InlineData(SafetyFault.ProfileUnverified)]
    public void LatchedFaultAlwaysBlocksEvenIfInputsRecover(SafetyFault fault)
    {
        var result = new HardwarePermissionGate().Evaluate(Ready() with { LatchedFault = fault });
        Assert.False(result.Allowed);
        Assert.Equal("FAULT_LATCHED", result.Code);
    }

    [Fact]
    public void EmergencyStopAlwaysDeniesMotion() =>
        Assert.Equal("ESTOP_ACTIVE", new HardwarePermissionGate().EvaluateEmergencyStop().Code);

    [Fact]
    public void SignalLossRequiresStopAndDeniesMotion() =>
        Assert.Equal("SIGNAL_LOSS_STOP_REQUIRED",
            new HardwarePermissionGate().EvaluateSignalLoss(Ready()).Code);

    [Fact]
    public void NullSnapshotIsRejected() =>
        Assert.Throws<ArgumentNullException>(() => new HardwarePermissionGate().Evaluate(null!));
}
