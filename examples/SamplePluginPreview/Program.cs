using DalamudUiPreview;
using DalamudUiPreview.Shims;
using SamplePlugin.Windows;

var sampleEntries = new List<DutyEntry>
{
    new("The Vault", "SGE", "16m 25s", "Synced #1482"),
    new("The Tower at Paradigm's Breach", "WHM", "40m 18s", "Synced #1481"),
    new("Rathalos (Extreme)", "WAR", "28m 10s", "Failed: Timeout contacting API", IsError: true),
    new("The Dead Ends", "PCT", "18m 04s", "Synced #1480"),
};

var runner = new SceneRunner()
    .AddWindow(
        "overview-default",
        () => new SamplePluginWindow(sampleEntries),
        new CaptureOptions { Width = 760, Height = 420 },
        group: "Sample Plugin",
        notes: "Default 760x420 layout with mixed statuses and icon buttons")
    .AddWindow(
        "overview-narrow",
        () => new SamplePluginWindow(sampleEntries),
        new CaptureOptions { Width = 540, Height = 360 },
        group: "Sample Plugin",
        notes: "Narrow 540x360 layout stress test")
    .AddWindow(
        "settings-tab",
        () => new SamplePluginWindow(sampleEntries),
        new CaptureOptions
        {
            Width = 760,
            Height = 360,
            Frames = 8,
            OnFrame = (frame, input) =>
            {
                if (frame == 2) input.MouseDown(130, 82);
                else if (frame == 4) input.MouseUp();
            },
        },
        group: "Sample Plugin",
        notes: "Simulated tab click into Settings tab");

return runner.Run(args);
