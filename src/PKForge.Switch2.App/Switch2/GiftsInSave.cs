using PKForge.Domain;
using PKForge.Engine;
using PKHeX.Core;

namespace PKForge.App.Services;

/// <summary>
/// The Mystery Gift cards whose Pokémon are in the save's boxes or party, however they got there: PKHeX names the card
/// each one came from. Load the game's event archive first (<see cref="EventArchive"/>), or its cards are not known.
/// </summary>
public static class GiftsInSave
{
    public static HashSet<(int CardId, int Species)> Find(ISaveEngineSession session)
    {
        var found = new HashSet<(int CardId, int Species)>();
        foreach (var slot in session.Snapshot.Slots.Where(slot => slot.Species is not null))
        {
            try
            {
                var export = session.ExportSlot(slot.Box, slot.Slot);
                // Every Switch game's card sets the event mark, so only those few need the slow analysis.
                if (EntityBytes.Parse(export.Data, export.Format) is not { FatefulEncounter: true } pk
                    || new LegalityAnalysis(pk) is not { EncounterMatch: MysteryGift match } analysis || match.Context != pk.Context)
                    continue;
                // Some cards were given out again under a new number, and the Pokémon cannot tell which: mark them all.
                var rating = match.GetMatchRating(pk);
                foreach (var card in EncounterGenerator.GetEncounters(pk, analysis.Info).OfType<MysteryGift>().Append(match))
                    if (card.Context == pk.Context && card.Species == match.Species && card.GetMatchRating(pk) == rating)
                        found.Add((card.CardID, card.Species));
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // One unreadable Pokémon must not keep the gallery from opening.
                AppLog.Error("events", $"Box {slot.Box + 1} slot {slot.Slot + 1} could not be checked for a gift", error);
            }
        }
        return found;
    }
}
