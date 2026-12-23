namespace DalamudUiPreview;

public sealed record CaptureResult(
    string SceneName,
    string Title,
    string OutputPath,
    int CanvasWidth,
    int CanvasHeight,
    int WindowWidth,
    int WindowHeight,
    string? Notes)
{
    /// <summary>ImGui assertions that failed while the scene rendered, such as unbalanced Push/Pop calls.</summary>
    public IReadOnlyList<ImGuiAssertion> Assertions { get; init; } = [];
}

/// <summary>A failed IM_ASSERT. In game, Dalamud logs these; the preview reports them per scene.</summary>
public sealed record ImGuiAssertion(string Expression, string File, int Line)
{
    public override string ToString() => $"{Expression} ({Path.GetFileName(File)}:{Line})";
}
