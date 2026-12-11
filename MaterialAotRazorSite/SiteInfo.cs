namespace MaterialRazorSite;

/// <summary>
/// The numbers the page shows, in one place. A test checks the count against the
/// files in MaterialAOTWasm.Web/Razor, so the hero cannot drift from the controls.
/// </summary>
public static class SiteInfo
{
    /// <summary>The .razor controls the site copies.</summary>
    public const int ControlCount = 93;

    /// <summary>The size of the published module, as the hero shows it.</summary>
    public const string ModuleSize = "2.6 MB";
}
