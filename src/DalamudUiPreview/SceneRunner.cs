using System.Net;
using System.Text;
using System.Text.Json;

namespace DalamudUiPreview;

public sealed class SceneRunner
{
    private sealed record SceneEntry(
        string Name,
        string Title,
        string? Group,
        string? Notes,
        Func<PreviewSession, string, CaptureResult> Render);

    private readonly List<SceneEntry> _scenes = [];
    private readonly List<Action<PreviewSession>> _sessionHooks = [];
    private readonly SessionOptions _sessionOptions;

    public SceneRunner(SessionOptions? sessionOptions = null)
    {
        _sessionOptions = sessionOptions ?? new SessionOptions();
    }

    public SceneRunner ConfigureSession(Action<PreviewSession> hook)
    {
        _sessionHooks.Add(hook);
        return this;
    }

    public SceneRunner Add(
        string name,
        string windowTitle,
        Action drawContent,
        CaptureOptions? options = null,
        string? group = null,
        string? notes = null)
    {
        _scenes.Add(new SceneEntry(
            name,
            windowTitle,
            group,
            notes,
            (session, outPath) => session.Capture(name, windowTitle, drawContent, outPath, options, notes)));
        return this;
    }

    public SceneRunner AddRaw(
        string name,
        string title,
        Func<PreviewSession, string, CaptureResult> render,
        string? group = null,
        string? notes = null)
    {
        _scenes.Add(new SceneEntry(name, title, group, notes, render));
        return this;
    }

    public int Run(string[] args)
    {
        var outDir = Path.GetFullPath("renders");
        var filters = new List<string>();
        var writeGallery = true;
        var writeManifest = true;
        var listOnly = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--out" or "-o" when i + 1 < args.Length:
                    outDir = Path.GetFullPath(args[++i]);
                    break;
                case "--scene" or "-s" when i + 1 < args.Length:
                    filters.Add(args[++i]);
                    break;
                case "--no-gallery":
                    writeGallery = false;
                    break;
                case "--no-manifest":
                    writeManifest = false;
                    break;
                case "--list":
                    listOnly = true;
                    break;
                case "--help" or "-h":
                    PrintUsage();
                    return 0;
            }
        }

        if (listOnly)
        {
            foreach (var s in _scenes)
                Console.WriteLine(s.Name);
            return 0;
        }

        var selected = filters.Count == 0
            ? _scenes
            : _scenes.Where(s => filters.Any(f => s.Name.Contains(f, StringComparison.OrdinalIgnoreCase))).ToList();

        if (selected.Count == 0)
        {
            Console.Error.WriteLine($"No scenes matched filter(s): {string.Join(", ", filters)}");
            return 2;
        }

        Directory.CreateDirectory(outDir);

        using var session = new PreviewSession(_sessionOptions);
        foreach (var hook in _sessionHooks)
            hook(session);

        var results = new List<(CaptureResult Result, string? Group)>();
        foreach (var scene in selected)
        {
            var fileName = $"{SanitizeFileName(scene.Name)}.png";
            var outPath = Path.Combine(outDir, fileName);
            var result = scene.Render(session, outPath);
            results.Add((result, scene.Group));
            Console.WriteLine($"Rendered {fileName} ({result.CanvasWidth}x{result.CanvasHeight})");
        }

        if (writeManifest)
            WriteManifest(outDir, session.RendererInfo, results);

        if (writeGallery)
            WriteGallery(outDir, session.RendererInfo, results);

        return 0;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: <preview-app> [options]");
        Console.WriteLine("  --out, -o <dir>       Output directory for PNGs (default: ./renders)");
        Console.WriteLine("  --scene, -s <filter>  Render only scenes matching substring (repeatable)");
        Console.WriteLine("  --list                List registered scene names and exit");
        Console.WriteLine("  --no-gallery          Skip generating gallery.html");
        Console.WriteLine("  --no-manifest         Skip generating manifest.json");
    }

    private static void WriteManifest(
        string outDir,
        string renderer,
        List<(CaptureResult Result, string? Group)> results)
    {
        var payload = new
        {
            renderer,
            generatedAtUtc = DateTime.UtcNow,
            scenes = results.Select(r => new
            {
                name = r.Result.SceneName,
                title = r.Result.Title,
                group = r.Group,
                file = Path.GetFileName(r.Result.OutputPath),
                path = r.Result.OutputPath,
                windowWidth = r.Result.WindowWidth,
                windowHeight = r.Result.WindowHeight,
                canvasWidth = r.Result.CanvasWidth,
                canvasHeight = r.Result.CanvasHeight,
                notes = r.Result.Notes,
            }),
        };

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(outDir, "manifest.json"), json);
    }

    private static void WriteGallery(
        string outDir,
        string renderer,
        List<(CaptureResult Result, string? Group)> results)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!doctype html><html><head><meta charset='utf-8'><title>Dalamud UI Preview</title>");
        sb.AppendLine("<style>body{font-family:system-ui,sans-serif;background:#11141a;color:#e6eaf0;margin:0;padding:24px;}h1{margin:0 0 6px;}p.sub{color:#9aa4b2;margin:0 0 24px;font-size:13px;}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(500px,1fr));gap:20px;}.card{background:#1a1f28;border:1px solid #2b3342;border-radius:10px;padding:16px;}.badge{display:inline-block;font-size:11px;padding:2px 8px;border-radius:999px;background:#4a1d1d;color:#ffd5d5;margin-bottom:6px;}.title{font-weight:600;font-size:15px;margin-bottom:4px;}.meta{font-size:12px;color:#9aa4b2;margin-bottom:10px;}img{width:100%;height:auto;border-radius:6px;border:1px solid #2b3342;display:block;}</style></head><body>");
        sb.AppendLine($"<h1>Dalamud UI Preview</h1><p class='sub'>Headless Dear ImGui render via {WebUtility.HtmlEncode(renderer)}</p><div class='grid'>");
        foreach (var (res, group) in results)
        {
            var file = Path.GetFileName(res.OutputPath);
            sb.AppendLine("<div class='card'>");
            if (!string.IsNullOrWhiteSpace(group))
                sb.AppendLine($"<div class='badge'>{WebUtility.HtmlEncode(group)}</div>");
            sb.AppendLine($"<div class='title'>{WebUtility.HtmlEncode(res.SceneName)}</div>");
            var meta = $"{res.WindowWidth}×{res.WindowHeight}" + (string.IsNullOrWhiteSpace(res.Notes) ? "" : $" — {res.Notes}");
            sb.AppendLine($"<div class='meta'>{WebUtility.HtmlEncode(meta)}</div>");
            sb.AppendLine($"<a href='{Uri.EscapeDataString(file)}' target='_blank'><img src='{Uri.EscapeDataString(file)}' alt='{WebUtility.HtmlEncode(res.SceneName)}'/></a>");
            sb.AppendLine("</div>");
        }
        sb.AppendLine("</div></body></html>");
        File.WriteAllText(Path.Combine(outDir, "gallery.html"), sb.ToString());
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
            sb.Append(invalid.Contains(ch) || ch == ' ' ? '-' : ch);
        return sb.ToString();
    }
}
