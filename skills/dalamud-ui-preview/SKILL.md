---
name: dalamud-ui-preview
description: Render Dalamud plugin ImGui windows headlessly to PNG screenshots on Linux so an AI coding agent can visually inspect and iterate on layouts without launching FFXIV. Use when building, editing, or reviewing ImGui UI in a Dalamud plugin.
---

# Dalamud UI Preview

This skill gives you a way to see a Dalamud plugin's ImGui windows while you edit them:

- Compile the plugin's real C# window code.
- Render it headlessly with Dalamud's own ImGui, theme and helpers.
- Read the PNGs and the ImGui assertion list.
- Fix layout problems before handing over for in-game testing.

The README of the `dalamud-ui-preview` repo covers the details. This file covers what you need while working.

## Prerequisites

1. **A clone of `dalamud-ui-preview`, set up once:** `./scripts/setup.sh` in the clone.
   - It needs `g++`, `git`, `pkg-config`, `libepoxy` and EGL/Mesa.
   - Re-run it after Dalamud updates; the build warns when you need to.
2. **Dalamud** at `$DALAMUD_HOME` or `~/.xlcore/dalamud/Hooks/dev`.
3. **Dalamud's fonts** at `$DALAMUD_ASSETS` or `~/.xlcore/dalamudAssets/*/UIRes`.
   - Without them, icons render as `?` boxes and icon buttons change size, so the screenshots aren't trustworthy for icon layout.
   - The run warns on stderr, and `manifest.json` shows `null` for the missing fonts. Treat that as a setup problem to fix, not a UI bug.

## Visual iteration loop

When the plugin already has a preview project (e.g. `MyPlugin.UiPreview`):

1. **Render the scenes you touched.** `--scene` takes a name substring:

   ```sh
   dotnet run --project MyPlugin.UiPreview -- --out /tmp/ui-preview --scene settings
   ```

2. **Check the exit code.**
   - 0: clean.
   - 1: some scenes hit ImGui assertions or threw, listed on stderr and per scene in `manifest.json` (`assertions`, `error`). The other scenes still rendered. Fix assertions first: they're real bugs that Dalamud also reports in game, like unbalanced `Push*`/`Pop*` or `Begin`/`End` mismatches. A thrown `error` usually means a fake is missing something the window reads.
   - 2: bad arguments or no scene matched.
3. **Open every PNG you rendered** with your image reader, and look for these ImGui layout defects:
   - **Table column squash:** a `WidthFixed` column with long text (an error message, a date) crushing a `WidthStretch` column. Test with realistic long strings and at a narrower width.
   - **Right-aligned controls:** `SetCursorPosX(GetCursorPosX() + GetContentRegionAvail().X - width)` buttons should sit flush right, without clipping or wrapping.
   - **Icon buttons and inline icons:** glyphs aligned with the text and combos beside them, and wide enough for fixed table columns.
   - **Narrow and empty states:** the window's minimum size, empty data, populated data, and error/warning banners.
   - **Interactive states:** use `CaptureOptions.OnFrame` (see below) to reach secondary tabs, hover tooltips, open combos and confirmation popups.
4. **Fix the plugin's real UI code**, then re-render and re-check until clean.
5. **Run the plugin's real build and tests** (`dotnet build -c Release && dotnet test`) before finishing.

Remember what the preview can't show:

- Text is drawn in Noto Sans, not the game's AXIS font, so widths are close but not exact. Leave a little slack rather than tuning to the pixel.
- Japanese text and the game's `SeIconChar` glyphs don't render.
- The in-game title bar buttons (pin, click-through) aren't drawn.
- Everything renders at UI scale 1.
- A capture size below the window's `SizeConstraints` is enlarged to the minimum, as in game, with a warning on stderr. A "narrow" scene can't go below the window's own minimum.

## Setting up a preview project

Keep the plugin's game code untouched. Add a sibling console project (e.g. `MyPlugin.UiPreview`) that:

1. Imports `dalamud-ui-preview/PreviewProject.props`.
   - It brings in Dalamud's ImGui bindings and both preview projects. Without it, the plugin's `using Dalamud.Bindings.ImGui` won't compile.
   - Don't reference `Dalamud.dll`, `Dalamud.NET.Sdk`, or a project that references them: their types clash with the shims.
2. Compiles the plugin's unmodified window files with `<Compile Include="../MyPlugin/Windows/**/*.cs" LinkBase="MyPlugin" />`, plus any plain model types they use.
3. Adds small in-memory fakes for whatever those windows read from the game or the plugin: services, IPC state, run lists, config. Use the same names, namespaces and members the windows use.
4. Registers scenes with `SceneRunner`:

```csharp
using DalamudUiPreview;
using DalamudUiPreview.Shims;

var runner = new SceneRunner()
    .AddWindow("main-default", () => CreateMainWindow(populatedState),
        new CaptureOptions { Width = 840, Height = 600 },
        notes: "Default size, populated state")
    .AddWindow("main-narrow", () => CreateMainWindow(populatedState),
        new CaptureOptions { Width = 620, Height = 420 },
        notes: "Narrow width stress test")
    .AddWindow("main-second-tab", () => CreateMainWindow(populatedState),
        new CaptureOptions
        {
            Width = 840,
            Height = 600,
            Frames = 8,
            OnFrame = (frame, input) =>
            {
                if (frame == 2) input.MouseDown(165, 82);
                else if (frame == 4) input.MouseUp();
            },
        },
        notes: "Second tab via simulated click");

return runner.Run(args);
```

`examples/SamplePlugin` and `examples/SamplePluginPreview` in the repo are a working version of this layout.

### Simulated input

- `PreviewInput` has `MoveMouse`, `MouseDown`, `MouseUp`, `AddText`, `KeyDown` and `KeyUp`.
- Coordinates are PNG pixels. The window's top-left is at (`Padding`, `Padding`), 20px by default. The numbers in the example above are illustrative.
- Render once without input, find the target's pixel position in the PNG, then add the input.
- Put `MouseDown` and `MouseUp` on separate frames, and leave a frame or two after them for the result to draw.
- Delayed hover tooltips need about 60 frames per second of delay.
- Each scene starts from a fresh window and a fresh ImGui context, so a click in one scene never changes another.

### Shims

- `DalamudUiPreview.Shims` compiles Dalamud's own `ImRaii`, `ImGuiComponents`, `FontAwesomeIcon` and `ImGuiColors`, matching the plugin's Dalamud. The exception is `ImRaii`'s ImPlot scopes: the preview has no ImPlot.
- Only the game-bound types are hand-written: `Window`, `WindowSystem`, `UiBuilder` (the fonts), part of `ImGuiHelpers`, `IPluginConfiguration` and a no-op `Util.OpenLink`. `Window` has all of Dalamud's members and is drawn in Dalamud's order (`Update`, `DrawConditions`, `PreDraw`, `Begin`, `Draw`, `End`, `PostDraw`), but the in-game-only members (pinning, sounds, fades, title bar buttons) do nothing, and its `Position` is ignored.
- If a window uses some other Dalamud API, add a small stand-in to the preview project, or to the shims if it's general. Don't change the plugin's code to suit the preview.

## Rules

- **Never hand-reimplement a plugin's UI inside the preview project.** Always compile the real source files, so the screenshots show the code you're shipping.
- **Always include at least one stress-test scene:** long error strings, long duty and item names, a narrow window. That's where ImGui table and layout bugs hide.
- **Treat a nonzero exit code as a failure.** Exit 1 is an ImGui assertion; fix it like a compile error.
