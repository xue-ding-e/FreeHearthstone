using System;
using System.Collections.Generic;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static partial class Program
{
    private static void ConstructedDeckAdmission()
    {
        foreach (var code in new[] { KingsbaneFixture.Code, KingsbaneFixture.HistoricalCode })
            NativeKingsbane(code);
        foreach (var (id, dbf) in new[] { ("BOT_914", 50477), ("DAL_800", 56047), ("TOY_700", 104819) })
        {
            var deck = LocalDecks.WildDraft("Wild", "HERO_08", new[] { id }, null, complete: true);
            var capture = new Capture();
            var match = new NativeMatch(capture.Send, deck, "priest", 37) { IsWild = true, StartingPlayer = 1 };
            match.Start();
            var owner = match.Game.Player1;
            Check(deck.Build().Single().AssetId == dbf && deck.CardIds.Single() == id &&
                match.Game.UsesCurrentPrintings && match.Game.PoolFormat == GenerationFormat.Wild &&
                owner.DeckCards.All(c => c.Implemented && c.Id != id) && owner.DeckCards.Count is 20 or 30 or 40 &&
                match.EngineStartCount == owner.DeckZone.Count + owner.HandZone.Count(c => c.Card.Id != "GAME_005") &&
                match.EngineStartHero == owner.Hero.Card.Id && owner.Hero.HeroPower != null,
                id + " expands only the match copy and sends a real hero, power and deck");
            var offer = capture.Last<EntityChoices>(17);
            Check(offer.PlayerId == owner.PlayerId && offer.Entities.Count > 0, id + " native mulligan");
            match.SendChoices(offer.Id, new List<int>());
            capture.SerializeAll();
            AdmitFixture("single-deck", id, owner.PlayerId, capture.HistorySnapshots(), match.Game);
            Console.WriteLine($"PASS native single deck {id}/{dbf}: {match.EngineStartHero} x{match.EngineStartCount}");
        }
    }

    private static void NativeKingsbane(string code)
    {
        var data = DeckCodeText.TryDecode(code, strict: true);
        string Id(int dbf) => ConstructedIds.DeckPrinting(dbf).Id;
        var plan = NativeDeckCodeImport.RequireCompleteImport(NativeDeckCodeImport.Plan(
            ConstructedIds.Hero(data.Hero).Id, "Kingsbane", "Wild",
            data.Cards.Select(r => (Id(r.dbId), r.qty)),
            data.Sideboards.Select(r => (Id(r.owner), Id(r.dbId), r.qty)), wild: true, preserveUnsupported: true));
        Check(plan.AwaitingSupport == 0 && plan.Dropped == 0, "Kingsbane admission must be lossless");
        var deck = LocalDecks.WildDraft(plan.Name, plan.Hero, plan.Cards.ToArray(), plan.Sideboards, complete: true);
        var capture = new Capture();
        var match = new NativeMatch(capture.Send, deck, "priest", 120) { IsWild = true, StartingPlayer = 1 };
        match.Start();
        var game = match.Game;
        var owner = game.Player1;
        var main = data.Cards.SelectMany(r => Enumerable.Repeat(r.dbId, r.qty)).Order().ToArray();
        var band = data.Sideboards.Select(r => r.dbId).Order().ToArray();
        Check(main.Length == 40 && band.Length == 3 && data.Sideboards.All(r => r.owner == 90749 && r.qty == 1) &&
            owner.DeckCards.Select(c => c.AssetId).Order().SequenceEqual(main) &&
            DeckbuildingRules.Remaining(owner, DeckbuildingRules.Etc).Select(c => c.Card.AssetId).Order().SequenceEqual(band) &&
            match.EngineStartCount == 40 && match.EngineStartHero == "HERO_03" && owner.Hero.Health == 40 &&
            game.UsesCurrentPrintings && game.PoolFormat == GenerationFormat.Wild, "native 40 + 3 setup, printing and health");
        var offer = capture.Last<EntityChoices>(17);
        Check(offer.Entities.Count == 3 && offer.PlayerId == owner.PlayerId, "Kingsbane opening offer");
        match.SendChoices(offer.Id, new List<int>());
        Check(game.CurrentPlayer == owner && owner.Choice == null, "Kingsbane reached play");
        // Draw actual submitted copies only. The fixture stages mana so the first
        // turn can exercise the weapon, its deathrattle and the complete band.
        owner.BaseMana = 10;
        void Use(string id)
        {
            var source = owner.HandZone.FirstOrDefault(c => c.Card.Id == id)
                ?? Generic.Draw(owner, owner.DeckZone.First(c => c.Card.Id == id));
            var options = PublishOptions(match, capture);
            int play = options.Options.FindIndex(o => o.MainOption?.Id == match.WireReturnId(source.Id) && o.MainOption.PowerKeyword == 0);
            Check(play >= 0, id + " has a native play option");
            match.SendOption(options.Id, play, 0, -1, source is Minion ? 1 : 0);
        }
        Use("LOOT_542");
        Use("CS2_074");
        Check(owner.Hero.Weapon.Card.AssetId == 47035 && owner.Hero.Weapon.AttackDamage == 3, "Kingsbane keeps the weapon buff");
        Use("CS2_233");
        Check(owner.Hero.Weapon == null && owner.DeckZone.Single(c => c.Card.AssetId == 47035)[SabberStoneCore.Enums.GameTag.ATK] == 3,
            "Kingsbane shuffles its buffed printing into the deck");
        Use("ETC_080");
        var choice = capture.Last<EntityChoices>(17);
        var actors = DeckDiscoverWireState(HistoryBefore(capture, choice));
        var members = choice.Entities.Select(id => Cards.FromId(actors[id].Card).AssetId).ToArray();
        Check(owner.Choice != null && members.Order().SequenceEqual(band), "native band reveals all original sideboard DBFs");
        int slot = Array.FindIndex(members, n => n == 53756 || n == 95744);
        Check(slot >= 0, "native band contains the requested original or reserve printing");
        match.SendChoices(choice.Id, new List<int> { choice.Entities[slot] });
        Check(owner.Choice == null && owner.HandZone.Any(c => c.Card.AssetId == members[slot]) &&
            DeckbuildingRules.Remaining(owner, DeckbuildingRules.Etc).Length == 2 &&
            deck.Build().Select(c => c.AssetId).Order().SequenceEqual(main) &&
            deck.Sideboards[DeckbuildingRules.Etc].Select(id => Cards.FromId(id).AssetId).Order().SequenceEqual(band),
            "only the match consumes the selected band slot");
        capture.SerializeAll();
        AdmitFixture("kingsbane", "LOOT_542", owner.PlayerId, capture.HistorySnapshots(), game);
        Console.WriteLine($"PASS native Kingsbane 40+3: 40 Health, mulligan, equip, buff, shuffle and choose {members[slot]}");
    }
}
