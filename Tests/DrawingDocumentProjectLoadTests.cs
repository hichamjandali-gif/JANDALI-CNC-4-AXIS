using JandaliCnc4Axis.Core.Drawing;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class DrawingDocumentProjectLoadTests
{
    [Fact]
    public void ReplaceAll_ReplacesGeometryAndClearsUndoHistory()
    {
        var document = new DrawingDocument();
        document.Add(DrawingShape.Create(DrawingShapeType.Line, new Point2D(0, 0), new Point2D(1, 0)));
        var loaded = DrawingShape.Create(DrawingShapeType.Circle, new Point2D(4, 4), new Point2D(6, 4));

        document.ReplaceAll(new[] { loaded });

        Assert.Single(document.Shapes);
        Assert.Equal(loaded, document.Shapes[0]);
        Assert.False(document.CanUndo);
        Assert.False(document.CanRedo);
    }

    [Fact]
    public void ReplaceAll_RejectsInvalidOrDuplicateGeometryWithoutChangingDocument()
    {
        var document = new DrawingDocument();
        var original = DrawingShape.Create(DrawingShapeType.Line, new Point2D(0, 0), new Point2D(5, 0));
        document.Add(original);
        var invalid = DrawingShape.Create(DrawingShapeType.Circle, new Point2D(2, 2), new Point2D(2, 2));

        Assert.Throws<ArgumentException>(() => document.ReplaceAll(new[] { invalid }));
        Assert.Throws<ArgumentException>(() => document.ReplaceAll(new DrawingShape[] { null! }));
        Assert.Throws<ArgumentException>(() => document.ReplaceAll(new[] { original, original }));
        Assert.Single(document.Shapes);
        Assert.Equal(original, document.Shapes[0]);
        Assert.True(document.CanUndo);
    }
}
