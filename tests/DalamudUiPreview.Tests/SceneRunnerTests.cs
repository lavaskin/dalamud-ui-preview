using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using DalamudUiPreview.Shims;
using Xunit;

namespace DalamudUiPreview.Tests;

[Collection("ImGuiHeadless")]
public sealed class SceneRunnerTests
{
    [Fact]
    public void Run_SupportsSimulatedClicksManifestAndGallery()
    {
        using var dir = new TempDir();
        TabTestWindow? captured = null;
        var runner = new SceneRunner()
            .AddWindow(
                "second-tab",
                () => captured = new TabTestWindow(),
                new CaptureOptions
                {
                    Width = 400,
                    Height = 240,
                    Frames = 8,
                    OnFrame = (f, input) =>
                    {
                        if (f == 2) input.MouseDown(92, 56);
                        else if (f == 4) input.MouseUp();
                    },
                })
            .AddWindow("first-tab", () => new TabTestWindow());

        var exitCode = runner.Run(["--out", dir.Path, "--scene", "second"]);

        Assert.Equal(0, exitCode);
        Assert.Equal("Second", captured!.ActiveTab);
        Assert.True(File.Exists(dir.File("second-tab.png")));
        Assert.False(File.Exists(dir.File("first-tab.png")));
        Assert.True(File.Exists(dir.File("gallery.html")));

        using var doc = JsonDocument.Parse(File.ReadAllText(dir.File("manifest.json")));
        var scenes = doc.RootElement.GetProperty("scenes");
        Assert.Equal(1, scenes.GetArrayLength());
        Assert.Equal("second-tab", scenes[0].GetProperty("name").GetString());
        Assert.Equal(0, scenes[0].GetProperty("assertions").GetArrayLength());
        Assert.True(doc.RootElement.TryGetProperty("fonts", out _));
    }

    [Fact]
    public void Run_ExitsWithOneAndListsAssertionsWhenAScenesImGuiCallsAreUnbalanced()
    {
        using var dir = new TempDir();
        var runner = new SceneRunner()
            .Add("leaky", "Leaky", () => ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 0.5f))
            .Add("clean", "Clean", () => ImGui.TextUnformatted("fine"));

        var exitCode = runner.Run(["--out", dir.Path]);

        Assert.Equal(1, exitCode);
        using var doc = JsonDocument.Parse(File.ReadAllText(dir.File("manifest.json")));
        var scenes = doc.RootElement.GetProperty("scenes");
        Assert.NotEqual(0, scenes[0].GetProperty("assertions").GetArrayLength());
        Assert.Equal(0, scenes[1].GetProperty("assertions").GetArrayLength());
    }

    [Fact]
    public void Run_KeepsGoingWhenASceneThrows()
    {
        using var dir = new TempDir();
        var runner = new SceneRunner()
            .Add("broken", "Broken", () => throw new InvalidOperationException("fake service missing"))
            .Add("after", "After", () => ImGui.TextUnformatted("fine"));

        var exitCode = runner.Run(["--out", dir.Path]);

        Assert.Equal(1, exitCode);
        Assert.False(File.Exists(dir.File("broken.png")));
        Assert.True(File.Exists(dir.File("after.png")));
        using var doc = JsonDocument.Parse(File.ReadAllText(dir.File("manifest.json")));
        var scenes = doc.RootElement.GetProperty("scenes");
        Assert.Contains("fake service missing", scenes[0].GetProperty("error").GetString());
        Assert.Equal(JsonValueKind.Null, scenes[1].GetProperty("error").ValueKind);
        Assert.Equal(0, scenes[1].GetProperty("assertions").GetArrayLength());
    }

    [Theory]
    [InlineData("--scnee", "foo")]
    [InlineData("--out")]
    [InlineData("--scene")]
    public void Run_RejectsBadArgumentsInsteadOfRenderingEverything(params string[] args)
    {
        using var dir = new TempDir();
        var rendered = false;
        var runner = new SceneRunner().Add("scene", "Scene", () => rendered = true);

        Assert.Equal(2, runner.Run(args));
        Assert.False(rendered);
    }

    [Fact]
    public void Add_RejectsScenesThatWouldOverwriteEachOther()
    {
        var runner = new SceneRunner().Add("main view", "Main", () => { });

        Assert.Throws<ArgumentException>(() => runner.Add("main-view", "Main", () => { }));
    }
}
