using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// VAC_959 Griftah, Trusted Vendor and its seven real / seven phony amulets (partial proof file).
internal static partial class IslandTailProof
{
    // (real t-suffixed dbf, phony dbf, official English name). Matched by DBF so placeholder-prone ids are not
    // duplicated in test source; every row is asserted to be the ISLAND_VACATION printing registered by the batch.
    private static readonly (int Real, int Phony, string Name)[] GriftahAmuletRows =
    {
        (108978, 108974, "Amulet of Passions"),
        (109035, 109034, "Amulet of Tracking"),
        (109037, 109036, "Amulet of Critters"),
        (109039, 109038, "Amulet of Warding"),
        (109041, 109040, "Amulet of Energy"),
        (109043, 109042, "Amulet of Mobility"),
        (109045, 109044, "Amulet of Strides"),
    };

    private static Card GriftahAmulet(int dbf) => Cards.All.Single(c => c.AssetId == dbf && (int)c.Set == 1905);
    private static string GriftahAmuletId(int dbf) => GriftahAmulet(dbf).Id;
    private static int HandCost(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id).Cost;

    private static void RegisterGriftah()
    {
        Card griftah = Cards.All.Single(c => c.AssetId == 108967 && (int)c.Set == 1905);
        Check(griftah.Id == "VAC_959" && griftah.Name == "Griftah, Trusted Vendor" && griftah.Implemented &&
            EffectModules.ByDbfId.ContainsKey(108967), "VAC_959 Griftah registered at dbf 108967");
        Check(griftah.Type == CardType.MINION && griftah.Cost == 4 && griftah.ATK == 4 && griftah.Health == 5 &&
            griftah.Class == CardClass.NEUTRAL && griftah.Rarity == Rarity.LEGENDARY && griftah.Collectible && (int)griftah.Set == 1905,
            "VAC_959 printed 4-mana 4/5 Neutral Legendary row");
        Check(griftah[GameTag.BATTLECRY] == 1 && griftah[GameTag.DISCOVER] == 1 && griftah.ExcludeFromLegacyRandomPools &&
            WildCatalog.IsPrinting(griftah) && WildCatalog.IsConstructed("VAC_959") && Cards.IsFormatLegal(griftah, FormatType.FT_WILD) &&
            NotStandard(griftah), "VAC_959 Battlecry Discover body and Wild-only admission");

        foreach (var row in GriftahAmuletRows)
        {
            Card real = GriftahAmulet(row.Real);
            Card phony = GriftahAmulet(row.Phony);
            Check(real.Implemented && phony.Implemented && EffectModules.ByDbfId.ContainsKey(row.Real) && EffectModules.ByDbfId.ContainsKey(row.Phony),
                "amulets " + row.Real + "/" + row.Phony + " registered");
            Check(real.Name == row.Name && phony.Name == row.Name, "real and phony amulets share official name " + row.Name);
            foreach (var card in new[] { real, phony })
            {
                Check(card.Type == CardType.SPELL && card.Cost == 1 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.INVALID &&
                    !card.Collectible && (int)card.Set == 1905, "amulet " + card.AssetId + " is a 1-Cost Neutral token spell");
                Check(card.ExcludeFromLegacyRandomPools && NotStandard(card) && !WildCatalog.IsConstructed(card.Id),
                    "amulet " + card.AssetId + " token pool isolation");
            }
        }

        var actors = new (int Dbf, string Name)[]
        {
            (108977, "Powerful Passions"), (108979, "Phony Passions"), (115992, "Forgery"),
        };
        foreach (var row in actors)
        {
            Card actor = Cards.All.Single(c => c.AssetId == row.Dbf && (int)c.Set == 1905);
            Check(actor.Implemented && EffectModules.ByDbfId.ContainsKey(row.Dbf) && actor.Name == row.Name &&
                actor.Type == CardType.ENCHANTMENT && actor.Class == CardClass.NEUTRAL && !actor.Collectible && (int)actor.Set == 1905 &&
                actor.ExcludeFromLegacyRandomPools && NotStandard(actor) && !WildCatalog.IsConstructed(actor.Id),
                "amulet actor " + row.Dbf + " " + row.Name + " registered");
        }
        Check(GriftahAmulet(108978).Class == CardClass.NEUTRAL && GriftahAmulet(108974).Class == CardClass.NEUTRAL,
            "Passions amulets are Neutral token spells");
        Check(GriftahAmulet(109039).Text.Contains("Deal $6 damage.") && GriftahAmulet(109038).Text.Contains("To a minion") ||
            GriftahAmulet(109038).Text.Contains("only"), "Warding amulets keep the real any-target / phony minion-only split");
    }

    private static void Griftah()
    {
        RegisterGriftah();

        // Discover three of the seven real amulets; the chosen real amulet goes to the caster and the same-name
        // phony amulet goes to the opponent.
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_959");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.AssetId == 108967 && m.AttackDamage == 4 && m.Health == 5), "Griftah enters as a 4/5");
        var view = g.GetPendingDecisions().Single();
        Check(view.ControllerId == p.Id && p.Choice != null && p.Choice.HistoryDiscoverId != 0, "Griftah opens a semantic Discover");
        var offered = view.Options.Select(o => g.IdEntityDic[o.EntityId].Card).ToArray();
        Check(view.Options.Count == 3 && offered.Select(c => c.AssetId).Distinct().Count() == 3, "Discover offers three distinct amulets");
        Check(offered.All(c => GriftahAmuletRows.Any(row => row.Real == c.AssetId) && c.Type == CardType.SPELL && c.Cost == 1 && !c.Collectible),
            "every offer is one of the seven real amulets (never a phony one)");
        int chosenRealDbf = offered[0].AssetId;
        var chosenRow = GriftahAmuletRows.Single(row => row.Real == chosenRealDbf);
        Answer(g, 0);
        g.DeathProcessingAndAuraUpdate();
        Check(NoChoice(g), "Griftah's Discover resolved");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.AssetId == chosenRealDbf && p.HandZone[0].Cost == 1,
            "the chosen real amulet enters the caster's hand");
        Check(p.Opponent.HandZone.Count == 1 && p.Opponent.HandZone[0].Card.AssetId == chosenRow.Phony && p.Opponent.HandZone[0].Cost == 1,
            "the matching phony amulet enters the opponent's hand");
        Check(p.Opponent.HandZone[0].Card.Name == chosenRow.Name && p.HandZone[0].Card.Name == chosenRow.Name,
            "both players receive same-name versions (" + chosenRow.Name + ")");
        Check(p.BoardZone.Count(m => m.Card.AssetId == 108967) == 1, "Griftah itself stays on the board after resolving");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.DbfId == 108967), "history records Griftah as the played card");
        Check(HistorySame(g), "VAC_959 history replay on snapshot restore");

        // Clone / snapshot / history with Griftah's Discover pending (legacy continuation is registered).
        var g2 = NewGame(CardClass.MAGE, seed: 131);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "VAC_959");
        int clonedRealDbf = g2.IdEntityDic[g2.GetPendingDecisions().Single().Options[0].EntityId].Card.AssetId;
        int clonedPhonyDbf = GriftahAmuletRows.Single(row => row.Real == clonedRealDbf).Phony;
        BlackTempleProof.VerifyCloneAndSnapshot(g2, "VAC_959 pending amulet Discover", branch => Answer(branch, 0));
        Check(q.HandZone.Count == 1 && q.HandZone[0].Card.AssetId == clonedRealDbf && q.Opponent.HandZone.Count == 1 &&
            q.Opponent.HandZone[0].Card.AssetId == clonedPhonyDbf, "clone/restore: real amulet to caster, matching phony to opponent");
        Check(HistorySame(g2), "VAC_959 pending history replay on snapshot restore");

        // ---- Real Amulet of Passions (108978): steal until end of turn, with Charge, stats unchanged.
        var gp = NewGame(CardClass.MAGE);
        var pp = gp.Player1;
        var yeti = Core2026Proof.Summon(pp.Opponent, Yeti); // 4/5
        Core2026Proof.Play(gp, pp, GriftahAmuletId(108978), yeti);
        gp.DeathProcessingAndAuraUpdate();
        Check(yeti.Controller == pp && yeti.Zone == pp.BoardZone && pp.Opponent.BoardZone.Count == 0, "real Amulet of Passions steals the enemy minion");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "real Amulet of Passions leaves its Attack and Health intact");
        Check(yeti.AppliedEnchantments != null && yeti.AppliedEnchantments.Any(e => e.Card.AssetId == 108977) &&
            yeti.AppliedEnchantments.All(e => e.Card.AssetId != 108979), "the stolen minion carries Powerful Passions only");
        Check(gp.HistoryFacts.Query.Plays().Any(f => f.DbfId == 108978),
            "history records the real Amulet of Passions as the played card");
        Check(HistorySame(gp), "VAC_959t01t history replay");
        Core2026Proof.Attack(gp, yeti, pp.Opponent.Hero);
        Check(pp.Opponent.Hero.Damage == 4, "the stolen minion can attack this turn through Powerful Passions' Charge");
        BlackTempleProof.VerifyCloneAndSnapshot(gp, "VAC_959t01t stolen minion before turn end", branch =>
        {
            Core2026Proof.End(branch);
            branch.DeathProcessingAndAuraUpdate();
            Check(branch.CurrentPlayer == branch.Player2 && branch.Player2.BoardZone.Count == 1, "clone/restore: turn end returns the stolen minion");
        });
        gp.DeathProcessingAndAuraUpdate();
        Check(gp.CurrentPlayer == pp.Opponent, "fixture: turn passed to the opponent");
        Check(yeti.Controller == pp.Opponent && yeti.Zone == pp.Opponent.BoardZone && pp.BoardZone.Count == 0,
            "at end of turn the stolen minion returns to its owner");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "the returned Yeti keeps its 4/5 stats");
        Check(yeti.AppliedEnchantments == null || yeti.AppliedEnchantments.All(e => e.Card.AssetId != 108977),
            "Powerful Passions actor is removed when control returns");
        Check(HistorySame(gp), "VAC_959t01t history replay after turn end");

        // ---- Phony Amulet of Passions (108974): same steal, but Attack is 1 this turn and reverts on return.
        var gph = NewGame(CardClass.MAGE);
        var pph = gph.Player1;
        var yeti2 = Core2026Proof.Summon(pph.Opponent, Yeti); // 4/5
        Core2026Proof.Play(gph, pph, GriftahAmuletId(108974), yeti2);
        gph.DeathProcessingAndAuraUpdate();
        Check(yeti2.Controller == pph && yeti2.Zone == pph.BoardZone, "phony Amulet of Passions steals the enemy minion");
        Check(yeti2.AttackDamage == 1 && yeti2.Health == 5, "phony amulet sets the stolen Yeti's Attack to 1 this turn");
        Check(yeti2.AppliedEnchantments != null && yeti2.AppliedEnchantments.Any(e => e.Card.AssetId == 108977) &&
            yeti2.AppliedEnchantments.Any(e => e.Card.AssetId == 108979), "the phony-stolen minion carries Powerful Passions and Phony Passions");
        Check(gph.OneTurnEffects.Any(e => e.entityId == yeti2.Id), "Phony Passions registered a one-turn effect (count " + gph.OneTurnEffects.Count + ")");
        Core2026Proof.Attack(gph, yeti2, pph.Opponent.Hero);
        Check(pph.Opponent.Hero.Damage == 1, "the phony-stolen minion attacks for 1");
        Core2026Proof.End(gph);
        gph.DeathProcessingAndAuraUpdate();
        Check(yeti2.Controller == pph.Opponent && yeti2.Zone == pph.Opponent.BoardZone && pph.BoardZone.Count == 0,
            "the phony-stolen minion returns to its owner at end of turn");
        Check(gph.OneTurnEffects.Count == 0, "one-turn effects expired at turn end (remaining " + gph.OneTurnEffects.Count + ")");
        Check(yeti2.AttackDamage == 4 && yeti2.Health == 5, "Phony Passions' one-turn Attack set expires: the Yeti is back to 4/5 (got "
            + yeti2.AttackDamage + "/" + yeti2.Health + ", zone " + yeti2.Zone + ", controller " + yeti2.Controller.PlayerId + ")");
        Check(yeti2.AppliedEnchantments == null || yeti2.AppliedEnchantments.All(e => e.Card.AssetId != 108977 && e.Card.AssetId != 108979),
            "both Passions actors are gone after the turn");
        Check(HistorySame(gph), "VAC_959t01 history replay after turn end");

        // ---- Amulet of Tracking: real gives 3 random Legendary cards; phony turns all three into Commons.
        var gt = NewGame(CardClass.MAGE);
        var pt = gt.Player1;
        Core2026Proof.Play(gt, pt, GriftahAmuletId(109035));
        gt.DeathProcessingAndAuraUpdate();
        Check(pt.HandZone.Count == 3 && pt.HandZone.Select(c => c.Id).Distinct().Count() == 3, "real Amulet of Tracking adds three independent cards");
        Check(pt.HandZone.All(c => c.Card.Rarity == Rarity.LEGENDARY && c.Card.Collectible && c.Card.Implemented && WildCatalog.IsConstructed(c.Card.Id)),
            "all three cards are implemented collectible Wild-legal Legendary cards");
        Check(HistorySame(gt), "VAC_959t05t history replay");

        var gt2 = NewGame(CardClass.MAGE, seed: 139);
        var pt2 = gt2.Player1;
        Core2026Proof.Play(gt2, pt2, GriftahAmuletId(109034));
        gt2.DeathProcessingAndAuraUpdate();
        Check(pt2.HandZone.Count == 3 && pt2.HandZone.Select(c => c.Id).Distinct().Count() == 3, "phony Amulet of Tracking still gives three cards");
        Check(pt2.HandZone.All(c => c.Card.Rarity == Rarity.COMMON && c.Card.Collectible && c.Card.Implemented && WildCatalog.IsConstructed(c.Card.Id)),
            "the phony version delivers three random Common cards instead");
        Check(HistorySame(gt2), "VAC_959t05 history replay");

        // ---- Amulet of Critters: real summons a random 4-Cost minion with Taunt; phony adds Forgery (Can't attack).
        var gc = NewGame(CardClass.MAGE);
        var pc = gc.Player1;
        Core2026Proof.Play(gc, pc, GriftahAmuletId(109037));
        gc.DeathProcessingAndAuraUpdate();
        var critter = pc.BoardZone.SingleOrDefault(m => m.Card.Type == CardType.MINION);
        Check(critter != null && critter.Card.Cost == 4 && critter.Card.Collectible && critter.Card.Implemented && WildCatalog.IsConstructed(critter.Card.Id),
            "real Amulet of Critters summons one implemented collectible 4-Cost minion");
        Check(critter.HasTaunt && critter[GameTag.CANT_ATTACK] == 0, "the real summoned minion has Taunt and no Forgery");
        Check(HistorySame(gc), "VAC_959t06t history replay");

        var gc2 = NewGame(CardClass.MAGE, seed: 149);
        var pc2 = gc2.Player1;
        Core2026Proof.Play(gc2, pc2, GriftahAmuletId(109036));
        gc2.DeathProcessingAndAuraUpdate();
        var critter2 = pc2.BoardZone.SingleOrDefault(m => m.Card.Type == CardType.MINION);
        Check(critter2 != null && critter2.Card.Cost == 4 && critter2.Card.Collectible && critter2.Card.Implemented && critter2.HasTaunt,
            "phony Amulet of Critters also summons a 4-Cost minion with Taunt");
        Check(critter2[GameTag.CANT_ATTACK] == 1 && critter2.AppliedEnchantments != null &&
            critter2.AppliedEnchantments.Any(e => e.Card.AssetId == 115992), "the phony summoned minion carries VAC_959t06e Forgery and cannot attack");
        Check(HistorySame(gc2), "VAC_959t06 history replay");

        // ---- Amulet of Warding: real can hit any character for 6; phony can only target minions.
        var gw = NewGame(CardClass.MAGE);
        var pw = gw.Player1;
        Core2026Proof.Play(gw, pw, GriftahAmuletId(109039), pw.Opponent.Hero);
        Check(pw.Opponent.Hero.Damage == 6, "real Amulet of Warding deals 6 to the enemy hero");
        Check(HistorySame(gw), "VAC_959t07t history replay");

        var gw2 = NewGame(CardClass.MAGE);
        var pw2 = gw2.Player1;
        var targetYeti = Core2026Proof.Summon(pw2.Opponent, Yeti); // 4/5
        Core2026Proof.Play(gw2, pw2, GriftahAmuletId(109039), targetYeti);
        gw2.DeathProcessingAndAuraUpdate();
        Check(pw2.Opponent.BoardZone.Count == 0 && pw2.Opponent.Hero.Damage == 0, "real Amulet of Warding can also kill a 4/5 minion with 6 damage");

        var gw3 = NewGame(CardClass.MAGE);
        var pw3 = gw3.Player1;
        string phonyWardId = GriftahAmuletId(109038);
        Core2026Proof.Add(pw3, phonyWardId);
        var wardCard = pw3.HandZone.Single(c => c.Card.AssetId == 109038);
        var noTargetOptions = pw3.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == wardCard.Id).ToArray();
        Check(noTargetOptions.All(t => t.Target == null || t.Target.Id != pw3.Opponent.Hero.Id) &&
            noTargetOptions.All(t => t.Target == null || t.Target.Id != pw3.Hero.Id), "phony Amulet of Warding cannot target a hero");
        var targetYeti3 = Core2026Proof.Summon(pw3.Opponent, Yeti);
        Core2026Proof.PlayEntity(gw3, pw3, wardCard, targetYeti3);
        gw3.DeathProcessingAndAuraUpdate();
        Check(pw3.Opponent.BoardZone.Count == 0 && pw3.Opponent.Hero.Damage == 0 && pw3.Hero.Damage == 0,
            "phony Amulet of Warding deals 6 to the chosen minion only (Yeti dies, no hero damage)");
        Check(HistorySame(gw3), "VAC_959t07 history replay");

        // ---- Amulet of Energy: real heals 12; phony heals 12 then damages the hero for 6.
        var ge = NewGame(CardClass.MAGE);
        var pe = ge.Player1;
        pe.Hero.Damage = 20;
        Core2026Proof.Play(ge, pe, GriftahAmuletId(109041));
        Check(pe.Hero.Damage == 8 && pe.Hero.Health == 22, "real Amulet of Energy restores 12 Health to the hero (20 -> 8 damage)");
        Check(HistorySame(ge), "VAC_959t08t history replay");

        var ge2 = NewGame(CardClass.MAGE);
        var pe2 = ge2.Player1;
        pe2.Hero.Damage = 20;
        Core2026Proof.Play(ge2, pe2, GriftahAmuletId(109040));
        Check(pe2.Hero.Damage == 14 && pe2.Hero.Health == 16, "phony Amulet of Energy heals 12 then deals 6: 20 -> 8 -> 14 damage");
        Check(HistorySame(ge2), "VAC_959t08 history replay");

        // ---- Amulet of Mobility: real draws 3; phony draws 3 then discards two of the drawn cards.
        var gm = NewGame(CardClass.MAGE);
        var pm = gm.Player1;
        SetDeck(pm, Yeti, Croc, WarGolem, Wisp, ArcaneIntellect, Frostbolt); // top three: Frostbolt, Arcane Intellect, Wisp
        Core2026Proof.Play(gm, pm, GriftahAmuletId(109043));
        gm.DeathProcessingAndAuraUpdate();
        Check(pm.HandZone.Count == 3 && pm.DeckZone.Count == 3, "real Amulet of Mobility draws three cards");
        Check(pm.HandZone.Select(c => c.Card.Id).OrderBy(x => x).SequenceEqual(new[] { Frostbolt, ArcaneIntellect, Wisp }.OrderBy(x => x)),
            "the top three cards were drawn");
        Check(HistorySame(gm), "VAC_959t09t history replay");

        var gm2 = NewGame(CardClass.MAGE, seed: 151);
        var pm2 = gm2.Player1;
        SetDeck(pm2, Yeti, Croc, WarGolem, Wisp, ArcaneIntellect, Frostbolt);
        Core2026Proof.Play(gm2, pm2, GriftahAmuletId(109042));
        gm2.DeathProcessingAndAuraUpdate();
        var topThree = new[] { Wisp, ArcaneIntellect, Frostbolt };
        Check(pm2.HandZone.Count == 1 && pm2.DeckZone.Count == 3, "phony Amulet of Mobility draws three and discards two: one card stays in hand");
        Check(topThree.Contains(pm2.HandZone[0].Card.Id), "the remaining hand card is one of the three drawn");
        Check(pm2.GraveyardZone.Count(c => topThree.Contains(c.Card.Id)) == 2, "two of the three drawn cards were discarded into the graveyard");
        Check(pm2.GraveyardZone.Count(c => c.Card.AssetId == 109042) == 1 && pm2.GraveyardZone.Count(c => c.Card.AssetId == 109043) == 0,
            "the played phony amulet itself is in the graveyard");
        Check(HistorySame(gm2), "VAC_959t09 history replay");

        // ---- Amulet of Strides: real reduces all hand cards; phony skips spells.
        string[] strideHand = { Yeti, Croc, Wisp, "CS2_029" /* Fireball, 4 */, Frostbolt };
        var gs = NewGame(CardClass.MAGE);
        var ps = gs.Player1;
        foreach (string id in strideHand) Core2026Proof.Add(ps, id);
        Core2026Proof.Play(gs, ps, GriftahAmuletId(109045));
        gs.DeathProcessingAndAuraUpdate();
        Check(ps.HandZone.Count == 5, "the five other hand cards remain after playing the real amulet");
        Check(HandCost(ps, Yeti) == 3 && HandCost(ps, Croc) == 1 && HandCost(ps, Wisp) == 0 &&
            HandCost(ps, "CS2_029") == 3 && HandCost(ps, Frostbolt) == 1,
            "real Amulet of Strides reduces every card in hand by (1), spells included, clamped at 0");
        Check(HistorySame(gs), "VAC_959t10t history replay");

        var gs2 = NewGame(CardClass.MAGE);
        var ps2 = gs2.Player1;
        foreach (string id in strideHand) Core2026Proof.Add(ps2, id);
        Core2026Proof.Play(gs2, ps2, GriftahAmuletId(109044));
        gs2.DeathProcessingAndAuraUpdate();
        Check(ps2.HandZone.Count == 5, "the five other hand cards remain after playing the phony amulet");
        Check(HandCost(ps2, Yeti) == 3 && HandCost(ps2, Croc) == 1 && HandCost(ps2, Wisp) == 0,
            "phony Amulet of Strides reduces the non-spell cards in hand by (1)");
        Check(HandCost(ps2, "CS2_029") == 4 && HandCost(ps2, Frostbolt) == 2, "phony Amulet of Strides leaves spells at their printed Cost");
        Check(HistorySame(gs2), "VAC_959t10 history replay");
    }
}
