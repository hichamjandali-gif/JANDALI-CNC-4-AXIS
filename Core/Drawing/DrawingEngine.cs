namespace JandaliCnc4Axis.Core.Drawing;

public readonly record struct Point2D(double X, double Y)
{
    public static Point2D operator +(Point2D left, Point2D right) => new(left.X + right.X, left.Y + right.Y);
    public static Point2D operator -(Point2D left, Point2D right) => new(left.X - right.X, left.Y - right.Y);
    public static Point2D operator *(Point2D point, double scale) => new(point.X * scale, point.Y * scale);
    public double DistanceTo(Point2D other) => Math.Sqrt(Math.Pow(X - other.X, 2) + Math.Pow(Y - other.Y, 2));
}

public enum DrawingShapeType { Line, Rectangle, Circle, Arc }

public sealed record DrawingShape(
    Guid Id,
    DrawingShapeType Type,
    Point2D Start,
    Point2D End,
    double RotationDegrees = 0,
    double SweepAngleDegrees = 90)
{
    public static DrawingShape Create(DrawingShapeType type, Point2D start, Point2D end) =>
        new(Guid.NewGuid(), type, start, end);

    public Point2D Center => Type is DrawingShapeType.Circle or DrawingShapeType.Arc
        ? Start
        : new Point2D((Start.X + End.X) / 2, (Start.Y + End.Y) / 2);

    public double Radius => Start.DistanceTo(End);

    public DrawingShape Move(Point2D delta) => this with { Start = Start + delta, End = End + delta };

    public DrawingShape Rotate(double degrees)
    {
        if (!double.IsFinite(degrees)) throw new ArgumentOutOfRangeException(nameof(degrees));
        if (Type == DrawingShapeType.Circle) return this;
        if (Type == DrawingShapeType.Arc) return this with { RotationDegrees = NormalizeAngle(RotationDegrees + degrees) };
        if (Type == DrawingShapeType.Rectangle) return this with { RotationDegrees = NormalizeAngle(RotationDegrees + degrees) };
        var pivot = Center;
        return this with
        {
            Start = RotatePoint(Start, pivot, degrees),
            End = RotatePoint(End, pivot, degrees),
            RotationDegrees = NormalizeAngle(RotationDegrees + degrees)
        };
    }

    public bool HitTest(Point2D point, double tolerance)
    {
        if (!double.IsFinite(tolerance) || tolerance < 0) return false;
        switch (Type)
        {
            case DrawingShapeType.Line:
                return DistanceToSegment(point, Start, End) <= tolerance;
            case DrawingShapeType.Rectangle:
            {
                var local = RotatePoint(point, Center, -RotationDegrees);
                var minX = Math.Min(Start.X, End.X) - tolerance;
                var maxX = Math.Max(Start.X, End.X) + tolerance;
                var minY = Math.Min(Start.Y, End.Y) - tolerance;
                var maxY = Math.Max(Start.Y, End.Y) + tolerance;
                return local.X >= minX && local.X <= maxX && local.Y >= minY && local.Y <= maxY;
            }
            case DrawingShapeType.Circle:
                return Math.Abs(point.DistanceTo(Start) - Radius) <= tolerance;
            case DrawingShapeType.Arc:
            {
                var distance = point.DistanceTo(Start);
                if (Math.Abs(distance - Radius) > tolerance) return false;
                var angle = NormalizeAngle(Math.Atan2(point.Y - Start.Y, point.X - Start.X) * 180 / Math.PI);
                var startAngle = NormalizeAngle(Math.Atan2(End.Y - Start.Y, End.X - Start.X) * 180 / Math.PI + RotationDegrees);
                var relative = NormalizeAngle(angle - startAngle);
                return relative <= SweepAngleDegrees + 0.0001;
            }
            default: return false;
        }
    }

    public static Point2D RotatePoint(Point2D point, Point2D pivot, double degrees)
    {
        var radians = degrees * Math.PI / 180;
        var dx = point.X - pivot.X;
        var dy = point.Y - pivot.Y;
        return new Point2D(pivot.X + dx * Math.Cos(radians) - dy * Math.Sin(radians),
            pivot.Y + dx * Math.Sin(radians) + dy * Math.Cos(radians));
    }

    public static double NormalizeAngle(double angle)
    {
        var normalized = angle % 360;
        return normalized < 0 ? normalized + 360 : normalized;
    }

    private static double DistanceToSegment(Point2D point, Point2D start, Point2D end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var lengthSquared = dx * dx + dy * dy;
        if (lengthSquared <= double.Epsilon) return point.DistanceTo(start);
        var t = Math.Clamp(((point.X - start.X) * dx + (point.Y - start.Y) * dy) / lengthSquared, 0, 1);
        return point.DistanceTo(new Point2D(start.X + t * dx, start.Y + t * dy));
    }
}

public sealed class DrawingDocument
{
    private readonly List<DrawingShape> _shapes = new();
    private readonly Stack<DrawingShape[]> _undo = new();
    private readonly Stack<DrawingShape[]> _redo = new();

    public IReadOnlyList<DrawingShape> Shapes => _shapes.AsReadOnly();
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Add(DrawingShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (!IsValidShape(shape)) throw new ArgumentException("Shape coordinates must be finite and have a non-zero size.", nameof(shape));
        if (_shapes.Any(existing => existing.Id == shape.Id)) throw new InvalidOperationException("Shape ID already exists.");
        SaveUndo();
        _shapes.Add(shape);
    }

    public bool Remove(Guid id)
    {
        var index = _shapes.FindIndex(shape => shape.Id == id);
        if (index < 0) return false;
        SaveUndo();
        _shapes.RemoveAt(index);
        return true;
    }

    public bool Move(Guid id, Point2D delta)
    {
        if (!double.IsFinite(delta.X) || !double.IsFinite(delta.Y)) return false;
        var index = _shapes.FindIndex(shape => shape.Id == id);
        if (index < 0) return false;
        SaveUndo();
        _shapes[index] = _shapes[index].Move(delta);
        return true;
    }

    public bool Rotate(Guid id, double degrees)
    {
        var index = _shapes.FindIndex(shape => shape.Id == id);
        if (index < 0 || !double.IsFinite(degrees)) return false;
        SaveUndo();
        _shapes[index] = _shapes[index].Rotate(degrees);
        return true;
    }

    public bool Undo()
    {
        if (!CanUndo) return false;
        _redo.Push(_shapes.ToArray());
        Restore(_undo.Pop());
        return true;
    }

    public bool Redo()
    {
        if (!CanRedo) return false;
        _undo.Push(_shapes.ToArray());
        Restore(_redo.Pop());
        return true;
    }

    private void SaveUndo()
    {
        _undo.Push(_shapes.ToArray());
        _redo.Clear();
    }

    private void Restore(IEnumerable<DrawingShape> snapshot)
    {
        _shapes.Clear();
        _shapes.AddRange(snapshot);
    }

    public void ReplaceAll(IEnumerable<DrawingShape> shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        var replacement = shapes.ToArray();
        if (replacement.Any(shape => shape is null || !IsValidShape(shape)))
            throw new ArgumentException("Project contains invalid drawing geometry.", nameof(shapes));
        if (replacement.Select(shape => shape.Id).Distinct().Count() != replacement.Length)
            throw new ArgumentException("Project contains duplicate shape IDs.", nameof(shapes));
        _shapes.Clear();
        _shapes.AddRange(replacement);
        _undo.Clear();
        _redo.Clear();
    }

    public void ScaleAll(double factor)
    {
        if (!double.IsFinite(factor) || factor <= 0)
            throw new ArgumentOutOfRangeException(nameof(factor));
        var scaled = _shapes.Select(shape => shape with
        {
            Start = shape.Start * factor,
            End = shape.End * factor
        }).ToArray();
        if (scaled.Any(shape => !IsValidShape(shape)))
            throw new InvalidOperationException("Unit conversion produced invalid geometry.");
        ReplaceAll(scaled);
    }

    public static bool IsValidShape(DrawingShape? shape) =>
        shape is not null && Enum.IsDefined(shape.Type) &&
        double.IsFinite(shape.Start.X) && double.IsFinite(shape.Start.Y) &&
        double.IsFinite(shape.End.X) && double.IsFinite(shape.End.Y) &&
        double.IsFinite(shape.RotationDegrees) && double.IsFinite(shape.SweepAngleDegrees) &&
        shape.Start.DistanceTo(shape.End) > 0 &&
        (shape.Type != DrawingShapeType.Arc || (shape.SweepAngleDegrees > 0 && shape.SweepAngleDegrees <= 360));
}

public sealed class ViewportTransform
{
    public double Scale { get; private set; } = 1;
    public Point2D Offset { get; private set; }

    public Point2D WorldToScreen(Point2D world, double width, double height) =>
        new(width / 2 + Offset.X + world.X * Scale, height / 2 + Offset.Y - world.Y * Scale);

    public Point2D ScreenToWorld(Point2D screen, double width, double height) =>
        new((screen.X - width / 2 - Offset.X) / Scale, (height / 2 + Offset.Y - screen.Y) / Scale);

    public void Pan(Point2D screenDelta)
    {
        if (!double.IsFinite(screenDelta.X) || !double.IsFinite(screenDelta.Y)) return;
        Offset += screenDelta;
    }

    public void ZoomAt(Point2D screenAnchor, double factor, double width, double height)
    {
        if (!double.IsFinite(factor) || factor <= 0 || !double.IsFinite(width) || !double.IsFinite(height)) return;
        var worldAnchor = ScreenToWorld(screenAnchor, width, height);
        Scale = Math.Clamp(Scale * factor, 0.05, 100);
        var projected = WorldToScreen(worldAnchor, width, height);
        Offset += new Point2D(screenAnchor.X - projected.X, screenAnchor.Y - projected.Y);
    }

    public void Reset()
    {
        Scale = 1;
        Offset = new Point2D(0, 0);
    }
}

public static class SnapEngine
{
    public static Point2D SnapToGrid(Point2D point, double gridSpacing, bool enabled)
    {
        if (!enabled) return point;
        if (!double.IsFinite(gridSpacing) || gridSpacing <= 0)
            throw new ArgumentOutOfRangeException(nameof(gridSpacing));
        return new Point2D(Math.Round(point.X / gridSpacing, MidpointRounding.AwayFromZero) * gridSpacing,
            Math.Round(point.Y / gridSpacing, MidpointRounding.AwayFromZero) * gridSpacing);
    }
}
