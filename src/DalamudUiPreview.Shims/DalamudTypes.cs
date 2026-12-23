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
}

namespace Dalamud.Interface
{
    public enum FontAwesomeIcon
    {
        None = 0,
        Search = 0xF002,
        Heart = 0xF004,
        Star = 0xF005,
        User = 0xF007,
        Check = 0xF00C,
        Times = 0xF00D,
        Cog = 0xF013,
        TrashAlt = 0xF2ED,
        Home = 0xF015,
        Clock = 0xF017,
        Download = 0xF019,
        Redo = 0xF01E,
        Sync = 0xF021,
        Lock = 0xF023,
        Tag = 0xF02B,
        Book = 0xF02D,
        Bookmark = 0xF02E,
        Edit = 0xF044,
        Play = 0xF04B,
        Pause = 0xF04C,
        Stop = 0xF04D,
        StepForward = 0xF051,
        ChevronLeft = 0xF053,
        ChevronRight = 0xF054,
        PlusCircle = 0xF055,
        MinusCircle = 0xF056,
        TimesCircle = 0xF057,
        CheckCircle = 0xF058,
        QuestionCircle = 0xF059,
        InfoCircle = 0xF05A,
        ArrowLeft = 0xF060,
        ArrowRight = 0xF061,
        ArrowUp = 0xF062,
        ArrowDown = 0xF063,
        Plus = 0xF067,
        Minus = 0xF068,
        ExclamationCircle = 0xF06A,
        Eye = 0xF06E,
        EyeSlash = 0xF070,
        ExclamationTriangle = 0xF071,
        ChevronUp = 0xF077,
        ChevronDown = 0xF078,
        Folder = 0xF07B,
        FolderOpen = 0xF07C,
        Cogs = 0xF085,
        ExternalLinkAlt = 0xF35D,
        Upload = 0xF093,
        Unlock = 0xF09C,
        Wrench = 0xF0AD,
        Filter = 0xF0B0,
        Link = 0xF0C1,
        Copy = 0xF0C5,
        Save = 0xF0C7,
        Bars = 0xF0C9,
        List = 0xF03A,
        Sort = 0xF0DC,
        Undo = 0xF0E2,
        Clipboard = 0xF328,
        FileImport = 0xF56F,
        FileExport = 0xF56E,
        Trash = 0xF1F8,
        SlidersH = 0xF1DE,
        EllipsisV = 0xF142,
        EllipsisH = 0xF141,
        SyncAlt = 0xF2F1,
        RedoAlt = 0xF2F9,
        UndoAlt = 0xF2EA,
        Pen = 0xF304,
        Bug = 0xF188,
        Terminal = 0xF120,
        Code = 0xF121,
        Magic = 0xF0D0,
        Palette = 0xF53F,
        Dice = 0xF522,
        ShieldAlt = 0xF3ED,
        Crown = 0xF521,
    }

    public static class FontAwesomeIconExtensions
    {
        public static string ToIconString(this FontAwesomeIcon icon)
            => icon == FontAwesomeIcon.None ? string.Empty : char.ConvertFromUtf32((int)icon);
    }

    public static class UiBuilder
    {
        public static ImFontPtr DefaultFont { get; set; }
        public static ImFontPtr IconFont { get; set; }
        public static ImFontPtr MonoFont { get; set; }
    }
}

namespace Dalamud.Interface.Colors
{
    public static class ImGuiColors
    {
        public static readonly Vector4 DalamudRed = new(1.0f, 0.0f, 0.0f, 1.0f);
        public static readonly Vector4 DalamudGrey = new(0.6f, 0.6f, 0.6f, 1.0f);
        public static readonly Vector4 DalamudGrey2 = new(0.45f, 0.45f, 0.45f, 1.0f);
        public static readonly Vector4 DalamudGrey3 = new(0.28f, 0.28f, 0.28f, 1.0f);
        public static readonly Vector4 DalamudWhite = new(1.0f, 1.0f, 1.0f, 1.0f);
        public static readonly Vector4 DalamudWhite2 = new(0.9f, 0.9f, 0.9f, 1.0f);
        public static readonly Vector4 DalamudOrange = new(1.0f, 0.6f, 0.2f, 1.0f);
        public static readonly Vector4 DalamudYellow = new(1.0f, 0.9f, 0.2f, 1.0f);
        public static readonly Vector4 DalamudViolet = new(0.7f, 0.5f, 1.0f, 1.0f);
        public static readonly Vector4 TankBlue = new(0.2f, 0.4f, 0.9f, 1.0f);
        public static readonly Vector4 HealerGreen = new(0.2f, 0.8f, 0.3f, 1.0f);
        public static readonly Vector4 DPSRed = new(0.8f, 0.2f, 0.2f, 1.0f);
        public static readonly Vector4 ParsedGreen = new(0.12f, 1.0f, 0.0f, 1.0f);
        public static readonly Vector4 ParsedBlue = new(0.0f, 0.44f, 0.87f, 1.0f);
        public static readonly Vector4 ParsedPurple = new(0.64f, 0.21f, 0.93f, 1.0f);
        public static readonly Vector4 ParsedOrange = new(1.0f, 0.5f, 0.0f, 1.0f);
        public static readonly Vector4 ParsedGold = new(0.9f, 0.8f, 0.5f, 1.0f);
        public static readonly Vector4 ParsedPink = new(0.89f, 0.41f, 0.65f, 1.0f);
    }
}

namespace Dalamud.Interface.Utility
{
    public static class ImGuiHelpers
    {
        public static float GlobalScale { get; set; } = 1.0f;
        public static float GlobalScaleSafe => GlobalScale > 0f ? GlobalScale : 1.0f;

        public static void ScaledDummy(float size)
            => ImGui.Dummy(new Vector2(size * GlobalScaleSafe, size * GlobalScaleSafe));

        public static void ScaledDummy(float width, float height)
            => ImGui.Dummy(new Vector2(width * GlobalScaleSafe, height * GlobalScaleSafe));

        public static void ScaledIndent(float indent)
            => ImGui.Indent(indent * GlobalScaleSafe);

        public static Vector2 GetButtonSize(string text)
        {
            var style = ImGui.GetStyle();
            return ImGui.CalcTextSize(text) + style.FramePadding * 2f;
        }
    }
}
