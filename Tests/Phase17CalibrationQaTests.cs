using JandaliCnc4Axis.Core.Calibration;
using JandaliCnc4Axis.Core.Coordinates;
using JandaliCnc4Axis.Core.Diagnostics;
using JandaliCnc4Axis.Core.Reliability;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class Phase17CalibrationQaTests
{
    private static AxisCalibrationConfig Linear(CalibratedAxis axis = CalibratedAxis.X) =>
        new(axis, AxisKind.Linear, 200, 16, 1, 2, AxisDirection.Positive, 0.1, 0, 100);

    [Fact]
    public void ComputesLinearStepsPerMillimeter() =>
        Assert.Equal(1600, new CalibrationEngine().CalculateStepsPerUnit(Linear()), 8);

    [Fact]
    public void ComputesRotaryStepsPerDegree()
    {
        var config = new AxisCalibrationConfig(CalibratedAxis.A, AxisKind.Rotary,
            200, 8, 3, 360, AxisDirection.Negative, 0, -180, 180);
        Assert.Equal(13.33333333, new CalibrationEngine().CalculateStepsPerUnit(config), 6);
    }

    [Fact]
    public void AppliesDirectionAndRoundingToStepTarget()
    {
        var config = Linear() with { Direction = AxisDirection.Negative };
        var result = new CalibrationEngine().CalculateTarget(config, 10, 0);
        Assert.True(result.Accepted);
        Assert.Equal(-16000, result.TargetSteps);
    }

    [Fact]
    public void AppliesBacklashOnlyAfterDirectionReversal()
    {
        var engine = new CalibrationEngine();
        var config = Linear();
        Assert.Equal(16000, engine.CalculateTarget(config, 10, 0).TargetSteps);
        var reversed = engine.CalculateTarget(config, 9, 10);
        Assert.True(reversed.Accepted);
        Assert.Equal(14240, reversed.TargetSteps);
        Assert.Equal(8.9, reversed.CompensatedPosition, 8);
    }

    [Fact]
    public void RejectsInvalidCalibrationAndSoftLimit()
    {
        Assert.Throws<ArgumentException>(() => new CalibrationEngine().CalculateStepsPerUnit(Linear() with { Microsteps = 0 }));
        var result = new CalibrationEngine().CalculateTarget(Linear(), 101, 0);
        Assert.False(result.Accepted);
        Assert.Equal("SOFT_LIMIT", result.Code);
    }

    [Fact]
    public void RejectsBacklashCorrectionThatWouldCrossTravelLimit()
    {
        var engine = new CalibrationEngine();
        var config = Linear() with { Backlash = 0.5 };
        engine.CalculateTarget(config, 1, 0);
        var result = engine.CalculateTarget(config, 0, 1);
        Assert.False(result.Accepted);
        Assert.Equal("BACKLASH_EXCEEDS_TRAVEL", result.Code);
    }

    [Fact]
    public void WorkOffsetsG54ThroughG59AreIndependentAndApplied()
    {
        var table = new WorkOffsetTable();
        foreach (var system in Enum.GetValues<WorkCoordinateSystem>())
            table.Set(system, new WorkOffset((int)system - (int)WorkCoordinateSystem.G54 + 1, 2, 3, 4));
        Assert.Equal(new WorkOffset(11, 22, 33, 44),
            table.ProgramToMachine(WorkCoordinateSystem.G54, new WorkOffset(10, 20, 30, 40)));
        Assert.NotEqual(table.Get(WorkCoordinateSystem.G54), table.Get(WorkCoordinateSystem.G59));
    }

    [Fact]
    public void RejectsNonFiniteWorkOffset()
    {
        var table = new WorkOffsetTable();
        Assert.Throws<ArgumentException>(() => table.Set(WorkCoordinateSystem.G54, new WorkOffset(double.NaN, 0, 0, 0)));
    }

    [Fact]
    public void HomingRepeatabilityPassesWithinTolerance()
    {
        var result = HomingRepeatability.Evaluate(new[] { 0.001, 0.002, 0.0015 }, 0.002);
        Assert.True(result.Passed);
        Assert.Equal(0.001, result.Range, 8);
    }

    [Fact]
    public void HomingRepeatabilityFailsOutsideTolerance() =>
        Assert.False(HomingRepeatability.Evaluate(new[] { 0d, 0.02, 0.01 }, 0.005).Passed);

    [Fact]
    public void JsonLineDiagnosticsWritesStructuredEvents()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".jsonl");
        try
        {
            using (var sink = new JsonLineDiagnosticsSink(path))
                sink.Write(new DiagnosticEvent(DateTimeOffset.UtcNow, DiagnosticLevel.Warning, "SIM_TEST", "test event"));
            var line = File.ReadAllText(path);
            Assert.Contains("\"SIM_TEST\"", line);
            Assert.Contains("\"Warning\"", line);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void LongRunningSimulationCompletesSyntheticWorkload()
    {
        var sim = new ReliabilitySimulation();
        sim.Start(100_000);
        for (var i = 0; i < 100; i++) sim.ExecuteSyntheticBlocks(1000);
        Assert.Equal(ReliabilityRunState.Completed, sim.State);
        Assert.Equal(100_000, sim.CompletedBlocks);
    }

    [Fact]
    public void PauseRequiresExplicitResumeAndCompletes()
    {
        var sim = new ReliabilitySimulation();
        sim.Start(10);
        sim.ExecuteSyntheticBlocks(4);
        sim.Pause();
        Assert.Throws<InvalidOperationException>(() => sim.ExecuteSyntheticBlocks(1));
        sim.ResumeAfterOperatorConfirmation();
        sim.ExecuteSyntheticBlocks(6);
        Assert.Equal(ReliabilityRunState.Completed, sim.State);
    }

    [Theory]
    [InlineData(ReliabilityRunState.Alarmed, "ALARM")]
    [InlineData(ReliabilityRunState.Disconnected, "CONNECTION_LOST")]
    [InlineData(ReliabilityRunState.PowerInterrupted, "POWER_LOSS")]
    public void FaultStopsSimulationAndRequiresInspectionReset(ReliabilityRunState expected, string code)
    {
        var sim = new ReliabilitySimulation();
        sim.Start(20);
        sim.ExecuteSyntheticBlocks(3);
        if (expected == ReliabilityRunState.Alarmed) sim.TriggerAlarm();
        if (expected == ReliabilityRunState.Disconnected) sim.LoseConnection();
        if (expected == ReliabilityRunState.PowerInterrupted) sim.InterruptPower();
        Assert.Equal(expected, sim.State);
        Assert.Equal(code, sim.LastFault);
        Assert.Throws<InvalidOperationException>(() => sim.ExecuteSyntheticBlocks(1));
        sim.ResetToIdleAfterInspection();
        Assert.Equal(ReliabilityRunState.Idle, sim.State);
    }

    [Fact]
    public void RecoveryCheckpointNeverAutomaticallyResumesMotion()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var store = new RecoveryCheckpointStore();
            store.Save(path, new RecoveryCheckpoint(1, DateTimeOffset.UtcNow, "job-1", "sha256-job",
                "G55", new Dictionary<string, double> { ["X"] = 12.5, ["Y"] = 3 }, 42, true));
            var decision = store.LoadForReview(path, "sha256-job");
            Assert.True(decision.CheckpointValid);
            Assert.True(decision.RequiresOperatorReview);
            Assert.False(decision.MotionResumeAllowed);
            Assert.Equal(42, decision.Checkpoint!.LastCompletedBlock);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
            if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
        }
    }

    [Fact]
    public void RecoveryRejectsDifferentJobFingerprint()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var store = new RecoveryCheckpointStore();
            store.Save(path, new RecoveryCheckpoint(1, DateTimeOffset.UtcNow, "job-1", "original",
                null, new Dictionary<string, double>(), 0, false));
            var result = store.LoadForReview(path, "different");
            Assert.False(result.CheckpointValid);
            Assert.False(result.MotionResumeAllowed);
            Assert.Equal("JOB_FINGERPRINT_MISMATCH", result.Code);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
