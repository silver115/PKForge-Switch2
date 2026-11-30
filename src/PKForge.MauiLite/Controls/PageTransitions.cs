namespace PKForge.MauiLite;

/// <summary>MauiLite only: whether page changes animate as MAUI's do on Android. The Switch app turns them on only
/// when it draws on the GPU, since full-screen fades cost too much on the CPU; tests and the headless host leave them
/// off.</summary>
public static class PageTransitions
{
    public static bool Enabled { get; set; }
}
