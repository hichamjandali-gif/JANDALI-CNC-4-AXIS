using JandaliCnc4Axis.Core.Drawing;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class DrawingEngineTests
{
    [Fact]
    public void ViewportTransform_RoundTripsWorldAndScreenCoordinates()
    {
        var viewport = new ViewportTransform();
        viewport.Pan(new Point2D(37, -22));
        viewport.ZoomAt(new Point2D(220, 160), 1.8, 800, 600);
        var world = new Point2D(12.5, -8.25);
        var screen = viewport.WorldToScreen(world, 800, 600);
        var actual = viewport.ScreenToWorld(screen, 800, 600);
        Assert.Equal(world.X, actual.X, 9);
        Assert.Equal(world.Y, actual.Y, 9);
    }

    [Fact]
    public void ViewportTransform_ZoomAtKeepsWorldPointUnderCursor()
    {
        var viewport = new ViewportTransform();
        var cursor = new Point2D(125, 245);
        var before = viewport.ScreenToWorld(cursor, 800, 600);
        viewport.ZoomAt(cursor, 2, 800, 600);
        var after = viewport.ScreenToWorld(cursor, 800, 600);
        Assert.Equal(before.X, after.X, 10);
        Assert.Equal(before.Y, after.Y, 10);
    }

    [Fact]
    public void ViewportTransform_ClampsScaleToSafeRange()
    {
        var viewport = new ViewportTransform();
        viewport.ZoomAt(new Point2D(0, 0), 10000, 800, 600);
        Assert.Equal(100, viewport.Scale);
        viewport.ZoomAt(new Point2D(0, 0), 0.00001, 800, 600);
        Assert.Equal(0.05, viewport.Scale);
    }

    [Fact]
    public void SnapEngine_SnapsPositiveAndNegativeCoordinates()
    {
        Assert.Equal(new Point2D(10, -10), SnapEngine.SnapToGrid(new Point2D(12.4, -7.6), 5, true));
        Assert.Equal(new Point2D(12.4, -7.6), SnapEngine.SnapToGrid(new Point2D(12.4, -7.6), 5, false));
    }

    [Fact]
    public void SnapEngine_RejectsInvalidGridSpacingWhenEnabled()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SnapEngine.SnapToGrid(new Point2D(1, 2), 0, true));
    }

    [Fact]
    public void DrawingDocument_AddMoveRotateDeleteAndHitTest()
    {
        var document = new DrawingDocument();
        var line = DrawingShape.Create(DrawingShapeType.Line, new Point2D(0, 0), new Point2D(20, 0));
        document.Add(line);
        Assert.Single(document.Shapes);
        Assert.True(document.Shapes[0].HitTest(new Point2D(10, 1), 2));
        Assert.True(document.Move(line.Id, new Point2D(5, 4)));
        Assert.Equal(new Point2D(5, 4), document.Shapes[0].Start);
        Assert.True(document.Rotate(line.Id, 90));
        Assert.Equal(90, document.Shapes[0].RotationDegrees);
        Assert.True(document.Remove(line.Id));
        Assert.Empty(document.Shapes);
    }

    [Fact]
    public void DrawingDocument_UndoRedoRestoresCompleteSnapshots()
    {
        var document = new DrawingDocument();
        var rectangle = DrawingShape.Create(DrawingShapeType.Rectangle, new Point2D(0, 0), new Point2D(10, 5));
        document.Add(rectangle);
        document.Move(rectangle.Id, new Point2D(2, 3));
        Assert.Equal(new Point2D(2, 3), document.Shapes[0].Start);
        Assert.True(document.Undo());
        Assert.Equal(new Point2D(0, 0), document.Shapes[0].Start);
        Assert.True(document.Undo());
        Assert.Empty(document.Shapes);
        Assert.True(document.Redo());
        Assert.Single(document.Shapes);
        Assert.True(document.Redo());
        Assert.Equal(new Point2D(2, 3), document.Shapes[0].Start);
    }

    [Fact]
    public void DrawingDocument_NewEditClearsRedoHistory()
    {
        var document = new DrawingDocument();
        var first = DrawingShape.Create(DrawingShapeType.Circle, new Point2D(0, 0), new Point2D(5, 0));
        document.Add(first);
        document.Undo();
        document.Add(DrawingShape.Create(DrawingShapeType.Arc, new Point2D(1, 1), new Point2D(2, 1)));
        Assert.False(document.CanRedo);
    }

    [Fact]
    public void DrawingDocument_RejectsZeroSizeAndNonFiniteShapes()
    {
        var document = new DrawingDocument();
        Assert.Throws<ArgumentException>(() => document.Add(DrawingShape.Create(
            DrawingShapeType.Line, new Point2D(1, 1), new Point2D(1, 1))));
        Assert.Throws<ArgumentException>(() => document.Add(DrawingShape.Create(
            DrawingShapeType.Circle, new Point2D(double.NaN, 0), new Point2D(1, 0))));
    }

    [Fact]
    public void DrawingShape_RotatesLineAroundItsMidpoint()
    {
        var line = DrawingShape.Create(DrawingShapeType.Line, new Point2D(0, 0), new Point2D(10, 0));
        var rotated = line.Rotate(90);
        Assert.Equal(5, rotated.Start.X, 8);
        Assert.Equal(-5, rotated.Start.Y, 8);
        Assert.Equal(5, rotated.End.X, 8);
        Assert.Equal(5, rotated.End.Y, 8);
    }
}
