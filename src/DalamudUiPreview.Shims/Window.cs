using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using DalamudUiPreview;

namespace Dalamud.Interface.Windowing
{
    /// <summary>
    /// Dalamud's Window, with the same public members and defaults. The members that only mean
    /// something in game (sounds, pinning, click-through, fades, title bar buttons) are kept so
    /// plugin windows compile, but the preview doesn't act on them.
    /// </summary>
    public abstract class Window
    {
        protected Window(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None, bool forceMainWindow = false)
        {
            WindowName = name;
            Flags = flags;
            ForceMainWindow = forceMainWindow;
        }

        protected Window(string name)
            : this(name, ImGuiWindowFlags.None)
        {
        }

        public string? Namespace { get; set; }
        public string WindowName { get; set; }
        public bool IsFocused { get; set; }
        public bool IsHovered { get; set; }
        public bool RespectCloseHotkey { get; set; } = true;
        public bool InhibitAtkCollision { get; set; } = true;
        public bool DisableWindowSounds { get; set; }
        public uint OnOpenSfxId { get; set; } = 23u;
        public uint OnCloseSfxId { get; set; } = 24u;
        public bool DisableFadeInFadeOut { get; set; }
        public Vector2? Position { get; set; }
        public ImGuiCond PositionCondition { get; set; }
        public Vector2? Size { get; set; }
        public ImGuiCond SizeCondition { get; set; }
        public WindowSizeConstraints? SizeConstraints { get; set; }
        public bool? Collapsed { get; set; }
        public ImGuiCond CollapsedCondition { get; set; }
        public ImGuiWindowFlags Flags { get; set; }
        public bool ForceMainWindow { get; set; }
        public float? BgAlpha { get; set; }
        public bool ShowCloseButton { get; set; } = true;
        public bool AllowPinning { get; set; } = true;
        public bool AllowClickthrough { get; set; } = true;
        public bool AllowBackgroundBlur { get; set; } = true;

        public bool IsPinned
        {
            get => field && AllowPinning;
            set;
        }

        public bool IsClickthrough
        {
            get => field && AllowClickthrough;
            set;
        }

        public List<TitleBarButton> TitleBarButtons { get; set; } = [];
        public bool IsOpen { get; set; }
        public bool RequestFocus { get; set; }

        public bool IsTopMost
        {
            get => field && AllowClickthrough;
            set;
        }

        public void Toggle() => IsOpen ^= true;

        public void BringToFront()
        {
            if (IsOpen)
                RequestFocus = true;
        }

        public virtual void PreOpenCheck() { }
        public virtual bool DrawConditions() => true;
        public virtual void PreDraw() { }
        public virtual void PostDraw() { }
        public abstract void Draw();
        public virtual void OnOpen() { }
        public virtual void OnClose() { }
        public virtual void OnSafeToRemove() { }
        public virtual void Update() { }
    }

    public sealed class WindowSystem
    {
        private readonly List<Window> _windows = [];

        public WindowSystem(string? imNamespace = null) => Namespace = imNamespace;

        public string? Namespace { get; set; }
        public IReadOnlyList<Window> Windows => _windows;

        public void AddWindow(Window window) => _windows.Add(window);
        public void RemoveWindow(Window window) => _windows.Remove(window);
        public void RemoveAllWindows() => _windows.Clear();

        /// <summary>Draws every open window the way Dalamud's WindowSystem does, minus the in-game extras.</summary>
        public void Draw()
        {
            foreach (var window in _windows)
            {
                window.PreOpenCheck();
                if (!window.IsOpen)
                    continue;
                window.Update();
                if (!window.DrawConditions())
                    continue;

                window.PreDraw();
                if (window.Position.HasValue)
                    ImGui.SetNextWindowPos(window.Position.Value * ImGuiHelpers.GlobalScale, window.PositionCondition);
                if (window.Size.HasValue)
                    ImGui.SetNextWindowSize(window.Size.Value * ImGuiHelpers.GlobalScale, window.SizeCondition);
                if (window.Collapsed.HasValue)
                    ImGui.SetNextWindowCollapsed(window.Collapsed.Value, window.CollapsedCondition);
                WindowHosting.ApplyConstraintsAndBgAlpha(window);

                var open = window.IsOpen;
                var visible = window.ShowCloseButton
                    ? ImGui.Begin(window.WindowName, ref open, window.Flags)
                    : ImGui.Begin(window.WindowName, window.Flags);
                if (visible)
                    window.Draw();
                ImGui.End();
                window.PostDraw();

                if (window.IsOpen && !open)
                {
                    window.IsOpen = false;
                    window.OnClose();
                }
            }
        }
    }

    internal static class WindowHosting
    {
        /// <summary>A window's size constraints, scaled, with max &lt; min meaning "no maximum" like Dalamud.</summary>
        public static (Vector2 Min, Vector2 Max)? ScaledConstraints(Window window)
        {
            if (!window.SizeConstraints.HasValue)
                return null;
            var min = window.SizeConstraints.Value.MinimumSize;
            var max = window.SizeConstraints.Value.MaximumSize;
            if (max.X < min.X || max.Y < min.Y)
                max = new Vector2(float.MaxValue);
            return (min * ImGuiHelpers.GlobalScale, max * ImGuiHelpers.GlobalScale);
        }

        public static void ApplyConstraintsAndBgAlpha(Window window)
        {
            if (ScaledConstraints(window) is var (min, max))
                ImGui.SetNextWindowSizeConstraints(min, max);
            if (window.BgAlpha.HasValue)
                ImGui.SetNextWindowBgAlpha(window.BgAlpha.Value);
        }
    }
}

namespace DalamudUiPreview.Shims
{
    using Dalamud.Interface.Windowing;

    public static class DalamudShimExtensions
    {
        public static void BindDalamudFonts(this PreviewSession session)
        {
            UiBuilder.DefaultFont = session.DefaultFont;
            UiBuilder.IconFont = session.IconFont;
            UiBuilder.IconFontFixedWidth = session.IconFont;
            UiBuilder.MonoFont = session.MonoFont;
        }

        /// <summary>
        /// Captures a Dalamud window the way Dalamud draws it: PreOpenCheck and OnOpen once;
        /// then each frame Update, DrawConditions, PreDraw before ImGui.Begin, the window's own
        /// flags, close button, collapsed state, size constraints and background alpha, Draw
        /// only while Begin returns true, and PostDraw after ImGui.End. Position is the
        /// preview's: the window always sits at the capture's padding. The capture size comes from
        /// <paramref name="options"/>, or the window's Size when none is given, clamped to the
        /// window's size constraints.
        /// </summary>
        public static CaptureResult CaptureWindow(
            this PreviewSession session,
            string sceneName,
            Window window,
            string outputPngPath,
            CaptureOptions? options = null,
            string? notes = null)
        {
            session.BindDalamudFonts();
            window.PreOpenCheck();
            window.IsOpen = true;
            window.OnOpen();

            var opts = options ?? new CaptureOptions
            {
                Width = (int)(window.Size?.X ?? 800),
                Height = (int)(window.Size?.Y ?? 500),
            };

            // Size constraints apply at scale 1 here; the preview doesn't scale the UI.
            if (WindowHosting.ScaledConstraints(window) is var (min, max))
            {
                var width = (int)Math.Clamp(opts.Width, min.X, max.X);
                var height = (int)Math.Clamp(opts.Height, min.Y, max.Y);
                if (width != opts.Width || height != opts.Height)
                {
                    Console.Error.WriteLine(
                        $"[dalamud-ui-preview] {sceneName}: {opts.Width}x{opts.Height} is outside {window.WindowName}'s size constraints; capturing at {width}x{height}.");
                    opts = opts with { Width = width, Height = height };
                }
            }

            opts = opts with
            {
                WindowFlags = opts.WindowFlags | window.Flags,
                ShowCloseButton = opts.ShowCloseButton && window.ShowCloseButton,
            };

            var warnedHidden = false;
            return session.Capture(
                sceneName,
                window.WindowName,
                window.Draw,
                outputPngPath,
                opts,
                notes,
                beforeBegin: () =>
                {
                    window.PreDraw();
                    if (window.Collapsed.HasValue)
                        ImGui.SetNextWindowCollapsed(window.Collapsed.Value, window.CollapsedCondition);
                    WindowHosting.ApplyConstraintsAndBgAlpha(window);
                },
                afterEnd: window.PostDraw,
                shouldDraw: () =>
                {
                    window.Update();
                    if (window.DrawConditions())
                        return true;
                    if (!warnedHidden)
                        Console.Error.WriteLine($"[dalamud-ui-preview] {sceneName}: {window.WindowName}'s DrawConditions() returned false, so it isn't drawn, as in game.");
                    warnedHidden = true;
                    return false;
                });
        }

        public static SceneRunner AddWindow(
            this SceneRunner runner,
            string sceneName,
            Func<Window> windowFactory,
            CaptureOptions? options = null,
            string? group = null,
            string? notes = null)
        {
            return runner.AddRaw(
                sceneName,
                sceneName,
                (session, outPath) => session.CaptureWindow(sceneName, windowFactory(), outPath, options, notes),
                group,
                notes);
        }
    }
}
