using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client
{
    // These hidden Core printings have distinct rules at 258741. Keep their DBFs and
    // definitions separate even though CardIdentity groups them for deck copy limits.
    internal static class ReservePrintings
    {
        internal static void AddGenerated(Dictionary<string, Card> definitions, Dictionary<string, Card> printings)
        {
            // The optional Classic catalog is absent in an offline Wild installation.
            // Harth still creates the physical Classic Vanish, without opening Classic.
            const string id = "VAN_NEW1_004";
            const int dbf = 68548;
            if (definitions.TryGetValue(id, out var existing))
            {
                if (existing.AssetId != dbf || !existing.Implemented)
                    throw new InvalidOperationException("Classic Vanish definition mismatch.");
                return;
            }
            var vanish = definitions["NEW1_004"];
            if (vanish.AssetId != 196 || !vanish.Implemented || vanish.Cost != 6)
                throw new InvalidOperationException("Vanish effect missing.");
            var generated = vanish.AsPrinting(id, dbf, CardSet.VANILLA);
            generated.Tags.Remove(GameTag.COLLECTIBLE);
            printings.Add(id, generated);
        }

        internal static IEnumerable<Card> Load(Card[] definitions)
        {
            // DED_504 summons the current Imp token. Its original definition
            // supplies the same 1/1 Demon body and Imp family tag.
            var imp = definitions.Single(c => c.AssetId == 47502 && c.Id == "GIL_191t")
                .AsPrinting("CORE_GIL_191t", 71812, CardSet.CORE_MODERN);
            imp.Implemented = true;
            yield return imp;

            Card Reserve(int dbf, string id, int originalDbf, string originalId, string text = null)
            {
                var source = definitions.Single(c => c.AssetId == originalDbf && c.Id == originalId);
                var tags = source.Tags.Where(t => t.Key != GameTag.CARD_SET && t.Key != GameTag.CARDRACE)
                    .Select(t => new Tag(t.Key, (TagValue)t.Value)).ToList();
                tags.Add(new Tag(GameTag.CARD_SET, (TagValue)1810));
                tags.Add(new Tag(GameTag.CARDNAME, source.Name));
                tags.Add(new Tag(GameTag.CARDTEXT, text ?? source.Text));
                tags.Add(new Tag((GameTag)1413, (TagValue)originalDbf));
                return CardLoader.Build(new CardFacts.Entity { Id = id, AssetId = dbf, Tags = tags.ToArray() }, overlay: true);
            }

            var gang = Reserve(95744, "CORE_ICC_466", 42395, "ICC_466",
                "[x]<b>Taunt</b>\n<b>Battlecry:</b> Summon a\ncopy of this minion.");
            gang.SetPrintedRaces(Race.DRAENEI);
            yield return gang;
            var pillager = Reserve(95757, "CORE_ICC_910", 45975, "ICC_910");
            pillager.SetPrintedRaces(Race.UNDEAD);
            yield return pillager;
            yield return Reserve(118027, "CORE_MAW_017", 79602, "MAW_017");
        }

        internal static void Apply(Dictionary<string, Card> cards, Action<int, string, Action<Card>> register)
        {
            void Bind(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    configure(card);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                });
            }
            Bind(95744, "CORE_ICC_466", card => card.Power = new Power
            {
                PowerTask = new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT)
            });

            // The older 6-mana Combo can still hit heroes. Its 5-mana counterpart
            // deals twice as much per preceding play and only targets minions.
            var original = cards["ICC_910"];
            if (original.AssetId != 45975 || original.Cost != 6 || original.Power?.ComboTask == null)
                throw new InvalidOperationException("Unexpected Spectral Pillager base definition.");
            Bind(95757, "CORE_ICC_910", card => card.UseBehaviourFrom(original));
            original.SetPrintedCost(5);
            original.SetPrintedRaces(Race.UNDEAD);
            original.Text = "[x]<b>Combo:</b> Deal 2 damage to\na minion for each other card\nyou've played this turn.";
            original.TargetingAvailabilityPredicate = null;
            original.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_FOR_COMBO, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            original.Power = new Power
            {
                ComboTask = ComplexTask.Create(new GetGameTagControllerTask(GameTag.NUM_CARDS_PLAYED_THIS_TURN),
                    new MathSubstractionTask(1), new MathMultiplyTask(2), new DamageNumberTask(EntityType.TARGET))
            };
            var lawyer = cards["MAW_017"];
            if (!lawyer.Implemented || lawyer.AssetId != 79602 || lawyer.Power?.PowerTask == null)
                throw new InvalidOperationException("Missing Class Action Lawyer effect.");
            lawyer.SetPrintedRaces(Race.DRAENEI);
            Bind(118027, "CORE_MAW_017", card => card.UseBehaviourFrom(lawyer));
        }
    }
}
