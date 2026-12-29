namespace JandaliCnc4Axis.Core.Reliability;

public enum ReliabilityRunState { Idle, Running, Paused, Alarmed, Disconnected, PowerInterrupted, Completed }
public enum ReliabilityFault { None, Alarm, ConnectionLost, PowerLoss }

/// <summary>Deterministic software-only job lifecycle simulator. It never talks to a controller.</summary>
public sealed class ReliabilitySimulation
{
    public ReliabilityRunState State { get; private set; } = ReliabilityRunState.Idle;
    public int CompletedBlocks { get; private set; }
    public string? LastFault { get; private set; }

    public void Start(int totalBlocks)
    {
        if (totalBlocks <= 0) throw new ArgumentOutOfRangeException(nameof(totalBlocks));
        if (State is not (ReliabilityRunState.Idle or ReliabilityRunState.Completed))
            throw new InvalidOperationException("A simulation is already active or faulted.");
        CompletedBlocks = 0;
        LastFault = null;
        State = ReliabilityRunState.Running;
        _totalBlocks = totalBlocks;
    }

    private int _totalBlocks;

    public void ExecuteSyntheticBlocks(int count)
    {
        Require(ReliabilityRunState.Running);
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        CompletedBlocks = Math.Min(_totalBlocks, checked(CompletedBlocks + count));
        if (CompletedBlocks == _totalBlocks) State = ReliabilityRunState.Completed;
    }

    public void Pause() { Require(ReliabilityRunState.Running); State = ReliabilityRunState.Paused; }
    public void ResumeAfterOperatorConfirmation() { Require(ReliabilityRunState.Paused); State = ReliabilityRunState.Running; }
    public void TriggerAlarm() => Fault(ReliabilityRunState.Alarmed, "ALARM");
    public void LoseConnection() => Fault(ReliabilityRunState.Disconnected, "CONNECTION_LOST");
    public void InterruptPower() => Fault(ReliabilityRunState.PowerInterrupted, "POWER_LOSS");

    public void ResetToIdleAfterInspection()
    {
        if (State is not (ReliabilityRunState.Alarmed or ReliabilityRunState.Disconnected or ReliabilityRunState.PowerInterrupted))
            throw new InvalidOperationException("Inspection reset is only valid after a fault.");
        State = ReliabilityRunState.Idle;
    }

    private void Fault(ReliabilityRunState state, string code)
    {
        Require(ReliabilityRunState.Running);
        State = state;
        LastFault = code;
    }

    private void Require(ReliabilityRunState expected)
    {
        if (State != expected) throw new InvalidOperationException($"Expected {expected}, current state is {State}.");
    }
}
