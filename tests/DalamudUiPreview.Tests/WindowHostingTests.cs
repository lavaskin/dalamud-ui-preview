using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using DalamudUiPreview.Shims;
using Xunit;

namespace DalamudUiPreview.Tests;

[Collection("ImGuiHeadless")]
public sealed class WindowHostingTests
{
    private sealed class HostedWindow : Window
    {
        public Vector2 CursorAtDraw { get; private set; }
        public int WindowDepthAtDraw { get; private set; }
        public int WindowDepthAtPostDraw { get; private set; }

        public HostedWindow() : base("Hosted###hosted", ImGuiWindowFlags.NoTitleBar) { }

        public override void PreDraw() => ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(40, 40));

        public override void Draw()
        {
            CursorAtDraw = ImGui.GetCursorPos();
            WindowDepthAtDraw = ImGui.GetCurrentContext().CurrentWindowStack.Size;
        }

        public override void PostDraw()
        {
            ImGui.PopStyleVar();
            WindowDepthAtPostDraw = ImGui.GetCurrentContext().CurrentWindowStack.Size;
        }
    }

    [Fact]
    public void CaptureWindow_RunsPreDrawBeforeBeginAndKeepsTheWindowsFlags()
    {
        using var dir = new TempDir();
        using var session = new PreviewSession();
        var window = new HostedWindow();

        // Passing options used to drop the window's own flags.
        var result = session.CaptureWindow("hosted", window, dir.File("hosted.png"), new CaptureOptions { Width = 300, Height = 200, Frames = 2 });

        // No title bar (the window's flag) and 40px padding (pushed in PreDraw, before Begin).
        Assert.Equal(new Vector2(40, 40), window.CursorAtDraw);
        Assert.Equal(window.WindowDepthAtDraw - 1, window.WindowDepthAtPostDraw);
        Assert.Empty(result.Assertions);
    }

    private sealed class ConditionalWindow(bool drawConditions) : Window("Conditional")
    {
        public int Updates { get; private set; }
        public int Draws { get; private set; }

        public override void Update() => Updates++;
        public override bool DrawConditions() => drawConditions;
        public override void Draw() => Draws++;
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void CaptureWindow_CallsUpdateEveryFrameAndHonoursDrawConditions(bool drawConditions, int expectedDraws)
    {
        using var dir = new TempDir();
        using var session = new PreviewSession();
        var window = new ConditionalWindow(drawConditions);

        session.CaptureWindow("conditional", window, dir.File("conditional.png"), new CaptureOptions { Width = 200, Height = 100, Frames = 3 });

        Assert.Equal(3, window.Updates);
        Assert.Equal(expectedDraws, window.Draws);
    }

    [Fact]
    public void CaptureWindow_ClampsToSizeConstraints()
    {
        using var dir = new TempDir();
        using var session = new PreviewSession();
        var window = new TabTestWindow
        {
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(500, 300), MaximumSize = new Vector2(900, 700) },
        };

        var result = session.CaptureWindow("narrow", window, dir.File("narrow.png"), new CaptureOptions { Width = 300, Height = 200 });

        Assert.Equal(500, result.WindowWidth);
        Assert.Equal(300, result.WindowHeight);
        Assert.Equal(540, result.CanvasWidth);
    }
}
