using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using HexaGen.Runtime;

namespace DalamudUiPreview;

/// <summary>The preview_* exports of native/headless_gl.cpp, plus loading cimgui.so for Dalamud.Bindings.ImGui.</summary>
internal static unsafe class NativePreview
{
    private const string Lib = "cimgui";
    private static bool _resolverRegistered;
    private static IntPtr _nativeHandle;

    public static void EnsureLoaded()
    {
        if (_resolverRegistered)
            return;

        var soPath = FindNativeLibrary()
            ?? throw new FileNotFoundException(
                "Could not locate Linux native 'cimgui.so'. Run './scripts/setup.sh' first or set DALAMUD_UI_PREVIEW_NATIVE.");

        _nativeHandle = NativeLibrary.Load(soPath);
        _resolverRegistered = true;

        var dir = Path.GetDirectoryName(soPath);
        if (!string.IsNullOrEmpty(dir))
            LibraryLoader.CustomLoadFolders.Add(dir);

        // Dalamud.Bindings.ImGui asks for "cimgui" (cimgui.dll on Windows); point it at the .so.
        NativeLibrary.SetDllImportResolver(typeof(ImGui).Assembly, Resolve);
        NativeLibrary.SetDllImportResolver(typeof(NativePreview).Assembly, Resolve);
    }

    private static IntPtr Resolve(string libraryName, System.Reflection.Assembly assembly, DllImportSearchPath? searchPath)
        => libraryName.Contains("cimgui", StringComparison.OrdinalIgnoreCase) ? _nativeHandle : IntPtr.Zero;

    private static string? FindNativeLibrary()
    {
        var env = Environment.GetEnvironmentVariable("DALAMUD_UI_PREVIEW_NATIVE");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
            return Path.GetFullPath(env);

        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "cimgui.so"),
            Path.Combine(AppContext.BaseDirectory, "runtimes", "linux-x64", "native", "cimgui.so"),
        };

        foreach (var path in candidates)
        {
            if (File.Exists(path))
                return path;
        }

        // Walk upward to find repo native/bin/linux-x64/cimgui.so during development
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && current is not null; i++, current = current.Parent)
        {
            var probe = Path.Combine(current.FullName, "native", "bin", "linux-x64", "cimgui.so");
            if (File.Exists(probe))
                return probe;
        }

        return null;
    }

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int preview_init();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr preview_get_renderer_info();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int preview_attach_context();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern void preview_detach_context();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int preview_begin_frame(int width, int height);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern int preview_render(byte* outRgba, float bgR, float bgG, float bgB, float bgA);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern void preview_shutdown();

    /// <summary>
    /// From gc-cimgui's cimgui_impl.cpp. Dalamud's IM_ASSERT (cimgui_user.h) calls this
    /// callback when an assertion fails and then carries on; with no callback it does nothing.
    /// </summary>
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern void igCustom_SetAssertCallback(delegate* unmanaged[Cdecl]<byte*, byte*, int, void> callback);
}
