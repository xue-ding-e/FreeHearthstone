using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// TITANS (set 1858) last-gap batch: the five TITANS / Yogg-Saron mini-set cards left by the final batch.
    /// <list type="bullet">
    /// <item>混乱吞噬 (TTN_932, Chaotic Consumption) — 1-mana Warlock Epic spell: "Destroy a friendly minion to destroy
    /// an enemy minion." Both targets are chosen by the player: the friendly minion is the play target selected when
    /// the spell is dragged, then, after it has been destroyed and its Deathrattles/triggers have settled, the enemy
    /// minion is chosen through the shared TARGET-choice step (the Flame Shock BE_302 / Misfire WW_348 selector).
    /// Both a targetable friendly minion and a targetable enemy minion are required to play; Elusive/Dormant/
    /// Untouchable/Stealth/Immune minions are never offered; the enemy target is chosen among the enemies still alive
    /// and targetable when the friendly minion's death has settled. The spell is playable only when such an enemy
    /// exists. Each destroy goes through DestroyTask with the spell as the destroying source and settles deaths
    /// before the next step. TTN_932e "Shattered" (Increased stats.) is the printed script-tag stat actor.</item>
    /// <item>观察者奥尔加隆 (TTN_717, Algalon the Observer) — 4-mana Neutral Legendary 4/4: "Battlecry: Replace
    /// your hero power with Algalon's Vision." Algalon's Vision (TTN_717t, 1-mana Neutral hero power) looks at the top
    /// card of the opponent's deck and lets the controller choose "Keep on Top!" (TTN_717t2) or "Put on Bottom!"
    /// (TTN_717t3): Keep leaves the top card in place; Put on Bottom moves the looked-at physical card to the bottom
    /// of the opponent's deck (DeckZone index 0). The choice is the shared suspendable DiscoverThenContinueTask
    /// recipe (same shape as Sphere of Sapience's "A New Fate"), so it is clone/snapshot safe. The legacy choice
    /// token TTN_717t1 "A New Reality" (the pre-27.2 wording of Put on Bottom!) is registered as an inert
    /// noncollectible definition. The hero power works for every class, replaces the current power (the old one is
    /// set aside), costs 1 Mana and follows the standard once-per-turn/exhaust/refresh rules; a repeated Battlecry
    /// simply installs a fresh copy of the same power.</item>
    /// <item>电流导联 (YOG_522, Conductivity) — 2-mana Shaman Rare Nature spell: "The next spell you cast this turn also
    /// targets adjacent minions." Resolving it attaches the official YOG_522e "Conductive" actor to the controller for
    /// the rest of the turn (expired at turn end by the engine's one-turn effect list). The next spell the controller
    /// plays from hand that turn consumes the actor; when its post-redirection target is a living minion, its adjacent
    /// minions are snapshotted (left then right, skipping Untouchable) and a copy of the spell is cast on each
    /// neighbour that is still alive and a legal target after the original resolved (Elusive/Stealth/Immune or
    /// spell-requirement failures are skipped). These automatic extra casts do not count as further spells cast and
    /// do not re-consume the actor. See Actions/ConductivityRules.cs.</item>
    /// </list>
    /// Registered by <see cref="WildModules"/> as Wild effect modules and kept out of the frozen legacy random pools.
    /// Runtime proofs: tests/engine-proof/TitansLastProof.cs.
    /// </summary>
    internal static class WildTitansLastBatch
    {
        internal const int Titans = 1858;

        internal const string ChaoticConsumptionId = "TTN_932";
        internal const string AlgalonId = "TTN_717";
        internal const string AlgalonVisionId = "TTN_717t";
        internal const string KeepOnTopId = "TTN_717t2";
        internal const string PutOnBottomId = "TTN_717t3";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            WildTitansForge.Apply(register);
            WildTitansAnomalies.Apply(register);

            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            void Require(Card card, string name, CardType type, CardClass cls, Rarity rarity, int cost,
                int attack, int health, bool collectible = true)
            {
                if (card == null || card.AssetId <= 0 || card.Name != name || card.Type != type || card.Class != cls
                    || card.Rarity != rarity || card.Cost != cost || card.ATK != attack || card.Health != health
                    || card.Collectible != collectible || (int)card.Set != Titans)
                    throw new InvalidOperationException("Unexpected printed card: " + (card?.Id ?? "<null>") + " got "
                        + card?.AssetId + "/" + card?.Name + "/" + card?.Type + "/" + card?.Class + "/" + card?.Rarity
                        + "/" + card?.Cost + "/" + card?.ATK + "/" + card?.Health + "/" + card?.Collectible + "/" + (int?)card?.Set
                        + " expected " + name + "/" + type + "/" + cls + "/" + rarity + "/" + cost + "/" + attack
                        + "/" + health + "/" + collectible + "/" + Titans);
            }

            // ================================================================ TTN_932 混乱吞噬 (Chaotic Consumption)

            // [TTN_932] 混乱吞噬 (Chaotic Consumption) — dbf 98030, 1-mana Warlock Epic spell.
            // Official 37.2 zhCN text: 消灭一个友方随从以消灭一个敌方随从。 (Overlay English: "Destroy a friendly minion to
            // destroy an enemy minion.")
            // The friendly minion is the play target (destroyed first); after the death settles the enemy minion is
            // chosen. Both targets are required: REQ_TARGET_TO_PLAY + minion + friendly plus the custom availability
            // predicate below (at least one enemy minion targetable by a spell) keeps the spell unplayable when the
            // friendly or the enemy side has no legal target. Any friendly minion deathrattle that removes every
            // enemy target fizzles the second destroy (the selector returns COMPLETE on an empty offer).
            Add(98030, ChaoticConsumptionId, card =>
            {
                Require(card, "Chaotic Consumption", CardType.SPELL, CardClass.WARLOCK, Rarity.EPIC, 1, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.DISCOVER] != 0
                    || card.Text != "Destroy a friendly minion to destroy an enemy minion.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_932 got " + card?[GameTag.SPELL_SCHOOL]
                        + "/" + card?[GameTag.DISCOVER] + "/" + card?.Text);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                // The second target is not expressed by the play requirements: require a targetable enemy minion too.
                card.PlayAvailabilityPredicate = (c, _) => HasTargetableEnemyMinion(c);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/TTN_932/v1",
                        // Friendly target: auto-accepts the play target (the minion the spell was dragged onto);
                        // otherwise opens the same TARGET choice among the friendly minions on the board.
                        new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.PlayTargetOrBoard,
                            SelectorSide.Friendly, cardType: CardType.MINION)),
                        DestroyChosen,
                        // Enemy target: after the friendly minion's death settled, any enemy minion still alive and
                        // targetable by this spell (Elusive/Stealth/Immune/Untouchable/Dormant excluded).
                        new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board,
                            SelectorSide.Enemy, cardType: CardType.MINION)),
                        DestroyChosen),
                };
            });

            // [TTN_932e] 破碎 (Shattered) — dbf 98031, Neutral noncollectible enchantment: "Increased stats."
            Add(98031, "TTN_932e", card =>
            {
                if (card == null || card.AssetId <= 0 || card.Type != CardType.ENCHANTMENT || card.Collectible
                    || (int)card.Set != Titans || card.Class != CardClass.NEUTRAL || card.Name != "Shattered"
                    || card.Text != "Increased stats.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_932e got " + card?.Name + "/"
                        + card?.Class + "/" + card?.Type + "/'" + card?.Text + "'");
                card.Power = new Power { Enchant = SabberStoneCore.Enchants.Enchants.AddAttackHealthScriptTag };
            });

            // ================================================================ TTN_717 观察者奥尔加隆 (Algalon the Observer)

            // [TTN_717] 观察者奥尔加隆 (Algalon the Observer) — dbf 97617, 4-mana Neutral Legendary 4/4.
            // Official 37.2 zhCN text: 战吼：将你的英雄技能替换为奥尔加隆的预见。
            Add(97617, AlgalonId, card =>
            {
                Require(card, "Algalon the Observer", CardType.MINION, CardClass.NEUTRAL, Rarity.LEGENDARY, 4, 4, 4);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.ELITE] != 1 || card[GameTag.TRIGGER_VISUAL] != 0
                    || card.Text != "<b>Battlecry:</b> Replace\nyour Hero Power with\nAlgalon's Vision.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_717 got " + card?.Text);
                card.Power = new Power { PowerTask = new ReplaceHeroPower(Cards.FromId(AlgalonVisionId)) };
            });

            // [TTN_717t] 奥尔加隆的预见 (Algalon's Vision) — dbf 100045, 1-mana Neutral hero power.
            // Official 37.2 zhCN text: 检视你对手牌库顶的牌，你可以将它置于其牌库底。
            // A hero power has no target: activating it looks at the opponent's top card and offers the two printed
            // choice cards. Keep on Top! leaves the card where it is; Put on Bottom! moves the looked-at physical card
            // to the bottom of the opponent's deck (index 0). The recipe key matches Sphere of Sapience's registered
            // suspendable choice pipeline (private offer entities are moved to the graveyard when answered).
            Add(100045, AlgalonVisionId, card =>
            {
                Require(card, "Algalon's Vision", CardType.HERO_POWER, CardClass.NEUTRAL, Rarity.INVALID, 1, 0, 0, false);
                if (card.Text != "Look at the top card of\nyour opponent's deck.\nYou may put it on the bottom of their deck.")
                    throw new InvalidOperationException("Unexpected printed hero power: TTN_717t got " + card.Text);
                card.Power = new Power { PowerTask = AlgalonRecipe };
            });

            // [TTN_717t2] 留在顶上！(Keep on Top!) — dbf 105643, 0-mana Neutral noncollectible choice spell.
            // Official 37.2 zhCN text: 把<b>{0}</b>留在对手的牌库顶。
            Add(105643, KeepOnTopId, card =>
            {
                Require(card, "Keep on Top!", CardType.SPELL, CardClass.NEUTRAL, Rarity.INVALID, 0, 0, 0, false);
                if (card.Text != "Keep <b>{0}</b> on the top of the opponent's deck.")
                    throw new InvalidOperationException("Unexpected printed choice card: TTN_717t2 got " + card.Text);
                card.Power = new Power();
            });

            // [TTN_717t3] 放到底下！(Put on Bottom!) — dbf 105644, 0-mana Neutral noncollectible choice spell.
            // Official 37.2 zhCN text: 将<b>{0}</b>置于对手的牌库底。
            Add(105644, PutOnBottomId, card =>
            {
                Require(card, "Put on Bottom!", CardType.SPELL, CardClass.NEUTRAL, Rarity.INVALID, 0, 0, 0, false);
                if (card.Text != "Put <b>{0}</b> on the bottom of the opponent's deck.")
                    throw new InvalidOperationException("Unexpected printed choice card: TTN_717t3 got " + card.Text);
                card.Power = new Power();
            });

            // [TTN_717t1] 新的命运 (A New Reality) — dbf 100046, 0-mana Neutral noncollectible legacy choice spell.
            // Official 37.2 zhCN text: 将{0}置于对手的牌库底。 This was the pre-27.2.0 "Move to Bottom!" choice text; the
            // current hero power offers only Keep on Top! (TTN_717t2) and Put on Bottom! (TTN_717t3). Registered as an
            // inert definition so the full printed family is present; nothing generates or offers it.
            Add(100046, "TTN_717t1", card =>
            {
                Require(card, "A New Reality", CardType.SPELL, CardClass.NEUTRAL, Rarity.INVALID, 0, 0, 0, false);
                if (card.Text != "Put {0} on the bottom of the opponent's deck.")
                    throw new InvalidOperationException("Unexpected printed legacy choice card: TTN_717t1 got " + card.Text);
                card.Power = new Power();
            });

            // ================================================================ YOG_522 电流导联 (Conductivity)

            // [YOG_522] 电流导联 (Conductivity) — dbf 101097, 2-mana Shaman Rare Nature spell.
            // Official 37.2 zhCN text: 在本回合中，你的下一个法术还会以相邻的随从为目标。
            // Overlay English: "The next spell you cast\nthis turn also targets\nadjacent minions."
            // Resolving it attaches the official YOG_522e "Conductive" actor to the controller for the rest of the
            // turn; the next spell played from hand that turn consumes the actor and is also cast on the adjacent
            // minions of its minion target (ConductivityRules; see Actions/ConductivityRules.cs).
            Add(101097, "YOG_522", card =>
            {
                Require(card, "Conductivity", CardType.SPELL, CardClass.SHAMAN, Rarity.RARE, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 4 || card[GameTag.DISCOVER] != 0
                    || card.Text != "The next spell you cast\nthis turn also targets\nadjacent minions.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_522 got " + card?[GameTag.SPELL_SCHOOL]
                        + "/" + card?[GameTag.DISCOVER] + "/" + card?.Text);
                card.Power = new Power { PowerTask = new CustomTask(ConductivityCast) };
            });

            // [YOG_522e] 导联 (Conductive) — dbf 101098, Shaman noncollectible enchantment: "Your next spell casts on
            // adjacent minions." (zhCN: 你的下一个法术还会对相邻的随从施放。) Its behaviour is implemented by the shared
            // ConductivityRules actor lifecycle (stamped with the cast turn and expired at the end of that turn).
            Add(101098, "YOG_522e", card =>
            {
                Require(card, "Conductive", CardType.ENCHANTMENT, CardClass.SHAMAN, Rarity.INVALID, 0, 0, 0, false);
                if (card.Text != "Your next spell casts on adjacent minions." || card[GameTag.TRIGGER_VISUAL] != 1)
                    throw new InvalidOperationException("Unexpected printed enchantment: YOG_522e got " + card?.Text);
                card.Power = new Power();
            });
        }

        // ---------------------------------------------------------------- TTN_932 helpers

        // At least one enemy minion that this spell can target: alive, on the opponent's board, not Dormant or
        // Untouchable, and not protected from spells (Elusive / "Can't be targeted by opponents" / Stealth / Immune).
        private static bool HasTargetableEnemyMinion(Controller c)
        {
            if (c?.Opponent?.BoardZone == null) return false;
            // BoardZone.Interactable already skips Untouchable permanents and Dormant sleepers.
            foreach (var minion in c.Opponent.BoardZone.Interactable)
            {
                if (minion.Zone != c.Opponent.BoardZone || minion.IsDead || minion.ToBeDestroyed) continue;
                if (minion.CantBeTargetedBySpells || minion.CantBeTargetedByOpponents
                    || minion.HasStealth || minion.IsImmune) continue;
                return true;
            }
            return false;
        }

        // Destroy the entity the preceding selector chose (the play target for the first step, the answered TARGET
        // choice for the second step), attributed to the spell, then settle deaths/triggers before the next step.
        private static readonly ISimpleTask DestroyChosen = new CustomTask((g, c, s, t, stack) =>
        {
            int id = g.Resolution.CurrentEffect?.LastSelectionEntityId ?? 0;
            if (id == 0 || !g.IdEntityDic.TryGetValue(id, out var entity) || !(entity is Minion chosen))
            {
                g.ProcessTasks();
                return;
            }
            // The chosen entity must still be a living minion on its controller's board; a stale selection fizzles.
            if (chosen.IsDead || chosen.ToBeDestroyed || chosen.Zone != chosen.Controller.BoardZone)
            {
                g.ProcessTasks();
                return;
            }
            new DestroyTask(EntityType.TARGET, forcedDeathPhase: true).Process(g, c, s, chosen, stack);
        });

        // ---------------------------------------------------------------- TTN_717 Algalon's Vision

        // The hero power's suspendable choice: offer the two printed choice cards (Keep on Top! / Put on Bottom!) and
        // remember which physical card was looked at in the recipe stack (stack.Number). Empty opponent deck -> no
        // offer and no choice; the recipe simply finishes. This is the Sphere of Sapience (SCH_259) recipe shape.
        private static readonly SuspendableTask AlgalonRecipe = StateTaskList.Suspendable("wild/TTN_717t/v1",
            new DiscoverThenContinueTask(AlgalonOffers),
            new CustomTask(AlgalonResolve));

        private static Card[] AlgalonOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var top = c.Opponent?.DeckZone?.TopCard;
            stack.Number = top?.Id ?? 0;
            if (top == null) return Array.Empty<Card>();
            return new[] { Cards.FromId(KeepOnTopId), Cards.FromId(PutOnBottomId) };
        }

        private static void AlgalonResolve(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            // Both private offer entities are bookkeeping and go to the graveyard once the choice is answered.
            foreach (var option in c.SetasideZone.GetAll().Where(o => o[GameTag.CREATOR] == (s?.Id ?? 0)
                && o[Generic.PrivateDecisionOfferTag] == c.PlayerId).ToArray())
                c.GraveyardZone.Add(c.SetasideZone.Remove(option));
            var picked = stack?.Playables?.LastOrDefault();
            // Keep on Top!: the looked-at card simply stays on top of the opponent's deck.
            if (picked == null || !picked.Card.IsSameCardAs(Cards.FromId(PutOnBottomId))) return;
            // Put on Bottom!: move the looked-at physical card to the bottom of the opponent's deck. If another
            // effect already moved/drew it while the choice was open, there is nothing to bottom (the card behind it
            // is not touched).
            Controller opponent = c.Opponent;
            if (opponent?.DeckZone == null || opponent.DeckZone.IsEmpty) return;
            if (stack.Number == 0 || !g.IdEntityDic.TryGetValue(stack.Number, out var offered)) return;
            if (offered.Zone != opponent.DeckZone) return;
            opponent.DeckZone.Remove(offered);
            opponent.DeckZone.Add(offered, 0);
        }

        // ---------------------------------------------------------------- YOG_522 Conductivity

        private static void ConductivityCast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            ConductivityRules.Arm(g, c, s as IPlayable);
        }
    }
}
