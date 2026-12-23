using System.Buffers.Binary;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using DalamudUiPreview.Shims;
using Xunit;

namespace DalamudUiPreview.Tests;

[Collection("ImGuiHeadless")]
public sealed class PreviewSessionTests
{
    [Fact]
    public void CaptureWindow_WritesValidPngWithExpectedDimensions()
    {
        using var dir = new TempDir();
        using var session = new PreviewSession();
        var outPng = dir.File("test.png");

        var result = session.CaptureWindow("test", new TabTestWindow(), outPng, new CaptureOptions
        {
            Width = 400,
            Height = 260,
            Padding = 16,
        });

        var bytes = File.ReadAllBytes(outPng);
        Assert.True(bytes.Length > 200);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, bytes[..8]);
        Assert.Equal(432, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)));
        Assert.Equal(292, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)));
        Assert.Equal(432, result.CanvasWidth);
        Assert.Equal(292, result.CanvasHeight);
        Assert.Empty(result.Assertions);
    }

    [Fact]
    public void Captures_DoNotShareImGuiState()
    {
        using var dir = new TempDir();
        using var session = new PreviewSession();
        var clicked = new TabTestWindow();
        var fresh = new TabTestWindow();

        session.CaptureWindow("clicked", clicked, dir.File("clicked.png"), new CaptureOptions
        {
            Width = 400,
            Height = 240,
            Frames = 8,
            OnFrame = (f, input) =>
            {
                if (f == 2) input.MouseDown(92, 56);
                else if (f == 4) input.MouseUp();
            },
        });
        session.CaptureWindow("fresh", fresh, dir.File("fresh.png"), new CaptureOptions { Width = 400, Height = 240 });

        Assert.Equal("Second", clicked.ActiveTab);
        Assert.Equal("First", fresh.ActiveTab);
    }

    [Fact]
    public void Capture_ReportsImGuiAssertionsWithoutLeakingIntoTheNextScene()
    {
        using var dir = new TempDir();
        using var session = new PreviewSession();
        var textColorInNextScene = Vector4.Zero;

        var leaky = session.Capture("leaky", "Leaky", () =>
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1, 0, 0, 1));
            ImGui.TextUnformatted("never popped");
        }, dir.File("leaky.png"));
        var next = session.Capture("next", "Next", () =>
        {
            textColorInNextScene = ImGui.GetStyle().Colors[(int)ImGuiCol.Text];
        }, dir.File("next.png"));

        Assert.Contains(leaky.Assertions, a => a.Expression.Contains("Color", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(next.Assertions);
        Assert.Equal(new Vector4(1, 1, 1, 1), textColorInNextScene);
    }

    [Fact]
    public void OnlyOneSessionAtATime()
    {
        using var session = new PreviewSession();
        Assert.Throws<InvalidOperationException>(() => new PreviewSession());
    }
}
