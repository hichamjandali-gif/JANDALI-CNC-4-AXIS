using JandaliCnc4Axis.Core.Cam;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class ExternalGCodeParserTests
{
    [Fact]
    public void ImportsCommonCamFormattingWithCommentsSequenceNumbersAndModalWords()
    {
        const string code = """
            %
            (Fusion 360 / ArtCAM style header)
            N10 G21 G90 G17
            N20 G0 X0 Y0 Z5
            N30 S12000 M3
            N40 G1 X20.5 Y0 F800
            N50 G1 Y10
            N60 M5
            N70 M30
            %
            """;

        var result = ExternalGCodeParser.Parse(code, "sample.tap");

        Assert.True(result.IsValid, string.Join(" | ", result.Errors.Select(x => x.Message)));
        Assert.Equal(3, result.Moves.Count);
        Assert.Equal(ToolpathMoveKind.Rapid, result.Moves[0].Kind);
        Assert.Equal(20.5, result.Moves[1].End.X, 3);
        Assert.Equal(10, result.Moves[2].End.Y, 3);
        Assert.Equal(800, result.Moves[2].FeedRate, 3);
        Assert.Contains(result.Lines, line => line.LineNumber == 4 && line.MoveIndex == 0);
    }

    [Fact]
    public void ConvertsIncrementalInchCoordinatesAndFeedToMillimeters()
    {
        const string code = """
            G20 G91
            G0 X1 Y0 Z0
            F10
            G1 X1
            M30
            """;

        var result = ExternalGCodeParser.Parse(code);

        Assert.True(result.IsValid);
        Assert.Equal(25.4, result.Moves[0].End.X, 3);
        Assert.Equal(50.8, result.Moves[1].End.X, 3);
        Assert.Equal(254, result.Moves[1].FeedRate, 3);
        Assert.True(result.UsesInches);
    }

    [Fact]
    public void TessellatesIJKAndRadiusArcsIntoConnectedLinearPreviewSegments()
    {
        const string ijk = """
            G21 G90
            G0 X10 Y0 Z0
            G2 X0 Y10 I-10 J0 F200
            M30
            """;
        const string radius = """
            G21 G90
            G0 X10 Y0
            G3 X0 Y10 R10 F200
            M30
            """;

        var centerArc = ExternalGCodeParser.Parse(ijk, maximumArcStepDegrees: 5);
        var radiusArc = ExternalGCodeParser.Parse(radius, maximumArcStepDegrees: 5);

        Assert.True(centerArc.IsValid, string.Join(" | ", centerArc.Errors.Select(x => x.Message)));
        Assert.True(radiusArc.IsValid, string.Join(" | ", radiusArc.Errors.Select(x => x.Message)));
        Assert.True(centerArc.Moves.Count > 10);
        Assert.True(radiusArc.Moves.Count > 10);
        Assert.Equal(centerArc.Moves[0].End, centerArc.Moves[1].Start);
        Assert.Equal(0, centerArc.Moves[^1].End.X, 3);
        Assert.Equal(10, centerArc.Moves[^1].End.Y, 3);
    }


    [Fact]
    public void HandlesNestedCommentsBlockDeleteChecksumsAndAbsoluteArcCenters()
    {
        const string code = """
            /N10 G21 G90 (CAM header (nested comment))
            N20 G0 X10 Y0*17
            N30 G90.1
            N40 G3 X0 Y10 I0 J0 F250 ; quarter arc
            M30
            """;

        var result = ExternalGCodeParser.Parse(code, "post.tap");

        Assert.True(result.IsValid, string.Join(" | ", result.Errors.Select(issue => issue.Message)));
        Assert.True(result.Moves.Count > 10);
        Assert.Equal(0, result.Moves[^1].End.X, 3);
        Assert.Equal(10, result.Moves[^1].End.Y, 3);
    }

    [Fact]
    public void RejectsUnknownCommandsAndCoversCannedCyclesAndRotaryParsing()
    {
        var unknown = ExternalGCodeParser.Parse("G41 D1\nG1 X10 F100\nM30");
        var canned = ExternalGCodeParser.Parse("G81 X1 Z-5 R1 F100\nG80\nM30");
        var rotary = ExternalGCodeParser.Parse("G0 X0\nG1 X10 A30 F100\nM30");

        Assert.Contains(unknown.Errors, issue => issue.Code == "CUTTER_DIAMETER_MISSING");
        Assert.True(canned.IsValid, string.Join(" | ", canned.Errors.Select(issue => issue.Message)));
        Assert.True(rotary.IsValid, string.Join(" | ", rotary.Errors.Select(issue => issue.Message)));
        Assert.True(rotary.Moves[^1].End.A.HasValue);
        Assert.Equal(30d, rotary.Moves[^1].End.A!.Value, 3);
    }

    [Fact]
    public void RejectsMalformedArcsInsteadOfSilentlyDroppingThem()
    {
        var result = ExternalGCodeParser.Parse("G0 X10 Y0\nG2 X0 Y10 I-1 J0 F100\nM30");

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, issue => issue.Code == "ARC_INVALID");
    }

    [Fact]
    public void KeepsToolAndSpindleWordsAsPreviewMetadataWithoutExecutingThem()
    {
        var interpreted = ExternalGCodeParser.Interpret("O1001\nT3 M6\nG43 H3\nS9000 M3\nG1 X10 F300\nM5\nM30", options: new UnifiedGCodeOptions { ToolLengthOffsets = new Dictionary<int, double> { [3] = 15 } });
        var result = interpreted.Program;

        Assert.True(result.IsValid);
        Assert.Contains(result.Warnings, warning => warning.Contains("M6 is operator-managed metadata"));
        Assert.Contains(interpreted.ModalStates, state => state.ToolLengthEnabled && state.ToolLength == 15);
    }

    [Theory]
    [InlineData("G20 G21 G0 X1\nM30", 1)]
    [InlineData("G90 G91 G0 X1\nM30", 1)]
    [InlineData("G0 G1 X1 F100\nM30", 1)]
    [InlineData("G17 G18 G0 X1\nM30", 1)]
    public void RejectsConflictingGCodeModalGroups(string code, int expectedLine)
    {
        var result = ExternalGCodeParser.Parse(code);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, issue =>
            issue.Code == "MODAL_CONFLICT" && issue.LineNumber == expectedLine);
    }

    [Fact]
    public void RejectsConflictingSpindleMCodeInOneBlock()
    {
        var result = ExternalGCodeParser.Parse("M3 M5\nG1 X10 F100\nM30");

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, issue =>
            issue.Code == "M_MODAL_CONFLICT" && issue.LineNumber == 1);
    }

    [Theory]
    [InlineData("G0 X10 (unfinished comment")]
    [InlineData("G0 X10 )")]
    public void RejectsUnbalancedParenthesisComments(string code)
    {
        var result = ExternalGCodeParser.Parse(code);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, issue =>
            issue.Code == "COMMENT_UNBALANCED" && issue.LineNumber == 1);
    }

    [Fact]
    public void AcceptsEndOfFileWithoutM30AsPreviewWithWarning()
    {
        var result = ExternalGCodeParser.Parse("G0 X0 Y0\nG1 X10 F100");

        Assert.True(result.IsValid);
        Assert.Contains(result.Warnings, warning => warning.Contains("No M2/M30"));
    }
}
