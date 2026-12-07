namespace AutoRefreshHDR.ConfigEditor.Tests;

public sealed class AppIconTests
{
    [Fact]
    public void LoadAppIcon_LoadsEmbeddedMultiResolutionIcon()
    {
        using var icon = global::ConfigEditor.ConfigEditorForm.LoadAppIcon();

        Assert.NotNull(icon);
        Assert.True(icon.Width > 0 && icon.Height > 0);
    }
}
