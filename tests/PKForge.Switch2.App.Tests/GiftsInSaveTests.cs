using PKForge.App.Services;
using PKForge.Domain;
using PKForge.Engine;
using PKHeX.Core;

namespace PKForge.Switch2.App.Tests;

// The Mystery Gift gallery marked only what PKForge itself had handed out: a gift received in the game looked new.
public sealed class GiftsInSaveTests
{
    public static TheoryData<GameVersion> SwitchGames =>
        [GameVersion.GP, GameVersion.SW, GameVersion.PLA, GameVersion.BD, GameVersion.VL, GameVersion.ZA];

    [Theory, MemberData(nameof(SwitchGames))]
    public void Find_SaveWithoutGiftPokemon_IsEmpty(GameVersion version)
    {
        using var session = new SaveEngine().OpenBlankSession(version);

        Assert.Empty(GiftsInSave.Find(session));
    }

    // Cards given out again under a new number, with the same trainer, ID and moves: the later one's Pokémon fits both.
    static readonly (int CardId, int Again)[] Twins = [(62, 9025), (70, 9030)];

    // The pinned PKHeX cannot match the Pokémon it makes from this card itself (HOME's Celebi).
    static readonly (GameVersion, int CardId)[] NotMadeRight = [(GameVersion.SW, 9036)];

    // One gift at a time, so a card that another card's Pokémon would also mark shows up by name.
    [Theory, MemberData(nameof(SwitchGames))]
    public void Find_EachGiftPokemonInTheBoxes_NamesItsCardAndNoOther(GameVersion version)
    {
        using var session = new SaveEngine().OpenBlankSession(version);
        var service = new EventDatabaseService();
        var gifts = service.GetGifts(session).Where(gift => gift.Kind == EventGiftKind.Pokemon)
            .DistinctBy(gift => (gift.CardId, gift.Species)).ToList();
        Assert.NotEmpty(gifts);

        var wrong = new List<string>();
        foreach (var gift in gifts.Where(gift => !NotMadeRight.Contains((version, gift.CardId))))
        {
            Assert.True(service.Receive(session, gift.Id, 0, 0).Success);
            if (version == GameVersion.ZA && gift.CardId is >= 9031 and <= 9033)
                GiveHomeStarterIVs(session);
            int[] cards = version == GameVersion.VL && Twins.Where(twin => gift.CardId == twin.Again).ToArray() is [var pair]
                ? [pair.CardId, pair.Again] : [gift.CardId];
            var found = GiftsInSave.Find(session);
            if (!found.SetEquals(cards.Select(card => (card, gift.Species))))
                wrong.Add($"{gift.CardId} {gift.Title} (species {gift.Species}): found [{string.Join(", ", found)}]");
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} of {gifts.Count}:\n{string.Join('\n', wrong)}");
    }

    // Pokémon HOME gives these three perfect IVs and 20 in the rest; PKHeX's own copies get 0 there and match no card.
    static void GiveHomeStarterIVs(ISaveEngineSession session)
    {
        var export = session.ExportSlot(0, 0);
        var pk = EntityBytes.Parse(export.Data, export.Format)!;
        pk.SetIVs([31, 31, 31, 20, 20, 20]);
        pk.RefreshChecksum();
        var data = new byte[pk.SIZE_PARTY];
        pk.WriteDecryptedDataParty(data);
        Assert.True(session.ImportSlot(0, 0, data, export.Format));
    }

    [Fact]
    public void Find_GiftInTheParty_IsFound()
    {
        using var session = new SaveEngine().OpenBlankSession(GameVersion.ZA);
        var service = new EventDatabaseService();
        var xerneas = service.GetGifts(session).Single(gift => gift.CardId == 1613);
        Assert.True(service.Receive(session, xerneas.Id, 0, 0).Success);
        session.DuplicateSlot(0, 0, -1, 0);
        session.ClearBox(0);

        Assert.Equal([(1613, (int)Species.Xerneas)], GiftsInSave.Find(session));
    }
}
