using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace DalamudUiPreview;

public sealed record SessionOptions
{
    public string? AssetsDirectory { get; init; }
    public float FontSize { get; init; } = 17f;
    public float IconFontSize { get; init; } = 15f;
    public float MonoFontSize { get; init; } = 15f;
    public int InitialWidth { get; init; } = 1024;
    public int InitialHeight { get; init; } = 768;
    public bool ApplyDalamudStyle { get; init; } = true;
}

public sealed record CaptureOptions
{
    public int Width { get; init; } = 800;
    public int Height { get; init; } = 500;
    public int Padding { get; init; } = 20;
    public int Frames { get; init; } = 4;
    public ImGuiWindowFlags WindowFlags { get; init; } = ImGuiWindowFlags.None;
    public Vector4 BackdropColor { get; init; } = new(0.11f, 0.13f, 0.17f, 1.0f);
    public Action<int, PreviewInput>? OnFrame { get; init; }
}

public sealed class PreviewInput
{
    public void MoveMouse(float x, float y)
    {
        ImGui.GetIO().AddMousePosEvent(x, y);
    }

    public void MouseDown(float x, float y, int button = 0)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(x, y);
        io.AddMouseButtonEvent(button, true);
    }

    public void MouseUp(int button = 0)
    {
        ImGui.GetIO().AddMouseButtonEvent(button, false);
    }

    public void AddText(string text)
    {
        var io = ImGui.GetIO();
        foreach (var ch in text)
            io.AddInputCharacter(ch);
    }

    public void KeyDown(ImGuiKey key) => ImGui.GetIO().AddKeyEvent(key, true);
    public void KeyUp(ImGuiKey key) => ImGui.GetIO().AddKeyEvent(key, false);

    public void Reset()
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(-1f, -1f);
        io.AddMouseButtonEvent(0, false);
        io.AddMouseButtonEvent(1, false);
    }
}

public sealed record CaptureResult(
    string SceneName,
    string Title,
    string OutputPath,
    int CanvasWidth,
    int CanvasHeight,
    int WindowWidth,
    int WindowHeight,
    string? Notes);
