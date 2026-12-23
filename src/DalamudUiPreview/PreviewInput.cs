using Dalamud.Bindings.ImGui;

namespace DalamudUiPreview;

/// <summary>
/// Queues simulated input for the next frame. Coordinates are PNG pixels: with the default
/// 20px <see cref="CaptureOptions.Padding"/>, the window's top-left corner is (20, 20).
/// </summary>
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
}
