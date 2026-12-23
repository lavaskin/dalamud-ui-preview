using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace DalamudUiPreview;

/// <summary>
/// Dalamud's default style, StyleModelV1.DalamudStandard, copied value for value. Dalamud's
/// style classes pull in its config and logging, so they can't be compiled here like the
/// other helpers; DalamudParityTests checks this against the real Dalamud.dll instead.
/// </summary>
public static class DalamudTheme
{
    public static void ApplyStandard()
    {
        var style = ImGui.GetStyle();
        style.Alpha = 1f;
        style.WindowPadding = new Vector2(8, 8);
        style.WindowRounding = 4f;
        style.WindowBorderSize = 0f;
        style.WindowTitleAlign = new Vector2(0, 0.5f);
        style.WindowMenuButtonPosition = ImGuiDir.Right;
        style.ChildRounding = 0f;
        style.ChildBorderSize = 1f;
        style.PopupRounding = 0f;
        style.PopupBorderSize = 0f;
        style.FramePadding = new Vector2(4, 3);
        style.FrameRounding = 4f;
        style.FrameBorderSize = 0f;
        style.ItemSpacing = new Vector2(8, 4);
        style.ItemInnerSpacing = new Vector2(4, 4);
        style.CellPadding = new Vector2(4, 2);
        style.TouchExtraPadding = new Vector2(0, 0);
        style.IndentSpacing = 21f;
        style.ScrollbarSize = 16f;
        style.ScrollbarRounding = 9f;
        style.GrabMinSize = 13f;
        style.GrabRounding = 3f;
        style.LogSliderDeadzone = 4f;
        style.TabRounding = 4f;
        style.TabBorderSize = 0f;
        style.ButtonTextAlign = new Vector2(0.5f, 0.5f);
        style.SelectableTextAlign = new Vector2(0, 0);
        style.DisplaySafeAreaPadding = new Vector2(3, 3);

        var c = style.Colors;
        c[(int)ImGuiCol.Text] = new Vector4(1, 1, 1, 1);
        c[(int)ImGuiCol.TextDisabled] = new Vector4(0.5f, 0.5f, 0.5f, 1);
        c[(int)ImGuiCol.WindowBg] = new Vector4(0.06f, 0.06f, 0.06f, 0.93f);
        c[(int)ImGuiCol.ChildBg] = new Vector4(0, 0, 0, 0);
        c[(int)ImGuiCol.PopupBg] = new Vector4(0.08f, 0.08f, 0.08f, 0.94f);
        c[(int)ImGuiCol.Border] = new Vector4(0.43f, 0.43f, 0.5f, 0.5f);
        c[(int)ImGuiCol.BorderShadow] = new Vector4(0, 0, 0, 0);
        c[(int)ImGuiCol.FrameBg] = new Vector4(0.29f, 0.29f, 0.29f, 0.54f);
        c[(int)ImGuiCol.FrameBgHovered] = new Vector4(0.54f, 0.54f, 0.54f, 0.4f);
        c[(int)ImGuiCol.FrameBgActive] = new Vector4(0.64f, 0.64f, 0.64f, 0.67f);
        c[(int)ImGuiCol.TitleBg] = new Vector4(0.022624433f, 0.022624206f, 0.022624206f, 0.85067874f);
        c[(int)ImGuiCol.TitleBgActive] = new Vector4(0.38914025f, 0.10917056f, 0.10917056f, 0.8280543f);
        c[(int)ImGuiCol.TitleBgCollapsed] = new Vector4(0, 0, 0, 0.51f);
        c[(int)ImGuiCol.MenuBarBg] = new Vector4(0.14f, 0.14f, 0.14f, 1);
        c[(int)ImGuiCol.ScrollbarBg] = new Vector4(0, 0, 0, 0);
        c[(int)ImGuiCol.ScrollbarGrab] = new Vector4(0.31f, 0.31f, 0.31f, 1);
        c[(int)ImGuiCol.ScrollbarGrabHovered] = new Vector4(0.41f, 0.41f, 0.41f, 1);
        c[(int)ImGuiCol.ScrollbarGrabActive] = new Vector4(0.51f, 0.51f, 0.51f, 1);
        c[(int)ImGuiCol.CheckMark] = new Vector4(0.86f, 0.86f, 0.86f, 1);
        c[(int)ImGuiCol.SliderGrab] = new Vector4(0.54f, 0.54f, 0.54f, 1);
        c[(int)ImGuiCol.SliderGrabActive] = new Vector4(0.67f, 0.67f, 0.67f, 1);
        c[(int)ImGuiCol.Button] = new Vector4(0.71f, 0.71f, 0.71f, 0.4f);
        c[(int)ImGuiCol.ButtonHovered] = new Vector4(0.3647059f, 0.078431375f, 0.078431375f, 0.94509804f);
        c[(int)ImGuiCol.ButtonActive] = new Vector4(0.48416287f, 0.10077597f, 0.10077597f, 0.94509804f);
        c[(int)ImGuiCol.Header] = new Vector4(0.59f, 0.59f, 0.59f, 0.31f);
        c[(int)ImGuiCol.HeaderHovered] = new Vector4(0.5f, 0.5f, 0.5f, 0.8f);
        c[(int)ImGuiCol.HeaderActive] = new Vector4(0.6f, 0.6f, 0.6f, 1);
        c[(int)ImGuiCol.Separator] = new Vector4(0.43f, 0.43f, 0.5f, 0.5f);
        c[(int)ImGuiCol.SeparatorHovered] = new Vector4(0.3647059f, 0.078431375f, 0.078431375f, 0.78280544f);
        c[(int)ImGuiCol.SeparatorActive] = new Vector4(0.3647059f, 0.078431375f, 0.078431375f, 0.94509804f);
        c[(int)ImGuiCol.ResizeGrip] = new Vector4(0.79f, 0.79f, 0.79f, 0.25f);
        c[(int)ImGuiCol.ResizeGripHovered] = new Vector4(0.78f, 0.78f, 0.78f, 0.67f);
        c[(int)ImGuiCol.ResizeGripActive] = new Vector4(0.3647059f, 0.078431375f, 0.078431375f, 0.94509804f);
        c[(int)ImGuiCol.Tab] = new Vector4(0.23f, 0.23f, 0.23f, 0.86f);
        c[(int)ImGuiCol.TabHovered] = new Vector4(0.58371043f, 0.30374074f, 0.30374074f, 0.7647059f);
        c[(int)ImGuiCol.TabActive] = new Vector4(0.47963798f, 0.15843244f, 0.15843244f, 0.7647059f);
        c[(int)ImGuiCol.TabUnfocused] = new Vector4(0.068f, 0.10199998f, 0.14800003f, 0.9724f);
        c[(int)ImGuiCol.TabUnfocusedActive] = new Vector4(0.13599998f, 0.26199996f, 0.424f, 1);
        c[(int)ImGuiCol.DockingPreview] = new Vector4(0.26f, 0.59f, 0.98f, 0.7f);
        c[(int)ImGuiCol.DockingEmptyBg] = new Vector4(0.2f, 0.2f, 0.2f, 1);
        c[(int)ImGuiCol.PlotLines] = new Vector4(0.61f, 0.61f, 0.61f, 1);
        c[(int)ImGuiCol.PlotLinesHovered] = new Vector4(1, 0.43f, 0.35f, 1);
        c[(int)ImGuiCol.PlotHistogram] = new Vector4(0.578199f, 0.16989735f, 0.16989735f, 0.78431374f);
        c[(int)ImGuiCol.PlotHistogramHovered] = new Vector4(0.7819905f, 0.12230185f, 0.12230185f, 0.78431374f);
        c[(int)ImGuiCol.TableHeaderBg] = new Vector4(0.19f, 0.19f, 0.2f, 1);
        c[(int)ImGuiCol.TableBorderStrong] = new Vector4(0.31f, 0.31f, 0.35f, 1);
        c[(int)ImGuiCol.TableBorderLight] = new Vector4(0.23f, 0.23f, 0.25f, 1);
        c[(int)ImGuiCol.TableRowBg] = new Vector4(0, 0, 0, 0);
        c[(int)ImGuiCol.TableRowBgAlt] = new Vector4(1, 1, 1, 0.06f);
        c[(int)ImGuiCol.TextSelectedBg] = new Vector4(0.26f, 0.59f, 0.98f, 0.35f);
        c[(int)ImGuiCol.DragDropTarget] = new Vector4(1, 1, 0, 0.9f);
        c[(int)ImGuiCol.NavHighlight] = new Vector4(0.26f, 0.59f, 0.98f, 1);
        c[(int)ImGuiCol.NavWindowingHighlight] = new Vector4(1, 1, 1, 0.7f);
        c[(int)ImGuiCol.NavWindowingDimBg] = new Vector4(0.8f, 0.8f, 0.8f, 0.2f);
        c[(int)ImGuiCol.ModalWindowDimBg] = new Vector4(0.8f, 0.8f, 0.8f, 0.35f);
    }
}
