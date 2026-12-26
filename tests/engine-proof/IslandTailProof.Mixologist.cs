using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// VAC_523 Mixologist and VAC_523t Mixologist's Special (partial proof file).
internal static partial class IslandTailProof
{
    private static void RegisterMixologist()
    {
        Card mixologist = Cards.All.Single(c => c.AssetId == 106374 && (int)c.Set == 1905);
        Check(mixologist.Id == "VAC_523" && mixologist.Name == "Mixologist" && mixologist.Implemented &&
            EffectModules.ByDbfId.ContainsKey(106374), "VAC_523 Mixologist registered at dbf 106374");
        Check(mixologist.Type == CardType.MINION && mixologist.Cost == 3 && mixologist.ATK == 2 && mixologist.Health == 3 &&
            mixologist.Class == CardClass.NEUTRAL && mixologist.Rarity == Rarity.EPIC && mixologist.Collectible && (int)mixologist.Set == 1905,
            "VAC_523 printed 3-mana 2/3 Neutral Epic row");
        Check(mixologist[GameTag.BATTLECRY] == 1 && mixologist.ExcludeFromLegacyRandomPools && WildCatalog.IsPrinting(mixologist) &&
            WildCatalog.IsConstructed("VAC_523") && Cards.IsFormatLegal(mixologist, FormatType.FT_WILD) && NotStandard(mixologist),
            "VAC_523 Battlecry body and Wild-only admission");

        Card potionTemplate = Cards.All.Single(c => c.AssetId == 109439 && (int)c.Set == 1905);
        Check(potionTemplate.Id == "VAC_523t" && potionTemplate.Name == "Mixologist's Special" && potionTemplate.Implemented &&
            EffectModules.ByDbfId.ContainsKey(109439), "VAC_523t Mixologist's Special registered at dbf 109439");
        Check(potionTemplate.Type == CardType.SPELL && potionTemplate.Cost == 1 && potionTemplate.Class == CardClass.NEUTRAL &&
            potionTemplate.Rarity == Rarity.INVALID && !potionTemplate.Collectible && (int)potionTemplate.Set == 1905,
            "VAC_523t printed 1-Cost Neutral token spell row");
        Check(potionTemplate.ExcludeFromLegacyRandomPools && NotStandard(potionTemplate) && !WildCatalog.IsConstructed(potionTemplate.Id),
            "VAC_523t token pool isolation");
    }

    // Play Mixologist in a fresh game with an optional pre-play board setup and answer ingredient choices until the
    // crafted potion enters hand. Loops seeds until the first and second choice both offer the wanted ingredients.
    private static (Game Game, Controller Player, Card First, Card Second, IPlayable Potion) CraftMixologist(
        int startSeed, string firstText, string secondText, Action<Game, Controller> beforePlay = null)
    {
        for (int seed = startSeed; seed < startSeed + 400; seed++)
        {
            var game = NewGame(CardClass.MAGE, seed: seed);
            var player = game.Player1;
            beforePlay?.Invoke(game, player);
            Core2026Proof.Play(game, player, "VAC_523");
            game.DeathProcessingAndAuraUpdate();
            var view1 = game.GetPendingDecisions().Single();
            var offers1 = view1.Options.Select(o => game.IdEntityDic[o.EntityId].Card).ToArray();
            int index1 = Array.FindIndex(offers1, c => c.Text != null && c.Text.Contains(firstText));
            if (index1 < 0) continue;
            Card first = offers1[index1];
            Answer(game, index1);
            var view2 = game.GetPendingDecisions().Single();
            var offers2 = view2.Options.Select(o => game.IdEntityDic[o.EntityId].Card).ToArray();
            int index2 = Array.FindIndex(offers2, c => c.Text != null && c.Text.Contains(secondText));
            if (index2 < 0) continue;
            Card second = offers2[index2];
            Answer(game, index2);
            game.DeathProcessingAndAuraUpdate();
            Check(NoChoice(game), "crafting fixture completed both ingredient choices");
            Check(player.HandZone.Count == 1, "crafting fixture produced exactly one potion in hand");
            return (game, player, first, second, player.HandZone[0]);
        }
        throw new Exception("island-tail: no Mixologist seed found for " + firstText + " + " + secondText);
    }

    private static void Mixologist()
    {
        RegisterMixologist();

        // Armor + Demon: Stonescale Oil (Gain 4 Armor) and Netherbloom (Summon a 2/2 Demon).
        var armorDemon = CraftMixologist(131, "Gain 4 Armor", "Summon a 2/2 Demon");
        var g = armorDemon.Game;
        var p = armorDemon.Player;
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_523" && m.AttackDamage == 2 && m.Health == 3), "Mixologist enters as a 2/3");
        IPlayable potion = armorDemon.Potion;
        Check(potion.Card.Id == "VAC_523t" && potion.Card.Name == "Mixologist's Special" && potion.Card.Type == CardType.SPELL &&
            potion.Cost == 1 && potion.Card.Implemented, "the crafted card is a 1-Cost Mixologist's Special spell");
        Check(potion.Card.Text != null && potion.Card.Text.Contains(armorDemon.First.Text) && potion.Card.Text.Contains(armorDemon.Second.Text),
            "the crafted potion text combines both chosen ingredient texts");
        Check(potion.Card[GameTag.MODULAR_ENTITY_PART_1] != 0 && potion.Card[GameTag.MODULAR_ENTITY_PART_2] != 0,
            "the crafted potion records both ingredients in MODULAR_ENTITY_PART_1/2");
        Check(potion.Zone == p.HandZone && potion.Controller == p, "the crafted potion is in the caster's hand");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.DbfId == 106374), "history records Mixologist as the played card");
        Check(HistorySame(g), "VAC_523 history replay on snapshot restore");
        Core2026Proof.PlayEntity(g, p, potion);
        g.DeathProcessingAndAuraUpdate();
        Check(NoChoice(g), "the crafted potion cast resolved");
        Check(potion.Zone == p.GraveyardZone, "the crafted potion is consumed on cast");
        Check(p.Hero.Armor == 4, "Stonescale Oil ingredient grants 4 Armor to the caster");
        var demons = p.BoardZone.Where(m => m.Card.Id != "VAC_523" && m.Card.Type == CardType.MINION).ToArray();
        Check(demons.Length == 1 && demons[0].AttackDamage == 2 && demons[0].Health == 2 && demons[0].Controller == p,
            "Netherbloom ingredient summons one 2/2 Demon for the caster");
        Check(p.HandZone.Count == 0, "no ingredients or extra cards are left in hand");
        Check(HistorySame(g), "VAC_523 crafted potion cast history replay");

        // Sweep + buff: Felbloom (Deal 2 damage to all minions) and Goldthorn (Give your minions +2 Health).
        var sweepBuff = CraftMixologist(211, "Deal $2 damage to all minions", "Give your minions +2 Health",
            (game, player) => Core2026Proof.Summon(player.Opponent, Yeti));
        var g2 = sweepBuff.Game;
        var p2 = sweepBuff.Player;
        Core2026Proof.PlayEntity(g2, p2, sweepBuff.Potion);
        g2.DeathProcessingAndAuraUpdate();
        var mix2 = p2.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_523");
        var enemyYeti = p2.Opponent.BoardZone.SingleOrDefault(m => m.Card.Id == Yeti);
        Check(mix2 != null && mix2.AttackDamage == 2 && mix2.Health == 3,
            "Felbloom's 2 damage and Goldthorn's +2 Health combine on Mixologist: 2/3 -> 2/1 -> 2/3 (or 2/5 -> 2/3)");
        Check(enemyYeti != null && enemyYeti.AttackDamage == 4 && enemyYeti.Health == 3,
            "the enemy Yeti took Felbloom's 2 damage (4/5 -> 4/3) and did not get the friendly buff");
        Check(p2.HandZone.Count == 0 && p2.GraveyardZone.Any(c => c.Card.Id == "VAC_523t"), "the crafted spell was cast from hand");
        Check(HistorySame(g2), "VAC_523 sweep+buff history replay");

        // Targeted combination: Heart of Fire (Deal 3 damage) and Stonescale Oil (Gain 4 Armor).
        var targeted = CraftMixologist(307, "Deal $3 damage", "Gain 4 Armor");
        var g3 = targeted.Game;
        var p3 = targeted.Player;
        Check(targeted.Potion.Card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY) ||
            targeted.Potion.Card.MustHaveTargetToPlay, "a potion containing Heart of Fire inherits the target requirement");
        Core2026Proof.PlayEntity(g3, p3, targeted.Potion, p3.Opponent.Hero);
        g3.DeathProcessingAndAuraUpdate();
        Check(p3.Opponent.Hero.Damage == 3, "Heart of Fire ingredient deals 3 damage to the chosen enemy hero");
        Check(p3.Hero.Armor == 4, "Stonescale Oil ingredient grants 4 Armor in the same targeted potion");
        Check(p3.UsedMana == 1 && targeted.Potion.Zone == p3.GraveyardZone, "the composed potion is played for its (1) Cost");
        Check(HistorySame(g3), "VAC_523 targeted potion history replay");

        // First/second choices and clone/snapshot with the second ingredient choice pending.
        var g4 = NewGame(CardClass.MAGE, seed: 401);
        var q = g4.Player1;
        Core2026Proof.Play(g4, q, "VAC_523");
        g4.DeathProcessingAndAuraUpdate();
        var v1 = g4.GetPendingDecisions().Single();
        Check(v1.ControllerId == q.Id && v1.Options.Count == 3 && q.HandZone.Count == 0, "the first ingredient choice offers three options and nothing enters hand");
        var offers1 = v1.Options.Select(o => g4.IdEntityDic[o.EntityId].Card).ToArray();
        Check(offers1.Select(c => c.Id).Distinct().Count() == 3 && offers1.All(c => c.Type == CardType.SPELL && c.Cost == 1 && !c.Collectible && c.Text != null),
            "the first choice offers three distinct non-collectible 1-Cost Kazakus ingredient spells");
        string firstId = offers1[0].Id;
        string firstText = offers1[0].Text;
        Answer(g4, 0);
        Check(q.Choice != null && g4.Resolution.HasSuspendedEffect || q.Choice != null, "after the first ingredient the second choice is pending");
        var v2 = g4.GetPendingDecisions().Single();
        Check(v2.Options.Count == 3 && q.HandZone.Count == 0, "the second ingredient choice offers three options and still nothing enters hand");
        var offers2 = v2.Options.Select(o => g4.IdEntityDic[o.EntityId].Card).ToArray();
        Check(offers2.Select(c => c.Id).Distinct().Count() == 3 && offers2.All(c => c.Type == CardType.SPELL && c.Cost == 1 && !c.Collectible && c.Text != null),
            "the second choice offers three distinct non-collectible 1-Cost ingredients");
        Check(offers2.All(c => c.Id != firstId), "the second ingredient choice never offers the first chosen ingredient again");
        string secondText = offers2[0].Text;
        BlackTempleProof.VerifyCloneAndSnapshot(g4, "VAC_523 pending second ingredient", branch => Answer(branch, 0));
        Check(q.HandZone.Count == 1 && q.HandZone[0].Card.Id == "VAC_523t" && q.HandZone[0].Cost == 1,
            "clone/restore: the composed Mixologist's Special is crafted into hand");
        Check(q.HandZone[0].Card.Text.Contains(firstText) && q.HandZone[0].Card.Text.Contains(secondText),
            "clone/restore: the crafted potion combines the same two ingredient texts");
        Check(q.HandZone[0].Card[GameTag.MODULAR_ENTITY_PART_1] != 0 && q.HandZone[0].Card[GameTag.MODULAR_ENTITY_PART_2] != 0,
            "clone/restore: both ingredient parts are recorded");
        Check(HistorySame(g4), "VAC_523 pending history replay on snapshot restore");
    }
}
