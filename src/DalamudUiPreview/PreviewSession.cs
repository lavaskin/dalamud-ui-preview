using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace DalamudUiPreview;

public sealed unsafe class PreviewSession : IDisposable
{
    private readonly ImGuiContextPtr _ctx;
    private readonly List<IntPtr> _allocatedRanges = [];
    private readonly PreviewInput _input = new();
    private bool _disposed;

    public ImFontPtr DefaultFont { get; }
    public ImFontPtr IconFont { get; }
    public ImFontPtr MonoFont { get; }
    public string RendererInfo { get; }

    public PreviewSession(SessionOptions? options = null)
    {
        options ??= new SessionOptions();
        NativePreview.EnsureLoaded();

        _ctx = ImGui.CreateContext();
        ImGui.SetCurrentContext(_ctx);

        var io = ImGui.GetIO();
        io.IniFilename = null;

        var assetsDir = ResolveAssetsDirectory(options.AssetsDirectory);
        DefaultFont = LoadMainFont(io, assetsDir, options.FontSize);
        IconFont = LoadIconFont(io, assetsDir, options.IconFontSize);
        MonoFont = LoadMonoFont(io, assetsDir, options.MonoFontSize);

        if (options.ApplyDalamudStyle)
            DalamudTheme.ApplyStandard();

        var rc = NativePreview.preview_init(options.InitialWidth, options.InitialHeight);
        if (rc != 0)
            throw new InvalidOperationException($"Headless OpenGL preview initialization failed (code {rc}).");

        var infoPtr = NativePreview.preview_get_renderer_info();
        RendererInfo = infoPtr != IntPtr.Zero ? (Marshal.PtrToStringUTF8(infoPtr) ?? "unknown") : "unknown";
    }

    public CaptureResult Capture(
        string sceneName,
        string windowTitle,
        Action drawContent,
        string outputPngPath,
        CaptureOptions? options = null,
        string? notes = null)
    {
        options ??= new CaptureOptions();
        var canvasW = options.Width + options.Padding * 2;
        var canvasH = options.Height + options.Padding * 2;

        CaptureRaw(
            () =>
            {
                ImGui.SetNextWindowPos(new Vector2(options.Padding, options.Padding), ImGuiCond.Always);
                ImGui.SetNextWindowSize(new Vector2(options.Width, options.Height), ImGuiCond.Always);
                var open = true;
                if (ImGui.Begin(windowTitle, ref open, options.WindowFlags))
                {
                    drawContent();
                }
                ImGui.End();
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
            notes);
    }

    public void CaptureRaw(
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

        for (var frame = 0; frame < totalFrames; frame++)
        {
            onFrame?.Invoke(frame, _input);
            var beginRc = NativePreview.preview_begin_frame(canvasWidth, canvasHeight);
            if (beginRc != 0)
                throw new InvalidOperationException($"preview_begin_frame failed with code {beginRc}");

            drawFrame();

            fixed (byte* ptr = rgba)
            {
                var renderRc = NativePreview.preview_render_to_rgba(ptr, bg.X, bg.Y, bg.Z, bg.W);
                if (renderRc != 0)
                    throw new InvalidOperationException($"preview_render_to_rgba failed with code {renderRc}");
            }
        }

        _input.Reset();
        PngWriter.WriteRgba(outputPngPath, canvasWidth, canvasHeight, rgba);
    }

    private ImFontPtr LoadMainFont(ImGuiIOPtr io, string? assetsDir, float fontSize)
    {
        var candidates = new List<string>();
        if (assetsDir is not null)
        {
            candidates.Add(Path.Combine(assetsDir, "NotoSansCJKjp-Medium.otf"));
            candidates.Add(Path.Combine(assetsDir, "NotoSansCJK-Medium.ttc"));
            candidates.Add(Path.Combine(assetsDir, "NotoSansCJK-Regular.ttc"));
        }
        candidates.Add("/usr/share/fonts/noto/NotoSans-Medium.ttf");
        candidates.Add("/usr/share/fonts/noto/NotoSans-Regular.ttf");
        candidates.Add("/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf");
        candidates.Add("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf");
        candidates.Add("/usr/share/fonts/TTF/DejaVuSans.ttf");

        foreach (var path in candidates)
        {
            if (!File.Exists(path))
                continue;

            var ranges = AllocRanges([0x0020, 0x00FF, 0x2000, 0x206F, 0x2190, 0x21FF, 0]);
            return io.Fonts.AddFontFromFileTTF(path, fontSize, default, ranges);
        }

        return io.Fonts.AddFontDefault();
    }

    private ImFontPtr LoadIconFont(ImGuiIOPtr io, string? assetsDir, float iconSize)
    {
        if (assetsDir is null)
            return default;

        var candidates = new[]
        {
            Path.Combine(assetsDir, "FontAwesomeFreeSolid.otf"),
            Path.Combine(assetsDir, "FontAwesome710FreeSolid.otf"),
        };

        foreach (var path in candidates)
        {
            if (!File.Exists(path))
                continue;

            var ranges = AllocRanges([0xE005, 0xF8FF, 0]);
            var cfg = ImGui.ImFontConfig();
            cfg.GlyphMinAdvanceX = iconSize + 1f;
            cfg.PixelSnapH = true;
            var font = io.Fonts.AddFontFromFileTTF(path, iconSize, cfg, ranges);
            cfg.Destroy();
            return font;
        }

        return default;
    }

    private ImFontPtr LoadMonoFont(ImGuiIOPtr io, string? assetsDir, float monoSize)
    {
        var candidates = new List<string>();
        if (assetsDir is not null)
            candidates.Add(Path.Combine(assetsDir, "Inconsolata-Regular.ttf"));
        candidates.Add("/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf");
        candidates.Add("/usr/share/fonts/TTF/DejaVuSansMono.ttf");

        foreach (var path in candidates)
        {
            if (!File.Exists(path))
                continue;

            var ranges = AllocRanges([0x0020, 0x00FF, 0x2000, 0x206F, 0]);
            return io.Fonts.AddFontFromFileTTF(path, monoSize, default, ranges);
        }

        return DefaultFont;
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

        var assetsRoot = Path.Combine(home, ".xlcore", "dalamudAssets");
        if (Directory.Exists(assetsRoot))
        {
            foreach (var dir in Directory.GetDirectories(assetsRoot))
            {
                var probe = Path.Combine(dir, "UIRes");
                if (Directory.Exists(probe))
                    return probe;
            }
        }

        return null;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        NativePreview.preview_shutdown();
        ImGui.DestroyContext(_ctx);
        foreach (var ptr in _allocatedRanges)
            Marshal.FreeHGlobal(ptr);
        _allocatedRanges.Clear();
    }
}
