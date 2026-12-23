// Stand-ins for the Dalamud types that need the running game (its font atlas, config and
// services). Everything else in Dalamud's UI helpers is compiled from Dalamud's own source;
// see DalamudUiPreview.Shims.csproj.

using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Dalamud.Configuration
{
    public interface IPluginConfiguration
    {
        int Version { get; set; }
    }
}

namespace Dalamud.Utility
{
    public static class Util
    {
        public static void OpenLink(string url) { }
    }

    public static class EnumExtensions
    {
        public static TAttribute? GetAttribute<TAttribute>(this Enum value)
            where TAttribute : Attribute
        {
            var member = value.GetType().GetMember(value.ToString()).FirstOrDefault();
            return member is null ? null : (TAttribute?)Attribute.GetCustomAttribute(member, typeof(TAttribute));
        }

        public static bool IsObsolete(this Enum value) => value.GetAttribute<ObsoleteAttribute>() is not null;
    }

    // Marks API changes planned for Dalamud API 16; Dalamud's source compiled here uses it.
    [AttributeUsage(AttributeTargets.All, Inherited = false)]
    internal sealed class Api16ToDoAttribute : Attribute
    {
        public Api16ToDoAttribute(string what, string what2 = "")
        {
        }
    }
}

namespace Dalamud.Interface
{
    /// <summary>The fonts the preview session loaded, set before each capture.</summary>
    public static class UiBuilder
    {
        public static ImFontPtr DefaultFont { get; set; }
        public static ImFontPtr IconFont { get; set; }
        public static ImFontPtr IconFontFixedWidth { get; set; }
        public static ImFontPtr MonoFont { get; set; }
    }
}

namespace Dalamud.Interface.Utility
{
    /// <summary>The parts of Dalamud's ImGuiHelpers that don't need the game. The preview renders at scale 1.</summary>
    public static class ImGuiHelpers
    {
        public static ImGuiViewportPtr MainViewport => ImGui.GetMainViewport();

        public static float GlobalScale => ImGui.GetIO().FontGlobalScale;

        [Obsolete("Use GlobalScale. It's always safe now.")]
        public static float GlobalScaleSafe => GlobalScale;

        public static unsafe bool IsImGuiInitialized =>
            ImGui.GetCurrentContext().Handle is not null && ImGui.GetIO().Handle is not null;

        public static bool CheckIsWindowOnMainViewport() => MainViewport.ID == ImGui.GetWindowViewport().ID;

        public static Vector2 ScaledVector2(float x) => new Vector2(x, x) * GlobalScale;
        public static Vector2 ScaledVector2(float x, float y) => new Vector2(x, y) * GlobalScale;
        public static Vector4 ScaledVector4(float x, float y, float z, float w) => new Vector4(x, y, z, w) * GlobalScale;

        public static void ForceNextWindowMainViewport() => ImGui.SetNextWindowViewport(MainViewport.ID);

        public static void ScaledDummy(float size) => ScaledDummy(size, size);
        public static void ScaledDummy(float x, float y) => ScaledDummy(new Vector2(x, y));
        public static void ScaledDummy(Vector2 size) => ImGui.Dummy(size * GlobalScale);
        public static void ScaledIndent(float size) => ImGui.Indent(size * GlobalScale);

        public static void ScaledRelativeSameLine(float offset, float spacing = -1.0f)
            => ImGui.SameLine(ImGui.GetCursorPosX() + (offset * GlobalScale), spacing);

        public static void SetNextWindowPosRelativeMainViewport(Vector2 position, ImGuiCond condition = ImGuiCond.None, Vector2 pivot = default)
            => ImGui.SetNextWindowPos(position + MainViewport.Pos, condition, pivot);

        public static void SetWindowPosRelativeMainViewport(ImU8String name, Vector2 position, ImGuiCond condition = ImGuiCond.None)
            => ImGui.SetWindowPos(name, position + MainViewport.Pos, condition);

        public static List<Vector4> DefaultColorPalette(int swatchCount = 32)
        {
            var palette = new List<Vector4>(swatchCount);
            for (var i = 0; i < swatchCount; i++)
            {
                float r = 0f, g = 0f, b = 0f;
                ImGui.ColorConvertHSVtoRGB(i / 31.0f, 0.7f, 0.8f, ref r, ref g, ref b);
                palette.Add(new Vector4(r, g, b, 1.0f));
            }

            return palette;
        }

        public static Vector2 GetButtonSize(ImU8String text)
            => ImGui.CalcTextSize(text) + (ImGui.GetStyle().FramePadding * 2);

        public static void ClickToCopyText(ImU8String text, ImU8String textCopy = default, Vector4? color = null)
        {
            using (Raii.ImRaii.PushColor(ImGuiCol.Text, color))
                ImGui.Text(text.Span);

            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                using (Raii.ImRaii.Tooltip())
                {
                    using (Raii.ImRaii.PushFont(UiBuilder.IconFont))
                        ImGui.Text(FontAwesomeIcon.Copy.ToIconString());
                    ImGui.SameLine();
                    ImGui.Text(textCopy.IsNull ? text.Span : textCopy.Span);
                }
            }

            text.Recycle();
            textCopy.Recycle();
        }

        public static void SafeTextWrapped(ImU8String text) => ImGui.TextWrapped(text);

        public static void CenteredText(ImU8String text)
        {
            CenterCursorForText(text.Span);
            ImGui.Text(text);
        }

        public static void CenterCursorForText(ImU8String text) => CenterCursorFor(ImGui.CalcTextSize(text).X);

        public static void CenterCursorFor(float itemWidth)
            => ImGui.SetCursorPosX((int)((ImGui.GetWindowWidth() - itemWidth) / 2));

        public static unsafe bool IsNotNullAndLoaded(this ImFontPtr ptr) => !ptr.IsNull && ptr.IsLoaded();

        public static ImFontPtr OrElse(this ImFontPtr self, ImFontPtr other) => self.IsNull ? other : self;
    }
}
