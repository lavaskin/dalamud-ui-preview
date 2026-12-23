using System.Buffers.Binary;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using DalamudUiPreview.Shims;
using Xunit;

namespace DalamudUiPreview.Tests;

[CollectionDefinition("ImGuiHeadless", DisableParallelization = true)]
public sealed class ImGuiHeadlessCollection;

[Collection("ImGuiHeadless")]
public sealed class PreviewSessionTests
{
    private sealed class TabTestWindow : Window
    {
        public string ActiveTab { get; private set; } = "First";

        public TabTestWindow() : base("Test Window###TestWin")
        {
            Size = new System.Numerics.Vector2(420, 240);
        }

        public override void Draw()
        {
            if (ImGui.BeginTabBar("##Tabs"))
            {
                if (ImGui.BeginTabItem("First"))
                {
                    ActiveTab = "First";
                    ImGui.TextUnformatted("First tab content");
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem("Second"))
                {
                    ActiveTab = "Second";
                    ImGui.TextUnformatted("Second tab content");
                    ImGui.EndTabItem();
                }

                ImGui.EndTabBar();
            }
        }
    }

    [Fact]
    public void CaptureWindow_WritesValidPngWithExpectedDimensions()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dalamud-ui-preview-tests", Guid.NewGuid().ToString("N"));
        try
        {
            using var session = new PreviewSession();
            var win = new TabTestWindow();
            var outPng = Path.Combine(tempDir, "test.png");

            var result = session.CaptureWindow("test", win, outPng, new CaptureOptions
            {
                Width = 400,
                Height = 260,
                Padding = 16,
            });

            Assert.True(File.Exists(outPng));
            var bytes = File.ReadAllBytes(outPng);
            Assert.True(bytes.Length > 200);
            Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, bytes[..8]);

            var pngWidth = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
            var pngHeight = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
            Assert.Equal(432, pngWidth);
            Assert.Equal(292, pngHeight);
            Assert.Equal(432, result.CanvasWidth);
            Assert.Equal(292, result.CanvasHeight);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void SceneRunner_SupportsSimulatedClicksManifestAndGallery()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dalamud-ui-preview-tests", Guid.NewGuid().ToString("N"));
        try
        {
            TabTestWindow? captured = null;
            var runner = new SceneRunner()
                .AddWindow(
                    "second-tab",
                    () =>
                    {
                        captured = new TabTestWindow();
                        return captured;
                    },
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
                    });

            var exitCode = runner.Run(["--out", tempDir, "--scene", "second"]);

            Assert.Equal(0, exitCode);
            Assert.NotNull(captured);
            Assert.Equal("Second", captured!.ActiveTab);
            Assert.True(File.Exists(Path.Combine(tempDir, "second-tab.png")));
            Assert.True(File.Exists(Path.Combine(tempDir, "gallery.html")));

            var manifestPath = Path.Combine(tempDir, "manifest.json");
            Assert.True(File.Exists(manifestPath));
            using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var scenes = doc.RootElement.GetProperty("scenes");
            Assert.Equal(1, scenes.GetArrayLength());
            Assert.Equal("second-tab", scenes[0].GetProperty("name").GetString());
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
