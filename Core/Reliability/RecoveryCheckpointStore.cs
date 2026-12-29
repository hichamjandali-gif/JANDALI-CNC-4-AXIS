using System.IO;
using System.Text.Json;

namespace JandaliCnc4Axis.Core.Reliability;

public sealed record RecoveryCheckpoint(int SchemaVersion, DateTimeOffset SavedAtUtc, string JobId,
    string JobFingerprint, string? ActiveWorkOffset, IReadOnlyDictionary<string, double> MachinePositions,
    int LastCompletedBlock, bool WasPaused);

public sealed record RecoveryDecision(bool CheckpointValid, bool RequiresOperatorReview,
    bool MotionResumeAllowed, string Code, string Message, RecoveryCheckpoint? Checkpoint);

public sealed class RecoveryCheckpointStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public void Save(string path, RecoveryCheckpoint checkpoint)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        Validate(checkpoint);
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var temp = full + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(checkpoint, JsonOptions));
        if (File.Exists(full)) File.Replace(temp, full, full + ".bak", true);
        else File.Move(temp, full);
    }

    public RecoveryDecision LoadForReview(string path, string expectedJobFingerprint)
    {
        if (!File.Exists(path))
            return new(false, true, false, "CHECKPOINT_NOT_FOUND", "No recovery checkpoint exists.", null);
        try
        {
            var checkpoint = JsonSerializer.Deserialize<RecoveryCheckpoint>(File.ReadAllText(path), JsonOptions);
            if (checkpoint is null) return Invalid("CHECKPOINT_EMPTY");
            Validate(checkpoint);
            if (!string.Equals(checkpoint.JobFingerprint, expectedJobFingerprint, StringComparison.Ordinal))
                return new(false, true, false, "JOB_FINGERPRINT_MISMATCH", "Checkpoint belongs to a different job; automatic recovery is denied.", checkpoint);
            return new(true, true, false, "REVIEW_REQUIRED", "State restored for inspection only. Operator must inspect the machine and explicitly restart from a safe point; motion is never resumed automatically.", checkpoint);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return Invalid("CHECKPOINT_INVALID: " + ex.GetType().Name);
        }
    }

    private static void Validate(RecoveryCheckpoint c)
    {
        if (c.SchemaVersion != 1 || string.IsNullOrWhiteSpace(c.JobId) || string.IsNullOrWhiteSpace(c.JobFingerprint) ||
            c.LastCompletedBlock < 0 || c.MachinePositions.Any(x => string.IsNullOrWhiteSpace(x.Key) || !double.IsFinite(x.Value)))
            throw new ArgumentException("Recovery checkpoint is invalid.");
    }

    private static RecoveryDecision Invalid(string code) =>
        new(false, true, false, code, "Checkpoint is invalid or unreadable; motion remains inhibited.", null);
}
