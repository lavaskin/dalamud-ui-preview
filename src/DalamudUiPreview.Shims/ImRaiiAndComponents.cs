using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace Dalamud.Interface.Utility.Raii
{
    public static class ImRaii
    {
        public readonly struct ScopeToken : IDisposable
        {
            private readonly Action? _onDispose;
            public bool Success { get; }

            public ScopeToken(bool success, Action? onDispose)
            {
                Success = success;
                _onDispose = onDispose;
            }

            public static implicit operator bool(ScopeToken token) => token.Success;
            public void Dispose() => _onDispose?.Invoke();
        }

        public static ScopeToken PushFont(ImFontPtr font)
        {
            if (font.IsNull)
                return new ScopeToken(false, null);
            ImGui.PushFont(font);
            return new ScopeToken(true, ImGui.PopFont);
        }

        public static ScopeToken PushColor(ImGuiCol idx, Vector4 col, bool condition = true)
        {
            if (!condition)
                return new ScopeToken(false, null);
            ImGui.PushStyleColor(idx, col);
            return new ScopeToken(true, () => ImGui.PopStyleColor());
        }

        public static ScopeToken PushColor(ImGuiCol idx, uint col, bool condition = true)
        {
            if (!condition)
                return new ScopeToken(false, null);
            ImGui.PushStyleColor(idx, col);
            return new ScopeToken(true, () => ImGui.PopStyleColor());
        }

        public static ScopeToken PushStyle(ImGuiStyleVar var, Vector2 val, bool condition = true)
        {
            if (!condition)
                return new ScopeToken(false, null);
            ImGui.PushStyleVar(var, val);
            return new ScopeToken(true, () => ImGui.PopStyleVar());
        }

        public static ScopeToken PushStyle(ImGuiStyleVar var, float val, bool condition = true)
        {
            if (!condition)
                return new ScopeToken(false, null);
            ImGui.PushStyleVar(var, val);
            return new ScopeToken(true, () => ImGui.PopStyleVar());
        }

        public static ScopeToken PushId(string id)
        {
            ImGui.PushID(id);
            return new ScopeToken(true, ImGui.PopID);
        }

        public static ScopeToken PushId(int id)
        {
            ImGui.PushID(id);
            return new ScopeToken(true, ImGui.PopID);
        }

        public static ScopeToken PushIndent(float indent = 0f, bool condition = true)
        {
            if (!condition)
                return new ScopeToken(false, null);
            ImGui.Indent(indent);
            return new ScopeToken(true, () => ImGui.Unindent(indent));
        }

        public static ScopeToken Disabled(bool disabled = true)
        {
            if (!disabled)
                return new ScopeToken(false, null);
            ImGui.BeginDisabled(true);
            return new ScopeToken(true, ImGui.EndDisabled);
        }

        public static ScopeToken Group()
        {
            ImGui.BeginGroup();
            return new ScopeToken(true, ImGui.EndGroup);
        }

        public static ScopeToken Child(string id, Vector2 size = default, bool border = false, ImGuiWindowFlags flags = ImGuiWindowFlags.None)
        {
            var open = ImGui.BeginChild(id, size, border, flags);
            return new ScopeToken(open, ImGui.EndChild);
        }

        public static ScopeToken Table(string id, int columns, ImGuiTableFlags flags = ImGuiTableFlags.None, Vector2 outerSize = default, float innerWidth = 0f)
        {
            var open = ImGui.BeginTable(id, columns, flags, outerSize, innerWidth);
            return new ScopeToken(open, open ? ImGui.EndTable : null);
        }

        public static ScopeToken TabBar(string id, ImGuiTabBarFlags flags = ImGuiTabBarFlags.None)
        {
            var open = ImGui.BeginTabBar(id, flags);
            return new ScopeToken(open, open ? ImGui.EndTabBar : null);
        }

        public static ScopeToken TabItem(string label, ImGuiTabItemFlags flags = ImGuiTabItemFlags.None)
        {
            var open = ImGui.BeginTabItem(label, flags);
            return new ScopeToken(open, open ? ImGui.EndTabItem : null);
        }

        public static ScopeToken Combo(string label, string previewValue, ImGuiComboFlags flags = ImGuiComboFlags.None)
        {
            var open = ImGui.BeginCombo(label, previewValue, flags);
            return new ScopeToken(open, open ? ImGui.EndCombo : null);
        }

        public static ScopeToken Popup(string id, ImGuiWindowFlags flags = ImGuiWindowFlags.None)
        {
            var open = ImGui.BeginPopup(id, flags);
            return new ScopeToken(open, open ? ImGui.EndPopup : null);
        }

        public static ScopeToken Tooltip()
        {
            ImGui.BeginTooltip();
            return new ScopeToken(true, ImGui.EndTooltip);
        }

        public static ScopeToken TreeNode(string label, ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.None)
        {
            var open = ImGui.TreeNodeEx(label, flags);
            return new ScopeToken(open, open ? ImGui.TreePop : null);
        }
    }
}

namespace Dalamud.Interface.Components
{
    public static class ImGuiComponents
    {
        public static bool IconButton(FontAwesomeIcon icon)
            => IconButton(icon.ToString(), icon);

        public static bool IconButton(string id, FontAwesomeIcon icon, Vector2 size)
            => IconButton(id, icon, null, null, null, size);

        public static bool IconButton(
            string id,
            FontAwesomeIcon icon,
            Vector4? defaultColor = null,
            Vector4? activeColor = null,
            Vector4? hoveredColor = null,
            Vector2? size = null)
        {
            var pushedColors = 0;
            if (defaultColor.HasValue) { ImGui.PushStyleColor(ImGuiCol.Button, defaultColor.Value); pushedColors++; }
            if (hoveredColor.HasValue) { ImGui.PushStyleColor(ImGuiCol.ButtonHovered, hoveredColor.Value); pushedColors++; }
            if (activeColor.HasValue) { ImGui.PushStyleColor(ImGuiCol.ButtonActive, activeColor.Value); pushedColors++; }

            var iconStr = icon.ToIconString();
            bool clicked;
            using (ImRaii.PushFont(UiBuilder.IconFont))
            {
                clicked = size.HasValue
                    ? ImGui.Button($"{iconStr}##{id}", size.Value * ImGuiHelpers.GlobalScaleSafe)
                    : ImGui.Button($"{iconStr}##{id}");
            }

            if (pushedColors > 0)
                ImGui.PopStyleColor(pushedColors);
            return clicked;
        }

        public static float GetIconButtonWithTextWidth(FontAwesomeIcon icon, string text)
        {
            Vector2 iconSize;
            using (ImRaii.PushFont(UiBuilder.IconFont))
                iconSize = ImGui.CalcTextSize(icon.ToIconString());
            var textSize = ImGui.CalcTextSize(text);
            var style = ImGui.GetStyle();
            return style.FramePadding.X * 2f + iconSize.X + style.ItemInnerSpacing.X + textSize.X;
        }

        public static bool IconButtonWithText(FontAwesomeIcon icon, string text, Vector4? defaultColor = null, Vector4? activeColor = null, Vector4? hoveredColor = null)
        {
            var pushedColors = 0;
            if (defaultColor.HasValue) { ImGui.PushStyleColor(ImGuiCol.Button, defaultColor.Value); pushedColors++; }
            if (hoveredColor.HasValue) { ImGui.PushStyleColor(ImGuiCol.ButtonHovered, hoveredColor.Value); pushedColors++; }
            if (activeColor.HasValue) { ImGui.PushStyleColor(ImGuiCol.ButtonActive, activeColor.Value); pushedColors++; }

            var style = ImGui.GetStyle();
            var iconStr = icon.ToIconString();

            Vector2 iconSize;
            using (ImRaii.PushFont(UiBuilder.IconFont))
                iconSize = ImGui.CalcTextSize(iconStr);
            var textSize = ImGui.CalcTextSize(text);

            var width = style.FramePadding.X * 2f + iconSize.X + style.ItemInnerSpacing.X + textSize.X;
            var height = MathF.Max(iconSize.Y, textSize.Y) + style.FramePadding.Y * 2f;

            var pos = ImGui.GetCursorScreenPos();
            var clicked = ImGui.Button($"##{icon}_{text}", new Vector2(width, height));

            var drawList = ImGui.GetWindowDrawList();
            var textCol = ImGui.GetColorU32(ImGuiCol.Text);
            var iconPos = new Vector2(pos.X + style.FramePadding.X, pos.Y + (height - iconSize.Y) * 0.5f);
            var textPos = new Vector2(iconPos.X + iconSize.X + style.ItemInnerSpacing.X, pos.Y + (height - textSize.Y) * 0.5f);

            if (!UiBuilder.IconFont.IsNull)
                drawList.AddText(UiBuilder.IconFont, UiBuilder.IconFont.FontSize, iconPos, textCol, iconStr);
            drawList.AddText(textPos, textCol, text);

            if (pushedColors > 0)
                ImGui.PopStyleColor(pushedColors);
            return clicked;
        }

        public static void HelpMarker(string helpMessage)
        {
            ImGui.SameLine();
            ImGui.TextDisabled("(?)");
            if (ImGui.IsItemHovered())
            {
                using (ImRaii.Tooltip())
                {
                    ImGui.PushTextWrapPos(ImGui.GetFontSize() * 35f);
                    ImGui.TextUnformatted(helpMessage);
                    ImGui.PopTextWrapPos();
                }
            }
        }
    }
}
