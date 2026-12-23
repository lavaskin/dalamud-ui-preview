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

    /// <summary>The exception the scene threw, if it failed to render. Its PNG may be missing.</summary>
    public string? Error { get; init; }

    public bool Failed => Error is not null || Assertions.Count > 0;
}

/// <summary>A failed IM_ASSERT. In game, Dalamud logs these; the preview reports them per scene.</summary>
public sealed record ImGuiAssertion(string Expression, string File, int Line)
{
    public override string ToString() => $"{Expression} ({Path.GetFileName(File)}:{Line})";
}
