using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Miracle-Druid sample-deck batch: 水栖形态 (TSC_654, Aquatic Form), 月光射线 (TID_001, Moonbeam),
    /// 占领冷齿矿洞 (AV_295, Capture Coldtooth Mine; options AV_295a 更多资源 / AV_295b 更多补给) and
    /// 顺水漂流 (VAC_428, Go with the Flow; enchantment VAC_428e).
    /// Each registration pins the official 37.2.0.258741 definition before attaching its script.
    /// </summary>
    internal static class WildDruidDrawBatch
    {
        internal const int AquaticFormDbf = 73774;
        internal const string AquaticFormId = "TSC_654";
        internal const int MoonbeamDbf = 76117;
        internal const string MoonbeamId = "TID_001";
        internal const int CaptureColdtoothMineDbf = 70320;
        internal const string CaptureColdtoothMineId = "AV_295";
        internal const int MoreResourcesDbf = 70321;
        internal const string MoreResourcesId = "AV_295a";
        internal const int MoreSuppliesDbf = 70322;
        internal const string MoreSuppliesId = "AV_295b";
        internal const int GoWithTheFlowDbf = 107776;
        internal const string GoWithTheFlowId = "VAC_428";
        internal const int GoWithTheFlowEnchantDbf = 116919;
        internal const string GoWithTheFlowEnchantId = "VAC_428e";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    configure(card);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                });
            }

            // [TSC_654] 水栖形态 — 0-mana Druid Rare spell, The Sunken City (1658).
            // Dredge. If you have enough Mana this turn to play the chosen card, draw it.
            // The Dredge recipe leaves the chosen offer proxy in stack.Playables; the tail checks the chosen
            // physical card after it has been put on top, so the normal draw path (hand limit/burn, draw
            // triggers, "when drawn") applies only when the card is affordable with the remaining Mana.
            Add(AquaticFormDbf, AquaticFormId, card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 0 || card.Class != CardClass.DRUID ||
                    card.Rarity != Rarity.RARE || (int)card.Set != 1658 || !card.Collectible ||
                    card.Name != "Aquatic Form" ||
                    card.Text != "<b>Dredge</b>. If you have the Mana to play the card this turn, draw it." ||
                    card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.MULTIPLE_CLASSES] != 0 ||
                    card[(GameTag)2332] != 1)
                    throw new InvalidOperationException("Unexpected printed spell: " + AquaticFormId);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/73774/dredge-draw/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(DrawDredgedIfAffordable))
                };
            });

            // [TID_001] 月光射线 (Moonbeam) — 1-mana Druid Common Arcane spell, The Sunken City (1658).
            // Deal $1 damage to an enemy twice.
            Add(MoonbeamDbf, MoonbeamId, card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 1 || card.Class != CardClass.DRUID ||
                    card.Rarity != Rarity.COMMON || (int)card.Set != 1658 || !card.Collectible ||
                    card.Name != "Moonbeam" || card.Text != "Deal $1 damage to an enemy, twice." ||
                    card[GameTag.SPELL_SCHOOL] != 1 || card[GameTag.MULTIPLE_CLASSES] != 0)
                    throw new InvalidOperationException("Unexpected printed spell: " + MoonbeamId);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Moonbeam) };
            });

            // [AV_295] 占领冷齿矿洞 — 2-mana Druid Epic spell, Fractured in Alterac Valley (1626), Choose One.
            // Choose One: Draw your lowest Cost card; or Draw your highest Cost card.
            // The two option cards carry the branches; ChooseOneOptions.Resolve already maps AV_295 to
            // AV_295a / AV_295b by the default <id>a / <id>b rule.
            Add(CaptureColdtoothMineDbf, CaptureColdtoothMineId, card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 2 || card.Class != CardClass.DRUID ||
                    card.Rarity != Rarity.EPIC || (int)card.Set != 1626 || !card.Collectible ||
                    card.Name != "Capture Coldtooth Mine" ||
                    card.Text != "<b>Choose One -</b> Draw your lowest Cost card;\nor Draw your highest\nCost card." ||
                    !card.ChooseOne || card[GameTag.CHOOSE_ONE] != 1 || card[GameTag.SPELL_SCHOOL] != 0 ||
                    card[GameTag.MULTIPLE_CLASSES] != 0)
                    throw new InvalidOperationException("Unexpected printed spell: " + CaptureColdtoothMineId);
            });

            // [AV_295a] 更多资源 (More Resources) — 2-mana Druid spell option: Draw your lowest Cost card.
            Add(MoreResourcesDbf, MoreResourcesId, card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 2 || card.Class != CardClass.DRUID ||
                    (int)card.Set != 1626 || card.Collectible ||
                    card.Name != "More Resources" || card.Text != "Draw your lowest Cost card.")
                    throw new InvalidOperationException("Unexpected printed spell: " + MoreResourcesId);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => DrawExtremeCost(g, c, highest: false)) };
            });

            // [AV_295b] 更多补给 (More Supplies) — 2-mana Druid spell option: Draw your highest Cost card.
            Add(MoreSuppliesDbf, MoreSuppliesId, card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 2 || card.Class != CardClass.DRUID ||
                    (int)card.Set != 1626 || card.Collectible ||
                    card.Name != "More Supplies" || card.Text != "Draw your highest Cost card.")
                    throw new InvalidOperationException("Unexpected printed spell: " + MoreSuppliesId);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => DrawExtremeCost(g, c, highest: true)) };
            });

            // [VAC_428] 顺水漂流 — 1-mana Mage Epic spell, Perils in Paradise / Island Vacation (1905).
            // Choose a minion. If it's an enemy, Freeze it. If it's friendly, give it Spell Damage +1.
            Add(GoWithTheFlowDbf, GoWithTheFlowId, card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 1 || card.Class != CardClass.MAGE ||
                    card.Rarity != Rarity.EPIC || (int)card.Set != 1905 || !card.Collectible ||
                    card.Name != "Go with the Flow" ||
                    card.Text != "Choose a minion.\nIf it's an enemy, <b>Freeze</b> it. If it's friendly, give it <b>Spell Damage +1</b>." ||
                    card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.MULTIPLE_CLASSES] != 0)
                    throw new InvalidOperationException("Unexpected printed spell: " + GoWithTheFlowId);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(GoWithTheFlow) };
            });

            // [VAC_428e] 顺水漂流 — the official spell-damage enchantment (DBF 116919): Spell Damage +1.
            Add(GoWithTheFlowEnchantDbf, GoWithTheFlowEnchantId, card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Class != CardClass.NEUTRAL ||
                    (int)card.Set != 1905 || card.Collectible || card.AssetId != GoWithTheFlowEnchantDbf ||
                    card.Name != "Going with the Flow" || card.Text != "<b>Spell Damage +1</b>")
                    throw new InvalidOperationException("Unexpected printed enchantment: " + GoWithTheFlowEnchantId);
                card.Power = new Power
                {
                    Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1))
                };
            });
        }

        // Runs after DredgeRules.PutOnTop: stack.Playables holds the chosen offer proxy, whose BoundEntity is the
        // physical bottom-deck card that was just put on top. An empty deck offers nothing and draws nothing (no
        // fatigue: there is no chosen card). The card is drawn only when its current Cost fits the Mana left this
        // turn; otherwise it stays on top of the deck.
        private static void DrawDredgedIfAffordable(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            var offer = stack?.Playables?.LastOrDefault();
            if (offer == null) return;
            if (!game.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var chosen)) return;
            if (chosen.Zone != c.DeckZone) return;
            int cost = Math.Max(0, chosen.Cost);
            if (cost > Math.Max(0, c.RemainingMana)) return;
            // Dredge put the physical card on top; draw that exact card through the normal draw path so hand
            // overflow burns it and draw triggers / "when drawn" effects behave as any other draw.
            Generic.Draw(c, chosen);
        }

        // Two separate spell-damage-scaled 1-damage hits at the same enemy. If the first hit kills the victim or
        // removes it from play, the second hit has no valid target and resolves as a no-op; deaths and
        // Deathrattles otherwise wait for the spell's normal completion (the Renewing Flames / multi-hit shape).
        private static void Moonbeam(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is not ICharacter victim) return;
            for (int hit = 0; hit < 2; hit++)
            {
                if (game.State != State.RUNNING) break;
                if (hit > 0 && (victim.IsDead || !(victim is Hero || victim.Zone == victim.Controller.BoardZone))) break;
                new DamageTask(1, EntityType.TARGET, spellDmg: true).Process(game, c, source, target, stack);
            }
        }

        // Draws one card of the deck's lowest (or highest) current Cost. All cards in the deck are eligible:
        // minions, spells, weapons and locations alike. Ties are broken uniformly with the game RNG. A deck with
        // no eligible card (an empty deck) is a failed tutor selection: nothing is drawn and no fatigue is taken,
        // matching the engine's other "draw your lowest/highest Cost [type] card" cards (Taelan Fordring,
        // Chronogor, Tending Dragonkin) and Hearthstone's specific-card draw rule.
        private static void DrawExtremeCost(Game game, Controller c, bool highest)
        {
            if (c.DeckZone.IsEmpty) return;
            var deck = c.DeckZone.ToArray();
            int extreme = highest ? deck.Max(p => p.Cost) : deck.Min(p => p.Cost);
            var ties = deck.Where(p => p.Cost == extreme).ToArray();
            IPlayable chosen;
            if (ties.Length == 1)
                chosen = ties[0];
            else
            {
                chosen = ties[game.Random.Next(ties.Length)];
                game.OnRandomHappened(true);
            }
            // Generic.Draw(controller, selected) removes the chosen physical entity from the deck and completes
            // the ordinary draw: hand limit overdraw burns the card, draw triggers and draw-replacement hooks fire.
            Generic.Draw(c, chosen);
        }

        // Enemy minion: Freeze it through the shared freeze task (handles CannotBeFrozen and the freeze event).
        // Friendly minion: attach the official VAC_428e Spell Damage +1 enchantment. Anything that is no longer a
        // minion in play (an invalid replay target) is left alone.
        private static void GoWithTheFlow(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is not Minion minion || minion.Zone != minion.Controller.BoardZone) return;
            if (minion.Controller != c)
                ComplexTask.Freeze(EntityType.TARGET).Process(game, c, source, target, stack);
            else
                new AddEnchantmentTask(GoWithTheFlowEnchantId, EntityType.TARGET).Process(game, c, source, target, stack);
        }
    }
}
