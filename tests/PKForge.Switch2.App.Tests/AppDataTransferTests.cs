using PKForge.App.Services;
using PKForge.Domain;

namespace PKForge.Switch2.App.Tests;

// Switch 2 data archives carry no preferences yet, so exporting and importing must not stop over them.
public class AppDataTransferTests
{
    [Fact]
    public void ReadPreferencesIsEmpty() => Assert.Empty(AppDataTransfer.ReadPreferences());

    [Fact]
    public void ApplyPreferencesAcceptsAnything() => AppDataTransfer.ApplyPreferences([new PreferenceValue("hax_mode", "bool", "true")]);
}
