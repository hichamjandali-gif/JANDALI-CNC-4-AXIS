using JandaliCnc4Axis.Core.Cam;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class UnifiedGCodeInterpreterTests
{
    [Fact]
    public void ModalUnitsAndDistanceModePersistAcrossBlocks()
    {
        var result=UnifiedGCodeInterpreter.Interpret("G20 G91\nG0 X1\nG1 X1 F10\nM30");
        Assert.True(result.IsValid,string.Join("|",result.Program.Errors.Select(x=>x.Message)));
        Assert.Equal(25.4,result.Program.Moves[0].End.X,3);
        Assert.Equal(50.8,result.Program.Moves[1].End.X,3);
        Assert.Equal(254,result.Program.Moves[1].FeedRate,3);
        Assert.True(result.ModalStates.Any(x=>x.Inches&& !x.Absolute));
    }

    [Theory]
    [InlineData(17,"G0 X10 Y0 Z0\nG3 X0 Y10 I-10 J0 F100")]
    [InlineData(18,"G0 X10 Y0 Z0\nG3 X0 Z10 I-10 K0 F100")]
    [InlineData(19,"G0 X0 Y10 Z0\nG3 Y0 Z10 J-10 K0 F100")]
    public void SupportsArcInterpolationInAllThreePlanes(int plane,string path)
    {
        var result=UnifiedGCodeInterpreter.Interpret($"G21 G90 G{plane}\n{path}\nM30");
        Assert.True(result.IsValid,string.Join("|",result.Program.Errors.Select(x=>x.Message)));
        Assert.True(result.Program.Moves.Count>10);
        Assert.Equal(0,result.Program.Moves[^1].End.X,3);
        if(plane==17) Assert.Equal(10,result.Program.Moves[^1].End.Y,3); else Assert.Equal(10,result.Program.Moves[^1].End.Z,3);
    }

    [Fact]
    public void AppliesExplicitG54OffsetToMachineSpacePreview()
    {
        var options=new UnifiedGCodeOptions{WorkOffsets=new Dictionary<int,GCodeOffset>{{54,new(100,200,300)}}};
        var result=UnifiedGCodeInterpreter.Interpret("G54 G0 X10 Y20 Z5\nM30",options:options);
        Assert.True(result.IsValid,string.Join("|",result.Program.Errors.Select(x=>x.Message)));
        Assert.Equal(new ToolpathPosition(110,220,305),result.Program.Moves[0].End);
        Assert.Equal(110,result.FinalMachinePosition.X,3);
    }

    [Fact]
    public void AppliesG52LocalShiftWithoutGeneratingAnUnrequestedMove()
    {
        var options=new UnifiedGCodeOptions{WorkOffsets=new Dictionary<int,GCodeOffset>{{54,new(100,200,0)}}};
        var result=UnifiedGCodeInterpreter.Interpret("G54 G52 X5 Y6\nG0 X1 Y2\nM30",options:options);
        Assert.True(result.IsValid,string.Join("|",result.Program.Errors.Select(x=>x.Message)));
        Assert.Single(result.Program.Moves);
        Assert.Equal(106,result.Program.Moves[0].End.X,3);
        Assert.Equal(208,result.Program.Moves[0].End.Y,3);
    }

    [Fact]
    public void AppliesG92TemporaryOffsetToSubsequentWorkCoordinates()
    {
        var result=UnifiedGCodeInterpreter.Interpret("G0 X10\nG92 X0\nG1 X5 F100\nM30");
        Assert.True(result.IsValid,string.Join("|",result.Program.Errors.Select(x=>x.Message)));
        Assert.Single(result.Program.Moves.Where(x=>x.Kind==ToolpathMoveKind.Cutting));
        Assert.Equal(15,result.Program.Moves[^1].End.X,3);
    }

    [Fact]
    public void AppliesG43ToolLengthOnlyWhenExplicitRegisterIsProvided()
    {
        var missing=UnifiedGCodeInterpreter.Interpret("G43 H3\nG0 Z0\nM30");
        Assert.Contains(missing.Program.Errors,x=>x.Code=="TOOL_LENGTH_MISSING");
        var options=new UnifiedGCodeOptions{ToolLengthOffsets=new Dictionary<int,double>{{3,12.5}}};
        var result=UnifiedGCodeInterpreter.Interpret("G43 H3\nG0 Z0\nM30",options:options);
        Assert.True(result.IsValid,string.Join("|",result.Program.Errors.Select(x=>x.Message)));
        Assert.Equal(12.5,result.Program.Moves[0].End.Z,3);
    }

    [Fact]
    public void AppliesBasicG41AndG42LineCompensationFromExplicitDiameterTable()
    {
        var options=new UnifiedGCodeOptions{ToolDiameterOffsets=new Dictionary<int,double>{{1,10}}};
        var left=UnifiedGCodeInterpreter.Interpret("G41 D1\nG1 X10 Y0 F100\nM30",options:options);
        var right=UnifiedGCodeInterpreter.Interpret("G42 D1\nG1 X10 Y0 F100\nM30",options:options);
        Assert.True(left.IsValid,string.Join("|",left.Program.Errors.Select(x=>x.Message)));
        Assert.True(right.IsValid,string.Join("|",right.Program.Errors.Select(x=>x.Message)));
        Assert.Equal(5,left.Program.Moves[0].End.Y,3);
        Assert.Equal(-5,right.Program.Moves[0].End.Y,3);
    }

    [Theory]
    [InlineData("G81 X10 Y5 Z-10 R2 F100",3)]
    [InlineData("G82 X10 Y5 Z-10 R2 P1 F100",3)]
    [InlineData("G83 X10 Y5 Z-10 R2 Q3 F100",9)]
    public void ExpandsBasicDrillingCyclesToDeterministicMoves(string block,int expectedMoves)
    {
        var result=UnifiedGCodeInterpreter.Interpret(block+"\nG80\nM30");
        Assert.True(result.IsValid,string.Join("|",result.Program.Errors.Select(x=>x.Message)));
        Assert.Equal(expectedMoves,result.Program.Moves.Count);
    }

    [Fact]
    public void RequiresExplicitWorkOffsetForG55ThroughG59()
    {
        var result=UnifiedGCodeInterpreter.Interpret("G55 G0 X1\nM30");
        Assert.False(result.IsValid);
        Assert.Contains(result.Program.Errors,x=>x.Code=="WORK_OFFSET_MISSING");
    }

    [Fact]
    public void RejectsCutterCompensationWithoutExplicitDiameterRegister()
    {
        var result=UnifiedGCodeInterpreter.Interpret("G41 D7\nG1 X10 F100\nM30");
        Assert.False(result.IsValid);
        Assert.Contains(result.Program.Errors,x=>x.Code=="CUTTER_DIAMETER_MISSING");
    }

    [Fact]
    public void G40EmitsExplicitLeadOutBeforeReturningToUncompensatedPath()
    {
        var options=new UnifiedGCodeOptions{ToolDiameterOffsets=new Dictionary<int,double>{{1,10}}};
        var result=UnifiedGCodeInterpreter.Interpret("G41 D1\nG1 X10 Y0 F100\nG40\nG1 X20 Y0 F100\nM30",options:options);
        Assert.True(result.IsValid,string.Join("|",result.Program.Errors.Select(x=>x.Message)));
        Assert.Contains(result.Program.Moves,x=>x.Kind==ToolpathMoveKind.LeadOut);
        Assert.Equal(0,result.Program.Moves[^1].End.Y,3);
    }

    [Fact]
    public void RejectsInverseTimeAndUnitsPerRevolutionUntilTheirFeedSemanticsAreImplemented()
    {
        var result=UnifiedGCodeInterpreter.Interpret("G93 G1 X10 F2\nM30");
        Assert.False(result.IsValid);
        Assert.Contains(result.Program.Errors,x=>x.Code=="FEED_MODE_UNSUPPORTED");
    }

    [Fact]
    public void G52UpdatesOnlySpecifiedLocalOffsetAxes()
    {
        var options=new UnifiedGCodeOptions{WorkOffsets=new Dictionary<int,GCodeOffset>{{54,new(10,20,0)}}};
        var result=UnifiedGCodeInterpreter.Interpret("G52 X3 Y4\nG52 X5\nG0 X1 Y1\nM30",options:options);
        Assert.True(result.IsValid,string.Join("|",result.Program.Errors.Select(x=>x.Message)));
        Assert.Equal(16,result.Program.Moves[0].End.X,3);
        Assert.Equal(25,result.Program.Moves[0].End.Y,3);
    }

    [Fact]
    public void RejectsConflictingModalWordsAndInvalidArcGeometry()
    {
        var conflict=UnifiedGCodeInterpreter.Interpret("G17 G18 G0 X1\nM30");
        var arc=UnifiedGCodeInterpreter.Interpret("G17 G0 X10 Y0\nG2 X0 Y10 I-1 J0 F100\nM30");
        Assert.Contains(conflict.Program.Errors,x=>x.Code=="MODAL_CONFLICT");
        Assert.Contains(arc.Program.Errors,x=>x.Code=="ARC_INVALID");
    }
}
