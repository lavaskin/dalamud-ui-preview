using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace DalamudUiPreview;

public sealed record SessionOptions
{
    /// <summary>Folder holding Dalamud's UIRes fonts. Defaults to $DALAMUD_ASSETS, then ~/.xlcore/dalamudAssets.</summary>
    public string? AssetsDirectory { get; init; }

    /// <summary>Dalamud's default: 12pt at 96 DPI, 16px, for all three fonts.</summary>
    public float FontSize { get; init; } = 16f;

    public float IconFontSize { get; init; } = 16f;
    public float MonoFontSize { get; init; } = 16f;
    public bool ApplyDalamudStyle { get; init; } = true;
}

public sealed record CaptureOptions
{
    /// <summary>Window width in pixels. The PNG is this plus <see cref="Padding"/> on each side.</summary>
    public int Width { get; init; } = 800;

    /// <summary>Window height in pixels. The PNG is this plus <see cref="Padding"/> on each side.</summary>
    public int Height { get; init; } = 500;

    /// <summary>Backdrop around the window, in pixels. The window's top-left corner sits at (Padding, Padding).</summary>
    public int Padding { get; init; } = 20;

    /// <summary>Frames to run before the last one is saved. New windows need a couple to settle.</summary>
    public int Frames { get; init; } = 4;

    /// <summary>Added to the window's own flags.</summary>
    public ImGuiWindowFlags WindowFlags { get; init; } = ImGuiWindowFlags.None;

    /// <summary>Whether the title bar has a close button.</summary>
    public bool ShowCloseButton { get; init; } = true;

    public Vector4 BackdropColor { get; init; } = new(0.11f, 0.13f, 0.17f, 1.0f);

    /// <summary>
    /// Called before each frame with the frame's index, to queue simulated input. Coordinates
    /// are PNG pixels, so a point in the window is offset by <see cref="Padding"/>.
    /// </summary>
    public Action<int, PreviewInput>? OnFrame { get; init; }
}
