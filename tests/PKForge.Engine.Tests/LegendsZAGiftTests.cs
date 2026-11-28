using PKHeX.Core;
using PKForge.Engine;
using Xunit;

namespace PKForge.Engine.Tests;

// The gift list had no Legends: Z-A (Gen9a) case, so the game's Mystery Gift gallery listed nothing.
[Collection(nameof(EventDatabaseCollection))] // reads the process-wide event database
public sealed class LegendsZAGiftTests
{
    [Fact]
    public void ZASave_ListsShinyXerneas_AndReceivesItLegal()
    {
        var save = BlankSaveFile.Get(GameVersion.ZA, "PKForge", LanguageID.English);
        using var session = new SaveEngineSession(save, null);
        var service = new EventDatabaseService();

        var xerneas = Assert.Single(service.GetGifts(session), g => g.CardId == 1613);
        Assert.True(xerneas.Shiny);
        Assert.True(service.Receive(session, xerneas.Id, 0, 0).Success);

        var received = save.GetBoxSlotAtIndex(0, 0);
        Assert.Equal((ushort)Species.Xerneas, received.Species);
        Assert.True(new LegalityAnalysis(received).Valid);
    }
}
