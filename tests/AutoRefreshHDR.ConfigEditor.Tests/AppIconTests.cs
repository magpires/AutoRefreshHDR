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

    [Fact]
    public void LoadAppIconBitmap_LoadsHighResolutionLogoForAboutDialog()
    {
        using var bitmap = global::ConfigEditor.ConfigEditorForm.LoadAppIconBitmap(128);

        Assert.NotNull(bitmap);
        Assert.Equal(128, bitmap.Width);
        Assert.Equal(128, bitmap.Height);
    }

    [Fact]
    public void AboutForm_DisplaysLogoPictureBoxWithLoadedImage()
    {
        using var aboutForm = new global::ConfigEditor.ConfigEditorForm.AboutForm();
        var pictureBoxes = FindControls<System.Windows.Forms.PictureBox>(aboutForm);

        var logoBox = Assert.Single(pictureBoxes);
        Assert.NotNull(logoBox.Image);
    }

    private static List<T> FindControls<T>(System.Windows.Forms.Control root) where T : System.Windows.Forms.Control
    {
        var results = new List<T>();
        foreach (System.Windows.Forms.Control child in root.Controls)
        {
            if (child is T match)
                results.Add(match);
            results.AddRange(FindControls<T>(child));
        }

        return results;
    }
}
