using System.Reflection;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Xunit;

namespace DalamudUiPreview.Tests;

/// <summary>
/// Checks the parts of the preview copied by hand from Dalamud against the Dalamud.dll in
/// DALAMUD_HOME, so a Dalamud update that changes them fails here instead of silently drifting.
/// </summary>
[Collection("ImGuiHeadless")]
public sealed class DalamudParityTests
{
    [Fact]
    public void DalamudTheme_MatchesDalamudsStyleModelV1()
    {
        using var dir = new TempDir();
        using var session = new PreviewSession(new SessionOptions { ApplyDalamudStyle = false });
        var styleModel = RealDalamud.GetType("Dalamud.Interface.Style.StyleModelV1");
        var dalamudStandard = styleModel.GetProperty("DalamudStandard", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
        var apply = styleModel.GetMethod("Apply", Type.EmptyTypes)!;

        Dictionary<string, object?> ours = [];
        Dictionary<string, object?> theirs = [];
        session.CaptureRaw(() => { DalamudTheme.ApplyStandard(); ours = Snapshot(); }, dir.File("ours.png"), 8, 8, frames: 1);
        session.CaptureRaw(() => { apply.Invoke(dalamudStandard, null); theirs = Snapshot(); }, dir.File("theirs.png"), 8, 8, frames: 1);

        var differences = ours.Keys.Where(k => !Equals(ours[k], theirs[k])).Select(k => $"{k}: ours {ours[k]}, Dalamud's {theirs[k]}");
        Assert.Empty(differences);
    }

    [Fact]
    public void WindowShim_HasEveryPublicMemberOfDalamudsWindow()
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var shim = typeof(Window).GetMembers(flags).Select(m => m.Name).ToHashSet();
        var missing = RealDalamud.GetType("Dalamud.Interface.Windowing.Window").GetMembers(flags)
            .Select(m => m.Name)
            .Where(name => !shim.Contains(name));

        Assert.Empty(missing);
    }

    private static Dictionary<string, object?> Snapshot()
    {
        var style = ImGui.GetStyle()[0];
        return typeof(ImGuiStyle).GetFields(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(f => f.Name, f => f.GetValue(style));
    }
}
