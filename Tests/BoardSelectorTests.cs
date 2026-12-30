using System.Reflection;
using System.Windows;
using System.Xml.Linq;
using JandaliCnc4Axis.Core.Controllers;
using JandaliCnc4Axis.Core.Profiles;
using Xunit;

namespace JandaliCnc4Axis.Tests;

public sealed class BoardSelectorTests
{
    [Fact]
    public void VisualSelectorContainsManualCardsAndReadOnlyAutoDetect()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("UiContract.BoardSelectorWindow.xaml", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        var document = XDocument.Load(stream);
        var xaml = document.ToString();

        Assert.Contains("SelectBoard_Click", xaml);
        Assert.Contains("AutoDetect_Click", xaml);
        Assert.Contains("Illustrative board artwork", xaml);
        Assert.Contains("Hardware motion remains disabled", xaml);
    }

    [Fact]
    public void DiscoveryContractIsReadOnlyAndDoesNotOpenPortsOrSendCommands()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("ControllerDiscovery.cs", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        Assert.Contains("ScanReadOnly", source);
        Assert.Contains("SerialPort.GetPortNames", source);
        Assert.DoesNotContain("new SerialPort(", source);
        Assert.DoesNotContain("WriteLine(", source);
        Assert.DoesNotContain("Open()", source);
    }

    [Fact]
    public void AllBundledBoardProfilesValidateAndNeverAuthorizeMotion()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "BoardProfiles");
        var files = Directory.GetFiles(directory, "*.json");
        Assert.True(files.Length >= 8);
        foreach (var file in files)
        {
            var result = BoardProfileLoader.LoadFromFile(file);
            Assert.True(result.IsValid, $"{Path.GetFileName(file)}: {string.Join("; ", result.Errors)}");
            Assert.False(result.Profile!.HardwareMotionAllowed);
        }
    }
}