using System.Numerics;
using System.Reflection;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Xunit;

namespace DalamudUiPreview.Tests;

// Every test shares the process's one OpenGL context, so none may run in parallel.
[CollectionDefinition("ImGuiHeadless", DisableParallelization = true)]
public sealed class ImGuiHeadlessCollection;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(), "dalamud-ui-preview-tests", Guid.NewGuid().ToString("N"));

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        if (Directory.Exists(Path))
            Directory.Delete(Path, recursive: true);
    }
}

/// <summary>A window with two tabs that records which one drew last.</summary>
public sealed class TabTestWindow : Window
{
    public string ActiveTab { get; private set; } = "";

    public TabTestWindow() : base("Test Window###TestWin")
    {
        Size = new Vector2(420, 240);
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

/// <summary>The real Dalamud.dll from DALAMUD_HOME, copied next to the tests, for checking the hand-written parts against.</summary>
public static class RealDalamud
{
    private static readonly Lazy<Assembly?> Assembly = new(() =>
    {
        var path = System.IO.Path.Combine(AppContext.BaseDirectory, "dalamud", "Dalamud.dll");
        return File.Exists(path) ? System.Reflection.Assembly.LoadFrom(path) : null;
    });

    public static Type GetType(string fullName)
    {
        var asm = Assembly.Value ?? throw new InvalidOperationException("Dalamud.dll wasn't copied next to the tests; is DALAMUD_HOME set?");
        return asm.GetType(fullName, throwOnError: true)!;
    }
}
