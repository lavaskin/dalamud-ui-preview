using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace DalamudUiPreview;

/// <summary>
/// The headless renderer. It owns the process's only OpenGL context, so only one session can
/// exist at a time. Each capture runs in a fresh ImGui context sharing the session's fonts, so
/// no state (open tabs, scroll, focus, leaked style pushes) carries over between scenes.
/// </summary>
public sealed unsafe class PreviewSession : IDisposable
{
    private static PreviewSession? _live;
    private static List<ImGuiAssertion>? _assertSink;

    // Owns the font atlas that every capture context shares. Never used to draw frames.
    private readonly ImGuiContextPtr _fontContext;
    private readonly ImFontAtlasPtr _fontAtlas;
    private readonly List<IntPtr> _allocatedRanges = [];
    private readonly PreviewInput _input = new();
    private readonly bool _applyDalamudStyle;
    private bool _nativeInited;
    private bool _disposed;

    public ImFontPtr DefaultFont { get; }
    public ImFontPtr IconFont { get; }
    public ImFontPtr MonoFont { get; }

    /// <summary>Which font files were loaded; null where Dalamud's font wasn't found and a fallback was used.</summary>
    public FontSources Fonts { get; }

    public string RendererInfo { get; }

    public PreviewSession(SessionOptions? options = null)
    {
        options ??= new SessionOptions();
        if (_live is not null)
            throw new InvalidOperationException("Only one PreviewSession can exist at a time; dispose the other one first.");

        NativePreview.EnsureLoaded();
        _live = this;

        try
        {
            _applyDalamudStyle = options.ApplyDalamudStyle;
            _fontContext = ImGui.CreateContext();
            ImGui.SetCurrentContext(_fontContext);
            var io = ImGui.GetIO();
            io.IniFilename = null;
            _fontAtlas = io.Fonts;

            var assetsDir = ResolveAssetsDirectory(options.AssetsDirectory);
            if (assetsDir is null)
                Console.Error.WriteLine("[dalamud-ui-preview] Dalamud's UIRes fonts weren't found (set DALAMUD_ASSETS); using system fonts, and icons will render as '?'.");

            (DefaultFont, var defaultPath) = LoadMainFont(assetsDir, options.FontSize);
            (IconFont, var iconPath) = LoadIconFont(assetsDir, options.IconFontSize);
            (MonoFont, var monoPath) = LoadMonoFont(assetsDir, options.MonoFontSize, DefaultFont);
            Fonts = new FontSources(defaultPath, iconPath, monoPath);
            if (assetsDir is not null && iconPath is null)
                Console.Error.WriteLine($"[dalamud-ui-preview] No FontAwesome font in {assetsDir}; icons will render as '?'.");

            NativePreview.igCustom_SetAssertCallback(&OnAssert);

            var rc = NativePreview.preview_init();
            if (rc != 0)
                throw new InvalidOperationException($"Headless OpenGL preview initialization failed (code {rc}).");
            _nativeInited = true;

            var infoPtr = NativePreview.preview_get_renderer_info();
            RendererInfo = infoPtr != IntPtr.Zero ? (Marshal.PtrToStringUTF8(infoPtr) ?? "unknown") : "unknown";
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Renders one ImGui window, drawn by <paramref name="drawContent"/>, at the size in <paramref name="options"/>.</summary>
    /// <param name="beforeBegin">Runs before ImGui.Begin each frame, like a Dalamud window's PreDraw.</param>
    /// <param name="afterEnd">Runs after ImGui.End each frame, like a Dalamud window's PostDraw.</param>
    /// <param name="shouldDraw">Checked first each frame; when it returns false the window isn't drawn that frame.</param>
    public CaptureResult Capture(
        string sceneName,
        string windowTitle,
        Action drawContent,
        string outputPngPath,
        CaptureOptions? options = null,
        string? notes = null,
        Action? beforeBegin = null,
        Action? afterEnd = null,
        Func<bool>? shouldDraw = null)
    {
        options ??= new CaptureOptions();
        var canvasW = options.Width + options.Padding * 2;
        var canvasH = options.Height + options.Padding * 2;

        var assertions = CaptureRaw(
            () =>
            {
                if (shouldDraw?.Invoke() == false)
                    return;
                beforeBegin?.Invoke();
                ImGui.SetNextWindowPos(new Vector2(options.Padding, options.Padding), ImGuiCond.Always);
                ImGui.SetNextWindowSize(new Vector2(options.Width, options.Height), ImGuiCond.Always);
                var open = true;
                var visible = options.ShowCloseButton
                    ? ImGui.Begin(windowTitle, ref open, options.WindowFlags)
                    : ImGui.Begin(windowTitle, options.WindowFlags);
                if (visible)
                    drawContent();
                ImGui.End();
                afterEnd?.Invoke();
            },
            outputPngPath,
            canvasW,
            canvasH,
            options.Frames,
            options.BackdropColor,
            options.OnFrame);

        return new CaptureResult(
            sceneName,
            windowTitle,
            Path.GetFullPath(outputPngPath),
            canvasW,
            canvasH,
            options.Width,
            options.Height,
            notes)
        {
            Assertions = assertions,
        };
    }

    /// <summary>
    /// Runs <paramref name="drawFrame"/> for <paramref name="frames"/> frames in a fresh ImGui
    /// context and saves the last one as a PNG.
    /// </summary>
    /// <returns>The ImGui assertions that failed along the way.</returns>
    public IReadOnlyList<ImGuiAssertion> CaptureRaw(
        Action drawFrame,
        string outputPngPath,
        int canvasWidth,
        int canvasHeight,
        int frames = 4,
        Vector4? backdropColor = null,
        Action<int, PreviewInput>? onFrame = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var bg = backdropColor ?? new Vector4(0.11f, 0.13f, 0.17f, 1.0f);
        var rgba = new byte[canvasWidth * canvasHeight * 4];
        var totalFrames = Math.Max(1, frames);
        var assertions = new List<ImGuiAssertion>();

        var ctx = ImGui.CreateContext(_fontAtlas);
        ImGui.SetCurrentContext(ctx);
        _assertSink = assertions;
        var attached = false;
        try
        {
            var io = ImGui.GetIO();
            io.IniFilename = null;
            io.FontDefault = DefaultFont;
            if (_applyDalamudStyle)
                DalamudTheme.ApplyStandard();

            var attachRc = NativePreview.preview_attach_context();
            if (attachRc != 0)
                throw new InvalidOperationException($"preview_attach_context failed with code {attachRc}");
            attached = true;

            for (var frame = 0; frame < totalFrames; frame++)
            {
                onFrame?.Invoke(frame, _input);
                var beginRc = NativePreview.preview_begin_frame(canvasWidth, canvasHeight);
                if (beginRc != 0)
                    throw new InvalidOperationException($"preview_begin_frame failed with code {beginRc}");

                drawFrame();

                var isLast = frame == totalFrames - 1;
                fixed (byte* ptr = rgba)
                {
                    var renderRc = NativePreview.preview_render(isLast ? ptr : null, bg.X, bg.Y, bg.Z, bg.W);
                    if (renderRc != 0)
                        throw new InvalidOperationException($"preview_render failed with code {renderRc}");
                }
            }
        }
        finally
        {
            if (attached)
                NativePreview.preview_detach_context();
            ImGui.DestroyContext(ctx);
            ImGui.SetCurrentContext(_fontContext);
            _assertSink = null;
        }

        PngWriter.WriteRgba(outputPngPath, canvasWidth, canvasHeight, rgba);
        return assertions;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnAssert(byte* expr, byte* file, int line)
    {
        var assertion = new ImGuiAssertion(
            Marshal.PtrToStringUTF8((IntPtr)expr) ?? "?",
            Marshal.PtrToStringUTF8((IntPtr)file) ?? "?",
            line);
        if (_assertSink is not null)
            _assertSink.Add(assertion);
        else
            Console.Error.WriteLine($"[dalamud-ui-preview] ImGui assertion failed: {assertion}");
    }

    private (ImFontPtr Font, string? Path) LoadMainFont(string? assetsDir, float fontSize)
    {
        IEnumerable<string> dalamudFonts = assetsDir is null
            ? []
            : new[] { "NotoSansCJKjp-Medium.otf", "NotoSansCJK-Medium.ttc", "NotoSansCJK-Regular.ttc" }.Select(f => Path.Combine(assetsDir, f));
        string[] systemFonts =
        [
            "/usr/share/fonts/noto/NotoSans-Medium.ttf",
            "/usr/share/fonts/noto/NotoSans-Regular.ttf",
            "/usr/share/fonts/truetype/noto/NotoSans-Medium.ttf",
            "/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/TTF/DejaVuSans.ttf",
        ];

        var dalamudPath = dalamudFonts.FirstOrDefault(File.Exists);
        var path = dalamudPath ?? systemFonts.FirstOrDefault(File.Exists);
        if (path is null)
            return (_fontAtlas.AddFontDefault(), null);

        // Latin, Latin-1 and Latin Extended A/B, general punctuation, arrows, enclosed
        // alphanumerics and geometric shapes.
        var ranges = AllocRanges([0x0020, 0x024F, 0x2000, 0x206F, 0x2190, 0x21FF, 0x2460, 0x24FF, 0x25A0, 0x25FF, 0]);
        return (_fontAtlas.AddFontFromFileTTF(path, fontSize, default, ranges), dalamudPath);
    }

    private (ImFontPtr Font, string? Path) LoadIconFont(string? assetsDir, float iconSize)
    {
        if (assetsDir is null)
            return (default, null);

        var path = new[] { "FontAwesomeFreeSolid.otf", "FontAwesome710FreeSolid.otf" }
            .Select(f => Path.Combine(assetsDir, f))
            .FirstOrDefault(File.Exists);
        if (path is null)
            return (default, null);

        // Like Dalamud's IconFont: every glyph exactly one font-size wide.
        var ranges = AllocRanges([0xE005, 0xF8FF, 0]);
        var cfg = ImGui.ImFontConfig();
        cfg.GlyphMinAdvanceX = iconSize;
        cfg.GlyphMaxAdvanceX = iconSize;
        cfg.PixelSnapH = true;
        var font = _fontAtlas.AddFontFromFileTTF(path, iconSize, cfg, ranges);
        cfg.Destroy();
        return (font, path);
    }

    private (ImFontPtr Font, string? Path) LoadMonoFont(string? assetsDir, float monoSize, ImFontPtr fallback)
    {
        var dalamudPath = assetsDir is null ? null : Path.Combine(assetsDir, "Inconsolata-Regular.ttf");
        if (dalamudPath is not null && !File.Exists(dalamudPath))
            dalamudPath = null;
        var path = dalamudPath ?? new[]
        {
            "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf",
            "/usr/share/fonts/TTF/DejaVuSansMono.ttf",
        }.FirstOrDefault(File.Exists);
        if (path is null)
            return (fallback, null);

        var ranges = AllocRanges([0x0020, 0x024F, 0x2000, 0x206F, 0]);
        return (_fontAtlas.AddFontFromFileTTF(path, monoSize, default, ranges), dalamudPath);
    }

    private ushort* AllocRanges(ushort[] ranges)
    {
        var ptr = Marshal.AllocHGlobal(ranges.Length * sizeof(ushort));
        Marshal.Copy((short[])(object)ranges, 0, ptr, ranges.Length);
        _allocatedRanges.Add(ptr);
        return (ushort*)ptr;
    }

    private static string? ResolveAssetsDirectory(string? explicitDir)
    {
        if (!string.IsNullOrWhiteSpace(explicitDir) && Directory.Exists(explicitDir))
            return explicitDir;

        var env = Environment.GetEnvironmentVariable("DALAMUD_ASSETS");
        if (!string.IsNullOrWhiteSpace(env))
        {
            var uiRes = Path.Combine(env, "UIRes");
            if (Directory.Exists(uiRes))
                return uiRes;
            if (Directory.Exists(env))
                return env;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var devUiRes = Path.Combine(home, ".xlcore", "dalamudAssets", "dev", "UIRes");
        if (Directory.Exists(devUiRes))
            return devUiRes;

        // Otherwise the most recently updated version folder.
        var assetsRoot = Path.Combine(home, ".xlcore", "dalamudAssets");
        if (!Directory.Exists(assetsRoot))
            return null;
        return new DirectoryInfo(assetsRoot).GetDirectories()
            .Select(d => new DirectoryInfo(Path.Combine(d.FullName, "UIRes")))
            .Where(d => d.Exists)
            .OrderByDescending(d => d.LastWriteTimeUtc)
            .FirstOrDefault()?.FullName;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeInited)
            NativePreview.preview_shutdown();
        NativePreview.igCustom_SetAssertCallback(null);
        if (!_fontContext.IsNull)
            ImGui.DestroyContext(_fontContext);
        foreach (var ptr in _allocatedRanges)
            Marshal.FreeHGlobal(ptr);
        _allocatedRanges.Clear();
        if (_live == this)
            _live = null;
    }
}

/// <summary>The font files a session loaded. Null means Dalamud's font wasn't found and a system font (or none) stood in.</summary>
public sealed record FontSources(string? Default, string? Icon, string? Mono);
