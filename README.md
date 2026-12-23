# dalamud-ui-preview

Headless Dear ImGui screenshot harness for **AI coding agents** building [Dalamud](https://github.com/goatcorp/Dalamud) (FINAL FANTASY XIV) plugins.

When coding agents build web UIs, they can launch a dev server, take screenshots at multiple sizes, click through tabs, and fix visual bugs before handing the work off. When building Dalamud plugins, agents normally fly blind — they can run `dotnet build`, but have no way to see what a `Window` actually looks like until a human launches FFXIV and loads the DLL.

`dalamud-ui-preview` closes that loop. It compiles your plugin's **actual, unmodified C# ImGui UI code** against Dalamud's own `Dalamud.Bindings.ImGui.dll` and a native Linux build of Dalamud's exact `gc-cimgui` fork, renders it offscreen with EGL + OpenGL 3.3 using Dalamud's real default theme and fonts, and writes PNG screenshots + a JSON manifest in ~1–2 seconds — **no FFXIV, no Wine, no HTML/CSS guesswork**.

![Sample Dalamud plugin rendered headlessly](docs/images/overview-default.png)

## Why real Dear ImGui instead of HTML/CSS mockups?

The bugs you actually want an agent to catch before launching the game are ImGui-specific:
- `SizingFixedFit` columns with long text crushing an adjacent `WidthStretch` column down to 2 characters
- Wrong `SetCursorPosX` / `GetContentRegionAvail()` math on right-aligned buttons
- FontAwesome icon button widths clipping inside fixed table columns
- Truncation, wrapping, disabled contrast, and narrow-width overflow
- Unpopped style/font stacks and `##` ID collisions

Translating C# ImGui to HTML/CSS hides all of those. Rendering real Dear ImGui reproduces them 1:1.

## Architecture

- **`native/` + `scripts/build-native.sh`** — Builds a Linux `cimgui.so` from Dalamud's exact pinned `goatcorp/gc-cimgui` commit plus a small headless EGL + OpenGL 3.3 Core offscreen renderer (`ImGui_ImplOpenGL3` with multi-texture `ImFontAtlas` support). Works on a GPU or completely headless under Mesa software rendering (`LIBGL_ALWAYS_SOFTWARE=1`).
- **`src/DalamudUiPreview`** — Core `.NET 10` library (`PreviewSession`, `SceneRunner`, `DalamudTheme`, `PreviewInput`, zero-dependency `PngWriter`). Applies `StyleModelV1.DalamudStandard`, loads Noto Sans + FontAwesome from `$DALAMUD_ASSETS` or `~/.xlcore/dalamudAssets/dev/UIRes` (with automatic system font fallback for CI), supports multi-frame stepping and simulated clicks/hovers/text input, and emits PNGs, `manifest.json`, and `gallery.html`.
- **`src/DalamudUiPreview.Shims`** — Lightweight shims for common Dalamud UI helpers (`Window`, `WindowSystem`, `ImGuiComponents`, `ImRaii`, `ImGuiHelpers`, `ImGuiColors`, `FontAwesomeIcon`, `UiBuilder`, `IPluginConfiguration`, `Util`) so unmodified plugin UI `.cs` files compile outside the game process.
- **`skills/dalamud-ui-preview/SKILL.md`** — Drop-in Agent Skill teaching Claude Code, Antigravity, OpenCode, or other coding agents how to wire up preview scenes, capture PNGs, inspect them, and visually iterate.

## Quickstart (Linux)

### 1. Prerequisites

- `.NET 10 SDK` (or newer)
- `g++`, `git`, `pkg-config`, `libepoxy`, and `EGL` / Mesa headers (e.g. `libepoxy-dev libegl-dev libgl1-mesa-dri` on Debian/Ubuntu, `libepoxy mesa` on Arch)
- Dalamud assemblies at `$DALAMUD_HOME` or `~/.xlcore/dalamud/Hooks/dev` (XIVLauncher.Core's default location, or unzip `https://goatcorp.github.io/dalamud-distrib/latest.zip` into a folder and set `DALAMUD_HOME`)

### 2. Build the native renderer and run the example

```sh
./scripts/build-native.sh
dotnet run --project examples/SamplePluginPreview -- --out renders
```

On a headless server or CI box without a GPU, run with Mesa software rendering:

```sh
LIBGL_ALWAYS_SOFTWARE=1 dotnet run --project examples/SamplePluginPreview -- --out renders
```

That writes `renders/*.png`, `renders/manifest.json`, and `renders/gallery.html`.

### 3. Run the tests

```sh
dotnet test
```

## Wiring Your Plugin Into `dalamud-ui-preview`

Create a small preview console project beside your plugin (just like a `*.Core.Tests` project) that references `DalamudUiPreview` and `DalamudUiPreview.Shims`, includes your plugin's unmodified `Window` / UI files, and registers fixture scenes with `SceneRunner`:

```csharp
using DalamudUiPreview;
using DalamudUiPreview.Shims;

var runner = new SceneRunner()
    .AddWindow(
        "main-default",
        () => new MyMainWindow(FakeState.Populated()),
        new CaptureOptions { Width = 840, Height = 600 },
        group: "My Plugin",
        notes: "Default size, populated state")
    .AddWindow(
        "main-narrow",
        () => new MyMainWindow(FakeState.Populated()),
        new CaptureOptions { Width = 600, Height = 400 },
        group: "My Plugin",
        notes: "Narrow width stress test")
    .AddWindow(
        "settings-tab",
        () => new MyMainWindow(FakeState.Populated()),
        new CaptureOptions
        {
            Width = 840,
            Height = 520,
            Frames = 8,
            OnFrame = (frame, input) =>
            {
                if (frame == 2) input.MouseDown(165, 82);
                else if (frame == 4) input.MouseUp();
            },
        },
        group: "My Plugin",
        notes: "Simulated click into Settings tab");

return runner.Run(args);
```

### CLI flags provided by `SceneRunner`

```text
--out, -o <dir>       Output directory for PNGs (default: ./renders)
--scene, -s <filter>  Render only scenes whose name contains <filter> (repeatable)
--list                List registered scene names and exit
--no-gallery          Skip generating gallery.html
--no-manifest         Skip generating manifest.json
```

Filtering with `--scene` lets an agent re-render a single window state in under a second while iterating.

## Using With AI Coding Agents

Copy or symlink `skills/dalamud-ui-preview/` into your agent's skills directory (e.g. `~/.agents/skills/dalamud-ui-preview` or `.claude/skills/dalamud-ui-preview`). Once installed, your agent knows how to:

1. Wire up fixture scenes against your plugin's real UI `.cs` files
2. Render PNGs across default widths, narrow widths, error states, and secondary tabs
3. Inspect the screenshots with its vision tool to catch clipping, squished tables, and alignment bugs
4. Iterate on the C# ImGui code and re-verify before handing off for in-game testing

## Platform Status

- **Linux (x64):** Supported today via headless EGL + OpenGL 3.3 Core (both hardware GPU and Mesa `llvmpipe` software rendering).
- **Windows / macOS:** Not yet implemented — the native bridge (`native/headless_gl.cpp`) is isolated behind 6 C functions (`preview_init`, `preview_begin_frame`, `preview_render_to_rgba`, `preview_rebuild_fonts`, `preview_get_renderer_info`, `preview_shutdown`) so WGL/DX11 or Metal backends can be added cleanly.

## License

MIT
