using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using DalamudUiPreview;

namespace Dalamud.Interface.Windowing
{
    public sealed class WindowSizeConstraints
    {
        public Vector2 MinimumSize { get; set; }
        public Vector2 MaximumSize { get; set; }
    }

    public abstract class Window
    {
        protected Window(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None, bool forceMainWindow = false)
        {
            WindowName = name;
            Flags = flags;
        }

        public string WindowName { get; set; }
        public ImGuiWindowFlags Flags { get; set; }
        public bool IsOpen { get; set; } = true;
        public Vector2? Size { get; set; }
        public ImGuiCond SizeCondition { get; set; } = ImGuiCond.FirstUseEver;
        public WindowSizeConstraints? SizeConstraints { get; set; }

        public virtual void OnOpen() { }
        public virtual void OnClose() { }
        public virtual void PreOpenCheck() { }
        public virtual void PreDraw() { }
        public virtual void PostDraw() { }
        public virtual bool DrawConditions() => true;
        public abstract void Draw();
    }

    public sealed class WindowSystem
    {
        private readonly List<Window> _windows = [];
        public string Namespace { get; }
        public IReadOnlyList<Window> Windows => _windows;

        public WindowSystem(string? @namespace = null)
            => Namespace = @namespace ?? string.Empty;

        public void AddWindow(Window window) => _windows.Add(window);
        public void RemoveWindow(Window window) => _windows.Remove(window);
        public void RemoveAllWindows() => _windows.Clear();

        public void Draw()
        {
            foreach (var window in _windows)
            {
                if (!window.IsOpen || !window.DrawConditions())
                    continue;
                window.PreDraw();
                if (window.Size.HasValue)
                    ImGui.SetNextWindowSize(window.Size.Value, window.SizeCondition);
                var open = window.IsOpen;
                if (ImGui.Begin(window.WindowName, ref open, window.Flags))
                    window.Draw();
                ImGui.End();
                window.IsOpen = open;
                window.PostDraw();
            }
        }
    }
}

namespace DalamudUiPreview.Shims
{
    public static class DalamudShimExtensions
    {
        public static void BindDalamudFonts(this PreviewSession session)
        {
            UiBuilder.DefaultFont = session.DefaultFont;
            UiBuilder.IconFont = session.IconFont;
            UiBuilder.MonoFont = session.MonoFont;
        }

        public static CaptureResult CaptureWindow(
            this PreviewSession session,
            string sceneName,
            Dalamud.Interface.Windowing.Window window,
            string outputPngPath,
            CaptureOptions? options = null,
            string? notes = null)
        {
            session.BindDalamudFonts();
            window.OnOpen();

            var opts = options ?? new CaptureOptions
            {
                Width = (int)(window.Size?.X ?? 800),
                Height = (int)(window.Size?.Y ?? 500),
                WindowFlags = window.Flags,
            };

            return session.Capture(
                sceneName,
                window.WindowName,
                () =>
                {
                    window.PreDraw();
                    window.Draw();
                    window.PostDraw();
                },
                outputPngPath,
                opts,
                notes);
        }

        public static SceneRunner AddWindow(
            this SceneRunner runner,
            string sceneName,
            Func<Dalamud.Interface.Windowing.Window> windowFactory,
            CaptureOptions? options = null,
            string? group = null,
            string? notes = null)
        {
            return runner.AddRaw(
                sceneName,
                sceneName,
                (session, outPath) =>
                {
                    var window = windowFactory();
                    return session.CaptureWindow(sceneName, window, outPath, options, notes);
                },
                group,
                notes);
        }
    }
}
