# dalamud-ui-preview

Renders a [Dalamud](https://github.com/goatcorp/Dalamud) (FINAL FANTASY XIV) plugin's ImGui windows to PNG screenshots on Linux, headlessly. You don't need the game or Wine.

It's built for **AI coding agents**. An agent working on a web UI can run a dev server and look at screenshots before handing the work over. An agent working on a Dalamud plugin normally can't: it can run `dotnet build`, but it can't see a `Window` until someone launches the game and loads the plugin. This gives it that loop. It compiles the plugin's own window code, renders it with Dalamud's ImGui, and writes PNGs plus a `manifest.json` the agent can read.

![Sample Dalamud plugin rendered headlessly](docs/images/overview-default.png)

> **Linux only (x64).** Windows and macOS aren't supported yet; see [Platform status](#platform-status).

## Why real Dear ImGui instead of an HTML mockup?

The layout bugs worth catching before launching the game are ImGui's own:

- A `WidthFixed` column with long text crushing the `WidthStretch` column beside it
- Wrong `SetCursorPosX` / `GetContentRegionAvail()` maths on right-aligned buttons
- FontAwesome icon buttons too wide for a fixed table column
- Truncation, wrapping, disabled contrast and overflow at narrow widths
- Unbalanced `Push*`/`Pop*` and `Begin`/`End` calls, which Dalamud's ImGui reports as assertions

Translating the C# to HTML/CSS hides all of these. Running the real ImGui reproduces them.

## What's real and what isn't

The preview runs your window code against the same ImGui that Dalamud uses, but outside the game. Some things match Dalamud exactly. Others are approximations, or missing because they need the running game.

| | In the preview |
|---|---|
| **Dear ImGui** | Real. Dalamud's fork, `goatcorp/gc-cimgui` (Dear ImGui 1.88 docking), built at the commit your Dalamud pins. |
| **C# bindings** | Real: `Dalamud.Bindings.ImGui.dll` from your Dalamud install. |
| **`ImRaii`, `ImGuiComponents`, `FontAwesomeIcon`, `ImGuiColors`** | Real. Compiled from Dalamud's own source, at the commit your Dalamud was built from. |
| **Theme** | Real values. `StyleModelV1.DalamudStandard` is copied into `DalamudTheme.cs`, and a test checks it against your `Dalamud.dll`. |
| **Icon and mono fonts** | Real. FontAwesome and Inconsolata from Dalamud's assets, at Dalamud's 16px. |
| **Default font** | **Approximate.** Dalamud draws text in the game's AXIS font, read from the game's files. The preview uses Noto Sans CJK JP Medium from Dalamud's assets instead, so text widths differ slightly. It covers Latin scripts and common symbols only, not Japanese or the game's `SeIconChar` glyphs. |
| **`Window`** | **Hosted like Dalamud.** `PreOpenCheck`/`OnOpen` once, then each frame `Update`, `DrawConditions`, `PreDraw` before `Begin`, the window's flags, close button, `Collapsed`, size constraints and `BgAlpha`, and `PostDraw` after `End`. Its `Position` is ignored: the window always sits at the capture's padding. A capture size outside the window's `SizeConstraints` is clamped to them, as in game (with a warning). It doesn't draw the in-game extras: the pin and click-through title bar buttons, focus fades and background blur. |
| **`ImGuiHelpers`, `UiBuilder`** | **Partial.** Only the parts that don't need the game; the preview always renders at scale 1. |
| **Everything else from the game** | **Not available.** Plugin services (`IDalamudPluginInterface`, `IClientState`, IPC, `ITextureProvider` images), game data, SeStrings, ImPlot and ImGuizmo (so `ImRaii`'s Plot scopes are left out too). Windows that use these need fakes in the preview project. |

The preview targets plugins on `Dalamud.Bindings.ImGui`, Dalamud API 13 and later. Plugins still on `ImGuiNET` won't compile against it.

## How it works

```text
your plugin's Window .cs files ─┐
DalamudUiPreview.Shims ─────────┼─► preview console app ─► Dalamud.Bindings.ImGui ─► cimgui.so ─► EGL + OpenGL ─► PNG
DalamudUiPreview (SceneRunner) ─┘                                                    (built by setup.sh)
```

- **`scripts/setup.sh`** reads the Dalamud commit from `$DALAMUD_HOME/commit_hash.txt`, then does two things:
  - Checks out just the folders of Dalamud's source that the shims compile, at that commit, into `.cache/dalamud`.
  - Builds `native/bin/linux-x64/cimgui.so`. Dalamud only ships cimgui as a Windows DLL behind DirectX 11, so the script compiles gc-cimgui at the commit Dalamud's `lib/cimgui` submodule pins. It uses Dalamud's `cimgui_user.h`, whose `IM_ASSERT` reports through a callback instead of aborting. It adds [`native/headless_gl.cpp`](native/headless_gl.cpp), an offscreen EGL + OpenGL 3.3 renderer.
  - It also patches ImGui's OpenGL backend: Dalamud's font atlas can hold several textures, and the stock backend only uploads one ([`native/patches/`](native/patches/opengl3-multitexture.patch)).
- **`src/DalamudUiPreview`** is the renderer and runner:
  - It loads `cimgui.so` for `Dalamud.Bindings.ImGui`, loads Dalamud's fonts, and applies Dalamud's theme.
  - **Every scene runs in a fresh ImGui context**, so no state carries from one scene to the next (open tabs, scroll, focus, a leaked style push).
  - It catches ImGui assertions and reports them per scene.
  - `SceneRunner` is the command-line front end, and writes PNGs, `manifest.json` and `gallery.html`.
- **`src/DalamudUiPreview.Shims`** provides the Dalamud types plugin UI code uses, so that code compiles without `Dalamud.dll`:
  - The game-independent helpers are Dalamud's own source.
  - Only the types that need the running game are hand-written: `Window`, `WindowSystem`, `UiBuilder`, part of `ImGuiHelpers`, `IPluginConfiguration` and `Util.OpenLink` (which does nothing). [`DalamudTypes.cs`](src/DalamudUiPreview.Shims/DalamudTypes.cs) also has the two small `Dalamud.Utility` helpers that Dalamud's source needs to compile.
  - Referencing the real `Dalamud.dll` doesn't work: its UI helpers read their fonts from Dalamud's in-game font service, and outside the game they wait for it forever.

### Staying in step with Dalamud

Everything derives from the Dalamud in `DALAMUD_HOME`: the cimgui commit, the source the shims compile, and the `Dalamud.dll` the parity tests compare against. When Dalamud updates, re-run `./scripts/setup.sh`. The build warns when the two have drifted apart. CI builds against the latest Dalamud every week.

Two things can need a hand after a Dalamud update:

- The shims fail to compile because Dalamud's helpers now use a new file. Add it to the sparse checkout list in `scripts/setup.sh` and to `DalamudSource` in `DalamudUiPreview.Shims.csproj`.
- The OpenGL patch no longer applies. `setup.sh` stops and says so; update the patch against the new `imgui_impl_opengl3.cpp`.

## Quickstart (Linux)

### 1. Prerequisites

- .NET 10 SDK (or newer).
- `g++`, `git`, `pkg-config`, `libepoxy` and EGL / Mesa: `libepoxy-dev libegl-dev libgl1-mesa-dri` on Debian/Ubuntu, `libepoxy mesa` on Arch.
- **Dalamud**, at `$DALAMUD_HOME` or `~/.xlcore/dalamud/Hooks/dev`, which is where XIVLauncher.Core installs it. Without XIVLauncher, unzip <https://goatcorp.github.io/dalamud-distrib/latest.zip> somewhere and point `DALAMUD_HOME` at it.
- **Dalamud's fonts**, at `$DALAMUD_ASSETS` or `~/.xlcore/dalamudAssets/*/UIRes`. Without XIVLauncher, download them from DalamudAssets:

  ```sh
  mkdir -p ~/dalamud-assets/UIRes && cd ~/dalamud-assets/UIRes
  for f in NotoSansCJKjp-Medium.otf FontAwesomeFreeSolid.otf Inconsolata-Regular.ttf; do
    curl -fsSLO "https://raw.githubusercontent.com/goatcorp/DalamudAssets/master/UIRes/$f"
  done
  export DALAMUD_ASSETS=~/dalamud-assets
  ```

  Without them, the preview falls back to system fonts and warns you. Icons then render as `?` boxes, which also changes the size of icon buttons.

### 2. Set up and run the example

`setup.sh` downloads Dalamud's and gc-cimgui's source from GitHub, so the first run needs a connection.

```sh
./scripts/setup.sh
dotnet run --project examples/SamplePluginPreview -- --out renders
```

That writes `renders/*.png`, `renders/manifest.json` and `renders/gallery.html`. Rendering takes a fraction of a second; `dotnet run` adds a build check of about a second on top.

### 3. Run the tests

```sh
dotnet test
```

The tests render real scenes. They also load your `Dalamud.dll` to check that the copied theme and the `Window` shim still match it.

## Adding a preview to your plugin

A preview is a small console project beside your plugin, much like a test project. It compiles your plugin's real window files and registers scenes: fixed states of a window to screenshot. [`examples/`](examples) is laid out the same way: `SamplePlugin/` stands in for a plugin, and `SamplePluginPreview/` is its preview.

1. **Get this repo** beside your plugin. A clone or a git submodule both work, then run `./scripts/setup.sh` in it once.
2. **Create the preview project**, e.g. `MyPlugin.UiPreview/MyPlugin.UiPreview.csproj`:

   ```xml
   <Project Sdk="Microsoft.NET.Sdk">
     <Import Project="../dalamud-ui-preview/PreviewProject.props" />

     <PropertyGroup>
       <OutputType>Exe</OutputType>
       <TargetFramework>net10.0</TargetFramework>
       <ImplicitUsings>enable</ImplicitUsings>
       <Nullable>enable</Nullable>
     </PropertyGroup>

     <ItemGroup>
       <!-- Your plugin's real UI code, compiled unmodified. -->
       <Compile Include="../MyPlugin/Windows/**/*.cs" LinkBase="MyPlugin" />
       <!-- Plus any plain model types those windows use, or a reference to a *.Core project that doesn't reference Dalamud. -->
     </ItemGroup>
   </Project>
   ```

   `PreviewProject.props` references Dalamud's ImGui bindings from `DALAMUD_HOME` and the two preview projects. It also lets the app run on newer .NET runtimes than the one it targets.

   **Don't** reference `Dalamud.dll` or use `Dalamud.NET.Sdk` in the preview project, directly or through another project. The shims define the same type names, and the build fails with "type exists in both" errors.
3. **Fake what the windows read from the game.** A window that takes `IDalamudPluginInterface`, game state or a plugin service won't compile on its own. Write small in-memory fakes in the preview project for whatever those windows read, with the same names, namespaces and members. Windows that take plain data or interfaces in their constructor are the easiest to preview.
4. **Register scenes** in `Program.cs`:

   ```csharp
   using DalamudUiPreview;
   using DalamudUiPreview.Shims;

   var runner = new SceneRunner()
       .AddWindow(
           "main-default",
           () => new MainWindow(FakeState.Populated()),
           new CaptureOptions { Width = 840, Height = 600 },
           group: "Main window",
           notes: "Default size, populated state")
       .AddWindow(
           "main-narrow",
           () => new MainWindow(FakeState.Populated()),
           new CaptureOptions { Width = 600, Height = 400 },
           group: "Main window",
           notes: "Narrow width stress test")
       .AddWindow(
           "main-settings-tab",
           () => new MainWindow(FakeState.Populated()),
           new CaptureOptions
           {
               Width = 840,
               Height = 600,
               Frames = 8,
               OnFrame = (frame, input) =>
               {
                   // PNG pixels: with the default 20px padding, the window's top-left is (20, 20).
                   if (frame == 2) input.MouseDown(130, 82);
                   else if (frame == 4) input.MouseUp();
               },
           },
           group: "Main window",
           notes: "Simulated click on the Settings tab");

   return runner.Run(args);
   ```

Each scene builds a fresh window from its factory, so state set in one scene never shows up in another. Scene names become the PNG file names: spaces and characters that aren't allowed in file names turn into `-`. Two names that end up the same throw when added.

When you pass no `CaptureOptions`, the window's own `Size` is used (or 800×500). Each capture runs 4 frames by default and saves the last.

For UI that isn't a `Window`, `runner.Add(name, title, () => { ... })` captures a plain draw callback inside a window. `new SceneRunner(new SessionOptions { ... })` sets the fonts' folder and sizes, or turns off Dalamud's theme.

### Simulating input

`CaptureOptions.OnFrame` runs before every frame and gets a `PreviewInput` with these methods: `MoveMouse`, `MouseDown`, `MouseUp`, `AddText`, `KeyDown` and `KeyUp`.

- Coordinates are pixels in the output PNG. The window's top-left corner sits at (`Padding`, `Padding`), 20px by default.
- The coordinates in these examples are illustrative. To find a target, render the scene once without input, open the PNG, and read off the point.
- A click needs `MouseDown` and `MouseUp` on separate frames, with a frame or two after them for the result to draw. That's why the example uses 8 frames.
- Hover tooltips that use ImGui's delay need more frames: about 60 frames per second of delay.

## CLI and output

`SceneRunner.Run(args)` provides:

```text
--out, -o <dir>       Output directory for PNGs (default: ./renders)
--scene, -s <filter>  Render only scenes whose name contains <filter> (repeatable)
--list                List registered scene names and exit
--no-gallery          Skip generating gallery.html
--no-manifest         Skip generating manifest.json
--help, -h            Show this help
```

| Exit code | Meaning |
|---|---|
| 0 | Every scene rendered cleanly |
| 1 | Some scenes hit ImGui assertions or threw an exception. The other scenes still rendered; the failures are listed on stderr, in `manifest.json` and in the gallery |
| 2 | Bad arguments (unknown flag, missing value) or no scene matched `--scene` |

Anything that stops the whole run, such as a missing `cimgui.so` or no OpenGL, ends it with an unhandled exception.

`--scene` ignores case, and repeated filters match any of them. `--list` lists every scene, ignoring `--scene`.

Each entry in `manifest.json` has:

- the scene's `name`, `title`, `group` and `notes`
- its PNG's `file` and `path`
- `windowWidth`/`windowHeight` and `canvasWidth`/`canvasHeight` (the window plus padding)
- its failed `assertions`, and the exception as `error` if it threw

The manifest's top level records the `renderer` (GPU or llvmpipe) and which `fonts` were loaded, with `null` meaning a fallback was used.

## Environment variables

| Variable | Used by | Meaning |
|---|---|---|
| `DALAMUD_HOME` | build, `setup.sh` | Dalamud folder (default `~/.xlcore/dalamud/Hooks/dev`) |
| `DALAMUD_ASSETS` | preview run | Dalamud's assets folder, holding `UIRes/` (default `~/.xlcore/dalamudAssets/dev`, else the most recently updated version there) |
| `DALAMUD_COMMIT`, `CIMGUI_COMMIT` | `setup.sh` | Override the Dalamud commit (normally read from `commit_hash.txt`) or the gc-cimgui commit (normally Dalamud's pin) |
| `DALAMUD_UI_PREVIEW_NATIVE` | preview run | Path to a `cimgui.so` to load instead of the one `setup.sh` built |

Only one `PreviewSession` can exist in a process at a time, since they share one OpenGL context. `SceneRunner` makes its own.

## Rendering without a GPU

On a machine without a GPU, Mesa's software renderer, llvmpipe, is used automatically. `LIBGL_ALWAYS_SOFTWARE=1` asks Mesa for software rendering even when a GPU is present. It has no effect on NVIDIA's driver: to force llvmpipe on an NVIDIA machine, also set `__EGL_VENDOR_LIBRARY_FILENAMES=/usr/share/glvnd/egl_vendor.d/50_mesa.json`.

The GPU and llvmpipe anti-alias slightly differently, so the same scene isn't byte-identical across renderers.

## Using with AI coding agents

Copy or symlink [`skills/dalamud-ui-preview/`](skills/dalamud-ui-preview/SKILL.md) into your agent's skills folder, e.g. `~/.agents/skills/dalamud-ui-preview` or `.claude/skills/dalamud-ui-preview`. It teaches the agent to:

1. Set up a preview project against the plugin's real window files.
2. Render scenes across default and narrow widths, empty and error states, and secondary tabs.
3. Look through the PNGs and the assertion list for clipping, squashed tables and alignment bugs.
4. Fix the plugin's UI code and re-render before handing over for in-game testing.

## Platform status

- **Linux (x64):** supported, on a GPU or on Mesa's llvmpipe.
- **Windows / macOS:** not yet. Everything platform-specific is in `native/headless_gl.cpp`, behind seven C functions: `preview_init`, `preview_attach_context`, `preview_begin_frame`, `preview_render`, `preview_detach_context`, `preview_get_renderer_info` and `preview_shutdown`. A WGL/DX11 or Metal version of that file, plus a matching build script, would add a platform. WSL2 with Mesa may work as-is, but that hasn't been tested.

## License

This repo is MIT. Two things come from Dalamud, which is [AGPL-3.0](https://github.com/goatcorp/Dalamud/blob/master/LICENSE):

- `scripts/setup.sh` downloads Dalamud's source onto your machine, and `DalamudUiPreview.Shims` compiles it. That source isn't stored in this repo.
- The theme values in `DalamudTheme.cs` are copied from Dalamud's `StyleModelV1`.

[gc-cimgui](https://github.com/goatcorp/gc-cimgui) and Dear ImGui are MIT.
