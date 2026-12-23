using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace SamplePlugin.Windows;

public sealed record DutyEntry(string Duty, string Job, string Time, string Status, bool IsError = false);

public sealed class SamplePluginWindow : Window
{
    private readonly List<DutyEntry> _entries;
    private bool _autoSync = true;
    private bool _showChatLine = true;
    private int _selectedProfile;
    private static readonly string[] Profiles = ["Default", "Raid Static", "Crafting"];

    public SamplePluginWindow(List<DutyEntry> entries)
        : base("Sample Dalamud Plugin###SampleMain")
    {
        _entries = entries;
        Size = new Vector2(760, 440);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        DrawHeader();
        ImGui.Separator();

        using var tabs = ImRaii.TabBar("##SampleTabs");
        if (!tabs)
            return;

        using (var tab = ImRaii.TabItem("Overview"))
        {
            if (tab)
                DrawOverviewTab();
        }

        using (var tab = ImRaii.TabItem("Settings"))
        {
            if (tab)
                DrawSettingsTab();
        }
    }

    private void DrawHeader()
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(ImGuiColors.HealerGreen, "Connected: Ready");
        ImGui.SameLine();
        ImGui.TextDisabled("|");
        ImGui.SameLine();
        ImGui.TextUnformatted($"{_entries.Count} items tracked");

        var btnWidth = ImGuiComponents.GetIconButtonWithTextWidth(FontAwesomeIcon.Sync, "Refresh");
        ImGui.SameLine();
        var avail = ImGui.GetContentRegionAvail().X;
        if (avail > btnWidth)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + avail - btnWidth);
        ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Sync, "Refresh");
    }

    private void DrawOverviewTab()
    {
        ImGui.Spacing();
        ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Plus, "Add Entry");
        ImGuiComponents.HelpMarker("Entries appear below in newest-first order.");
        ImGui.Spacing();

        const ImGuiTableFlags flags =
            ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp;

        using var table = ImRaii.Table("##Entries", 5, flags);
        if (!table)
            return;

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("Duty", ImGuiTableColumnFlags.WidthStretch, 2.4f);
        ImGui.TableSetupColumn("Job", ImGuiTableColumnFlags.WidthFixed, 48f);
        ImGui.TableSetupColumn("Time", ImGuiTableColumnFlags.WidthFixed, 72f);
        ImGui.TableSetupColumn("Status", ImGuiTableColumnFlags.WidthStretch, 1.8f);
        ImGui.TableSetupColumn("##Actions", ImGuiTableColumnFlags.WidthFixed, 68f);
        ImGui.TableHeadersRow();

        for (var i = 0; i < _entries.Count; i++)
        {
            var e = _entries[i];
            using var id = ImRaii.PushId(i);
            ImGui.TableNextRow();

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(e.Duty);

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(e.Job);

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(e.Time);

            ImGui.TableNextColumn();
            if (e.IsError)
                ImGui.TextColored(ImGuiColors.DPSRed, e.Status);
            else
                ImGui.TextColored(ImGuiColors.HealerGreen, e.Status);

            ImGui.TableNextColumn();
            if (e.IsError)
            {
                ImGuiComponents.IconButton("retry", FontAwesomeIcon.Redo);
                ImGui.SameLine();
            }
            ImGuiComponents.IconButton(
                "del",
                FontAwesomeIcon.Trash,
                defaultColor: null,
                hoveredColor: new Vector4(0.75f, 0.22f, 0.22f, 0.85f),
                activeColor: new Vector4(0.88f, 0.25f, 0.25f, 1.0f));
        }
    }

    private void DrawSettingsTab()
    {
        ImGui.Spacing();
        ImGui.Checkbox("Automatically sync on duty completion", ref _autoSync);
        ImGui.Checkbox("Print summary line to chat", ref _showChatLine);
        ImGui.Spacing();
        ImGui.SetNextItemWidth(220f);
        ImGui.Combo("Active Profile", ref _selectedProfile, Profiles, Profiles.Length);
    }
}
