using JandaliCnc4Axis.Core.Machine;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class MotionOwnershipArbiterTests
{
    [Fact]
    public void AllowsOnlyOneOwnerAndRejectsConflictingSources()
    {
        var arbiter = new MotionOwnershipArbiter();

        Assert.Equal(MotionOwnershipResult.Acquired,
            arbiter.TryAcquire(SimulationMotionOwner.Program));
        Assert.Equal(MotionOwnershipResult.AlreadyOwned,
            arbiter.TryAcquire(SimulationMotionOwner.Program));
        Assert.Equal(MotionOwnershipResult.Busy,
            arbiter.TryAcquire(SimulationMotionOwner.Mdi));
        Assert.Equal(MotionOwnershipResult.Busy,
            arbiter.TryAcquire(SimulationMotionOwner.Jog));
        Assert.Equal(SimulationMotionOwner.Program, arbiter.Snapshot.Owner);
    }

    [Fact]
    public void ReleaseRequiresTheCurrentOwnerAndDoesNotTransferOwnership()
    {
        var arbiter = new MotionOwnershipArbiter();
        Assert.Equal(MotionOwnershipResult.Acquired,
            arbiter.TryAcquire(SimulationMotionOwner.Jog));

        Assert.Equal(MotionOwnershipResult.NotOwner,
            arbiter.Release(SimulationMotionOwner.Mpg));
        Assert.Equal(SimulationMotionOwner.Jog, arbiter.Snapshot.Owner);

        Assert.Equal(MotionOwnershipResult.Released,
            arbiter.Release(SimulationMotionOwner.Jog));
        Assert.Equal(SimulationMotionOwner.None, arbiter.Snapshot.Owner);
        Assert.Equal(MotionOwnershipResult.Acquired,
            arbiter.TryAcquire(SimulationMotionOwner.Mpg));
    }

    [Fact]
    public void RejectsNoneFaultedAndUnknownOwners()
    {
        var arbiter = new MotionOwnershipArbiter();
        Assert.Equal(MotionOwnershipResult.InvalidOwner,
            arbiter.TryAcquire(SimulationMotionOwner.None));
        Assert.Equal(MotionOwnershipResult.InvalidOwner,
            arbiter.TryAcquire(SimulationMotionOwner.Faulted));
        Assert.Equal(MotionOwnershipResult.InvalidOwner,
            arbiter.TryAcquire((SimulationMotionOwner)999));
        Assert.Equal(SimulationMotionOwner.None, arbiter.Snapshot.Owner);
    }

    [Fact]
    public void StopReleasesActiveOwnerButCannotClearLatchedFault()
    {
        var arbiter = new MotionOwnershipArbiter();
        Assert.Equal(MotionOwnershipResult.Acquired,
            arbiter.TryAcquire(SimulationMotionOwner.Mdi));
        Assert.Equal(MotionOwnershipResult.Released, arbiter.StopActive());
        Assert.Equal(SimulationMotionOwner.None, arbiter.Snapshot.Owner);

        Assert.Equal(MotionOwnershipResult.Acquired,
            arbiter.TryAcquire(SimulationMotionOwner.Jog));
        Assert.Equal(MotionOwnershipResult.Faulted, arbiter.LatchFault("LIMIT_X_MIN"));
        Assert.Equal(SimulationMotionOwner.Faulted, arbiter.Snapshot.Owner);
        Assert.Equal("LIMIT_X_MIN", arbiter.Snapshot.FaultCode);
        Assert.Equal(MotionOwnershipResult.Faulted, arbiter.StopActive());
        Assert.Equal(MotionOwnershipResult.Faulted,
            arbiter.TryAcquire(SimulationMotionOwner.Program));
    }

    [Fact]
    public void FaultResetRequiresExplicitlyClearInterlocks()
    {
        var arbiter = new MotionOwnershipArbiter();
        arbiter.LatchFault("HOMING_ABORTED");

        Assert.Equal(MotionOwnershipResult.ResetRejected, arbiter.TryResetFault(false));
        Assert.Equal(SimulationMotionOwner.Faulted, arbiter.Snapshot.Owner);

        Assert.Equal(MotionOwnershipResult.Released, arbiter.TryResetFault(true));
        Assert.Equal(SimulationMotionOwner.None, arbiter.Snapshot.Owner);
        Assert.Null(arbiter.Snapshot.FaultCode);
    }

    [Fact]
    public async Task ConcurrentAcquisitionHasExactlyOneWinner()
    {
        var arbiter = new MotionOwnershipArbiter();
        var owners = new[]
        {
            SimulationMotionOwner.Program,
            SimulationMotionOwner.Mdi,
            SimulationMotionOwner.Jog,
            SimulationMotionOwner.Mpg,
            SimulationMotionOwner.Homing
        };

        var results = await Task.WhenAll(owners.Select(owner =>
            Task.Run(() => arbiter.TryAcquire(owner))));

        Assert.Single(results.Where(result => result == MotionOwnershipResult.Acquired));
        Assert.Equal(4, results.Count(result => result == MotionOwnershipResult.Busy));
        Assert.Equal(1, results.Count(result => result == MotionOwnershipResult.Acquired));
        Assert.Contains(arbiter.Snapshot.Owner, owners);
    }
}
