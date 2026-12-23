---
name: dalamud-ui-preview
description: Render Dalamud plugin ImGui windows headlessly to PNG screenshots on Linux so an AI coding agent can visually inspect and iterate on layouts without launching FFXIV. Use when building, editing, or reviewing ImGui UI in a Dalamud plugin.
---

# Dalamud UI Preview

Give yourself a real visual feedback loop when editing Dalamud plugin ImGui UIs: compile the plugin's actual C# `Window` / UI code, render it headlessly with real Dear ImGui (`Dalamud.Bindings.ImGui` + Dalamud's default style + Noto Sans + FontAwesome), inspect the resulting PNGs directly, and fix layout issues before handing off for in-game testing.

## Prerequisites

1. A clone of `dalamud-ui-preview` with its native Linux library built:
   ```sh
   ./scripts/build-native.sh
   ```
   (Needs `g++`, `git`, `pkg-config`, `libepoxy`, and `egl`/Mesa. Works with a GPU or headlessly under Mesa software rendering via `LIBGL_ALWAYS_SOFTWARE=1`.)
2. Dalamud assemblies available at `$DALAMUD_HOME` or `~/.xlcore/dalamud/Hooks/dev` (`Dalamud.Bindings.ImGui.dll` and `HexaGen.Runtime.dll`).
3. Optional: Dalamud font assets at `$DALAMUD_ASSETS` or `~/.xlcore/dalamudAssets/dev/UIRes` (`NotoSansCJKjp-Medium.otf`, `FontAwesomeFreeSolid.otf`, `Inconsolata-Regular.ttf`). Falls back cleanly to system fonts when absent.

## Visual Iteration Loop

When working on a plugin that already has a preview project (e.g. `MyPlugin.UiPreview`):

1. **Render the affected scenes** (filter with `--scene` for fast ~1–2s iterations):
   ```sh
   dotnet run --project MyPlugin.UiPreview -- --out /tmp/ui-preview --scene runs
   ```
   On headless machines or CI without a GPU, prefix with `LIBGL_ALWAYS_SOFTWARE=1`.
2. **Read `manifest.json` or open the PNGs directly** with your image/file reader tool.
3. **Audit every rendered PNG for ImGui-specific layout defects:**
   - **Table column squish:** Does a `SizingFixedFit` column with long text (like an error message or date) crush a `WidthStretch` column next to it? Test with realistic long strings AND at a narrower window width.
   - **Right-aligned controls:** Do `SetCursorPosX(GetCursorPosX() + GetContentRegionAvail().X - width)` buttons sit flush with the right edge without clipping or wrapping?
   - **Icon buttons & inline icons:** Are FontAwesome glyphs crisp, vertically aligned with text/combos, and wide enough inside fixed table columns?
   - **Narrow & empty states:** Check at minimum supported window size, empty data state, populated state, and error/warning banner states.
   - **Interactive states:** Use `CaptureOptions.OnFrame` with `PreviewInput` (`MouseDown`, `MouseUp`, `MoveMouse`, `AddText`) to capture secondary tabs, hover tooltips, open dropdowns, and confirmation modals.
4. **Fix the real plugin C# UI code**, re-render, and re-inspect until clean.
5. **Run the plugin's real build and tests** (`dotnet build -c Release && dotnet test`) before finishing.

## Wiring a Plugin Into `dalamud-ui-preview`

Keep the plugin's live game logic untouched by adding a small sibling preview project (e.g. `MyPlugin.UiPreview`) that:

1. References `DalamudUiPreview` and `DalamudUiPreview.Shims` (plus the plugin's `*.Core` project if it has one).
2. Compiles the plugin's unmodified `Window` / `Ui` `.cs` files via `<Compile Include="..." />` (or references a decoupled UI assembly).
3. Provides lightweight in-memory fakes for any game bridges or services those windows read (e.g. fake IPC state, fake run lists, fake config).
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

### Extending Shims

`DalamudUiPreview.Shims` covers `Window`, `WindowSystem`, `ImGuiComponents`, `ImRaii`, `ImGuiHelpers`, `ImGuiColors`, `FontAwesomeIcon`, `UiBuilder`, `IPluginConfiguration`, and `Util.OpenLink`. If a plugin uses an additional `FontAwesomeIcon` member or small Dalamud helper, add it to `DalamudUiPreview.Shims` (or a small local shim file in the plugin's preview project).

### Important Rules

- Never hand-reimplement a plugin's UI inside the preview project — always compile the **real** UI source files so the screenshots prove the actual code you are shipping.
- Always include at least one **stress-test scene** (long error strings, long duty/item names, narrow window width) — that's where ImGui table/layout bugs hide.
- Remember that `PreviewSession` runs on real `cimgui` (Dalamud's exact `gc-cimgui` commit), so any ImGui ID collisions, unpopped style stacks, or layout math issues reproduce faithfully.
