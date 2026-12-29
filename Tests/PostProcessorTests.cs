using JandaliCnc4Axis.Core.Cam;
using JandaliCnc4Axis.Core.Projects;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class PostProcessorTests
{
    private static (ProjectDocument Project, ProjectOperation Operation) Fixture()
    {
        var tool = new ProjectTool { Name = "6 mm End Mill", Type = "EndMill", Diameter = 6,
            CuttingLength = 18, FeedRate = 600, PlungeRate = 180, SpindleSpeedRpm = 12000,
            MaxStepDown = 2, MaxStepOver = 3, Flutes = 2 };
        var operation = new ProjectOperation { Name = "Golden Profile", Type = "Profile",
            ToolId = tool.Id, Enabled = true, Depth = 2, StepDown = 1, StepOver = 2 };
        var project = new ProjectDocument
        {
            Units = "mm",
            Stock = new ProjectStock { Material = "Test", Length = 100, Width = 80, Height = 20 },
            Cam = new CamSetup { WorkOriginX = 0, WorkOriginY = 0, WorkOriginZ = 0,
                ClearanceHeight = 5, SafeHeight = 10 },
            Tools = new() { tool }, Operations = new() { operation }
        };
        return (project, operation);
    }

    private static GeneratedOperationToolpath SafePath(ProjectOperation operation, double? a = null) =>
        new(operation.Id, operation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Rapid, new(20, 20, 10, a), 3000),
            new ToolpathMove(ToolpathMoveKind.Cutting, new(30, 20, -1, a), 600),
            new ToolpathMove(ToolpathMoveKind.Retract, new(30, 20, 10, a), 180)
        });

    private static PostProcessorOutput Generate(IPostProcessor processor, bool enableA = false, double? angle = null)
    {
        var (project, operation) = Fixture();
        var path = SafePath(operation, angle);
        var verification = ToolpathSimulator.Simulate(project, new[] { path });
        return processor.Process(project, new[] { path }, verification,
            new GCodeGenerationOptions { EnableA = enableA, ExplicitAAngleDegrees = angle,
                WorkCoordinateSystem = "G54" });
    }

    [Theory]
    [InlineData("generic-safe")]
    [InlineData("grbl")]
    [InlineData("mach3")]
    public void GoldenFileHeaderFooterAndIndependentValidator(string id)
    {
        var output = Generate(PostProcessorCatalog.Get(id));
        Assert.True(output.IsValid, string.Join("; ", output.Errors));
        var golden = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "GoldenFiles", id + ".golden"));
        var lines = output.Code.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(golden[0]["HEADER=".Length..], lines[0]);
        Assert.Equal(golden[1]["FOOTER=".Length..], lines[^1]);
        Assert.True(GCodeValidator.Validate(output.Code).IsValid);
        Assert.Equal(new Version(1, 0), output.Metadata.Version);
    }

    [Theory]
    [InlineData("generic-safe")]
    [InlineData("grbl")]
    [InlineData("mach3")]
    public void ThreeAxisGoldenOutputNeverContainsA(string id)
    {
        var output = Generate(PostProcessorCatalog.Get(id));
        Assert.True(output.IsValid, string.Join("; ", output.Errors));
        Assert.DoesNotContain(" A", output.Code);
        Assert.True(GCodeValidator.Validate(output.Code, allowA: false).IsValid);
    }

    [Theory]
    [InlineData("generic-safe")]
    [InlineData("grbl")]
    [InlineData("mach3")]
    public void IndexedAIsOnlyEmittedAfterExplicitEnable(string id)
    {
        var processor = PostProcessorCatalog.Get(id);
        var denied = Generate(processor, enableA: false, angle: null);
        Assert.True(denied.IsValid, string.Join("; ", denied.Errors));
        Assert.DoesNotContain(" A", denied.Code);

        var allowed = Generate(processor, enableA: true, angle: 45);
        Assert.True(allowed.IsValid, string.Join("; ", allowed.Errors));
        Assert.Contains(" A45", allowed.Code);
        Assert.True(GCodeValidator.Validate(allowed.Code, allowA: true).IsValid);
    }

    [Theory]
    [InlineData("generic-safe")]
    [InlineData("grbl")]
    [InlineData("mach3")]
    public void ToolChangesRemainManualAndNoM6IsEmitted(string id)
    {
        var processor = PostProcessorCatalog.Get(id);
        var output = Generate(processor);
        Assert.True(output.IsValid, string.Join("; ", output.Errors));
        Assert.Contains("MANUAL TOOL SELECTION REQUIRED", output.Code);
        Assert.DoesNotContain("M6", output.Code);
        Assert.Contains(processor.Metadata.UnsupportedCommands, item => item.Contains("M6"));
    }

    [Fact]
    public void GrblUsesParenthesizedCommentsAndWarnsForIndexedAExtension()
    {
        var normal = Generate(PostProcessorCatalog.Get("grbl"));
        Assert.True(normal.IsValid, string.Join("; ", normal.Errors));
        Assert.DoesNotContain("; JANDALI", normal.Code);
        Assert.Contains("(JANDALI", normal.Code);

        var rotary = Generate(PostProcessorCatalog.Get("grbl"), enableA: true, angle: 90);
        Assert.True(rotary.IsValid, string.Join("; ", rotary.Errors));
        Assert.Contains(rotary.Warnings, warning => warning.Contains("non-standard"));
    }

    [Fact]
    public void Mach3UsesParenthesizedCommentsAndExplicitVersionedHeader()
    {
        var output = Generate(PostProcessorCatalog.Get("mach3"));
        Assert.True(output.IsValid, string.Join("; ", output.Errors));
        Assert.StartsWith("(JANDALI MACH3 POST PROCESSOR v1.0)", output.Code);
        Assert.Contains("(TOOL: 6 mm End Mill | MANUAL TOOL SELECTION REQUIRED)", output.Code);
        Assert.EndsWith("M30" + Environment.NewLine, output.Code);
    }

    [Fact]
    public void Phase11ErrorFindingBlocksEveryProcessor()
    {
        var (project, operation) = Fixture();
        var unsafePath = new GeneratedOperationToolpath(operation.Id, operation.Name, new[]
        {
            new ToolpathMove(ToolpathMoveKind.Rapid, new(50, 40, 5), 3000),
            new ToolpathMove(ToolpathMoveKind.Rapid, new(50, 40, -2), 3000)
        });
        var verification = ToolpathSimulator.Simulate(project, new[] { unsafePath });
        Assert.True(verification.Verification.HasErrors);
        foreach (var processor in PostProcessorCatalog.All)
        {
            var output = processor.Process(project, new[] { unsafePath }, verification);
            Assert.False(output.IsValid);
            Assert.Empty(output.Code);
            Assert.Contains(output.Errors, error => error.Contains("Phase 11"));
        }
    }

    [Fact]
    public void CatalogHasStableUniqueVersionedIdentities()
    {
        Assert.Equal(3, PostProcessorCatalog.All.Count);
        Assert.Equal(3, PostProcessorCatalog.All.Select(p => p.Metadata.Id).Distinct().Count());
        Assert.All(PostProcessorCatalog.All, p => Assert.Equal(new Version(1, 0), p.Metadata.Version));
    }
}
