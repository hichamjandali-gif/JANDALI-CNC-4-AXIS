using JandaliCnc4Axis.Core.Projects;

namespace JandaliCnc4Axis.Core.Cam;

/// <summary>A bounded, frame-sampled linear piece of a cutter/holder swept envelope.</summary>
public sealed record ToolpathSweptVolumeSegment(
    Guid OperationId, Guid ToolId, int SegmentIndex, ToolpathMoveKind MoveKind,
    ToolpathPosition Start, ToolpathPosition End);

public sealed record ToolpathSweptVolumeResult(
    IReadOnlyList<ToolpathSweptVolumeSegment> Segments,
    bool IsSupported,
    bool IsTruncated,
    string? Message);

/// <summary>
/// Converts the exact Phase 11 simulation frames into short linear sweep intervals.
/// Arc motion is represented by the simulator's interpolated arc frames, never by its chord.
/// A-axis motion is intentionally rejected by this XYZ-only viewport preview.
/// </summary>
public static class ToolpathSweptVolumeBuilder
{
    public const int MaximumPreviewSegments = 3000;
    private const double Epsilon = 1e-8;

    public static ToolpathSweptVolumeResult Build(ProjectDocument? project,
        IReadOnlyList<GeneratedOperationToolpath>? toolpaths, ToolpathSimulationResult? simulation)
    {
        if (project is null || toolpaths is null || simulation is null)
            return Unsupported("Project, toolpaths and a simulation result are required.");
        if (simulation.Verification.HasErrors)
            return Unsupported("Swept-volume preview is blocked by simulation errors.");
        if (toolpaths.SelectMany(path => path.Moves).Any(move =>
                move.Position.A is double a && Math.Abs(a) > Epsilon) ||
            simulation.Frames.Any(frame => frame.Position.A is double a && Math.Abs(a) > Epsilon))
            return Unsupported("A-axis motion is excluded from the XYZ swept-volume preview.");

        var operations = project.Operations.GroupBy(operation => operation.Id)
            .ToDictionary(group => group.Key, group => group.First());
        var tools = project.Tools.GroupBy(tool => tool.Id)
            .ToDictionary(group => group.Key, group => group.First());
        var framesBySegment = simulation.Frames
            .GroupBy(frame => (frame.OperationId, frame.SegmentIndex))
            .ToDictionary(group => group.Key, group => group.OrderBy(frame => frame.StepIndex).ToArray());
        var result = new List<ToolpathSweptVolumeSegment>();

        foreach (var path in toolpaths)
        {
            if (!operations.TryGetValue(path.OperationId, out var operation) ||
                operation.ToolId is not Guid toolId || !tools.ContainsKey(toolId))
                continue;

            for (var moveIndex = 1; moveIndex < path.Moves.Count; moveIndex++)
            {
                if (!framesBySegment.TryGetValue((path.OperationId, moveIndex), out var frames) ||
                    frames.Length == 0)
                    continue;

                var previous = path.Moves[moveIndex - 1].Position;
                var kind = path.Moves[moveIndex].Kind;
                foreach (var frame in frames)
                {
                    var current = frame.Position;
                    if (DistanceSquared(previous, current) > Epsilon * Epsilon)
                    {
                        if (result.Count >= MaximumPreviewSegments)
                            return new(result, true, true,
                                $"Swept-volume preview was bounded at {MaximumPreviewSegments} intervals.");
                        result.Add(new ToolpathSweptVolumeSegment(path.OperationId, toolId,
                            moveIndex, kind, previous, current));
                    }
                    previous = current;
                }
            }
        }

        return new(result, true, false, null);
    }

    private static ToolpathSweptVolumeResult Unsupported(string message) =>
        new(Array.Empty<ToolpathSweptVolumeSegment>(), false, false, message);

    private static double DistanceSquared(ToolpathPosition a, ToolpathPosition b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;
        return dx * dx + dy * dy + dz * dz;
    }
}
