namespace JandaliCnc4Axis.Core.Machine;

/// <summary>Exclusive owner of simulated motion requests. This type has no hardware dependencies.</summary>
public enum SimulationMotionOwner
{
    None,
    Program,
    Mdi,
    Jog,
    Mpg,
    Homing,
    Faulted
}

public enum MotionOwnershipResult
{
    Acquired,
    AlreadyOwned,
    Released,
    Busy,
    Faulted,
    InvalidOwner,
    NotOwner,
    ResetRejected
}

public sealed record MotionOwnershipSnapshot(
    SimulationMotionOwner Owner,
    string? FaultCode,
    long Revision);

/// <summary>
/// Thread-safe, fail-closed arbitration for all simulated motion sources.
/// It never queues or silently transfers ownership.
/// </summary>
public sealed class MotionOwnershipArbiter
{
    private readonly object _sync = new();
    private SimulationMotionOwner _owner;
    private string? _faultCode;
    private long _revision;

    public MotionOwnershipSnapshot Snapshot
    {
        get
        {
            lock (_sync)
                return new MotionOwnershipSnapshot(_owner, _faultCode, _revision);
        }
    }

    public MotionOwnershipResult TryAcquire(SimulationMotionOwner requested)
    {
        if (requested is SimulationMotionOwner.None or SimulationMotionOwner.Faulted ||
            !Enum.IsDefined(requested))
            return MotionOwnershipResult.InvalidOwner;

        lock (_sync)
        {
            if (_owner == SimulationMotionOwner.Faulted)
                return MotionOwnershipResult.Faulted;
            if (_owner == requested)
                return MotionOwnershipResult.AlreadyOwned;
            if (_owner != SimulationMotionOwner.None)
                return MotionOwnershipResult.Busy;

            _owner = requested;
            _revision++;
            return MotionOwnershipResult.Acquired;
        }
    }

    public MotionOwnershipResult Release(SimulationMotionOwner requester)
    {
        if (requester is SimulationMotionOwner.None or SimulationMotionOwner.Faulted ||
            !Enum.IsDefined(requester))
            return MotionOwnershipResult.InvalidOwner;

        lock (_sync)
        {
            if (_owner == SimulationMotionOwner.Faulted)
                return MotionOwnershipResult.Faulted;
            if (_owner != requester)
                return MotionOwnershipResult.NotOwner;

            _owner = SimulationMotionOwner.None;
            _revision++;
            return MotionOwnershipResult.Released;
        }
    }

    /// <summary>Terminates the current simulated owner without clearing a latched fault.</summary>
    public MotionOwnershipResult StopActive()
    {
        lock (_sync)
        {
            if (_owner == SimulationMotionOwner.Faulted)
                return MotionOwnershipResult.Faulted;
            if (_owner == SimulationMotionOwner.None)
                return MotionOwnershipResult.NotOwner;

            _owner = SimulationMotionOwner.None;
            _revision++;
            return MotionOwnershipResult.Released;
        }
    }

    public MotionOwnershipResult LatchFault(string faultCode)
    {
        if (string.IsNullOrWhiteSpace(faultCode))
            throw new ArgumentException("A fault code is required.", nameof(faultCode));

        lock (_sync)
        {
            if (_owner == SimulationMotionOwner.Faulted)
                return MotionOwnershipResult.Faulted;
            _owner = SimulationMotionOwner.Faulted;
            _faultCode = faultCode.Trim();
            _revision++;
            return MotionOwnershipResult.Faulted;
        }
    }

    /// <summary>Only an explicit reset with independently verified safe virtual inputs can clear the fault.</summary>
    public MotionOwnershipResult TryResetFault(bool allInterlocksClear)
    {
        lock (_sync)
        {
            if (_owner != SimulationMotionOwner.Faulted)
                return MotionOwnershipResult.ResetRejected;
            if (!allInterlocksClear)
                return MotionOwnershipResult.ResetRejected;

            _owner = SimulationMotionOwner.None;
            _faultCode = null;
            _revision++;
            return MotionOwnershipResult.Released;
        }
    }
}
