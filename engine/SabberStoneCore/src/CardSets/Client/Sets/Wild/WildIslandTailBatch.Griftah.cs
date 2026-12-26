using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    // VAC_959 Griftah, Trusted Vendor (诚信商家格里伏塔) and its seven real + seven phony amulets.
    internal static partial class WildIslandTailBatch
    {
        // Real amulets are the t-suffixed printings (dbf 108978, 109035, 109037, 109039, 109041, 109043, 109045);
        // the opponent receives the same-name phony counterpart (dbf 108974, 109034, 109036, 109038, 109040,
        // 109042, 109044). The official client data names the t-suffixed cards as the Amulets and the others as the
        // Phony amulets.
        private static readonly (string Real, string Phony)[] GriftahAmulets =
        {
            ("VAC_959t01t", "VAC_959t01"),
            ("VAC_959t05t", "VAC_959t05"),
            ("VAC_959t06t", "VAC_959t06"),
            ("VAC_959t07t", "VAC_959t07"),
            ("VAC_959t08t", "VAC_959t08"),
            ("VAC_959t09t", "VAC_959t09"),
            ("VAC_959t10t", "VAC_959t10"),
        };

        // Griftah's Discover uses the legacy choice engine with a static definition continuation so a pending
        // Discover survives CloneExact / SaveSnapshot / LoadSnapshot (visited by WildModules.RegisterContinuations).
        internal static readonly CustomTask GriftahContinuation = new CustomTask(GriftahChosen);

        internal static void RegisterContinuations(Action<object, string> visit)
        {
            visit(GriftahContinuation, "island-tail/VAC_959/griftah-discover/v1");
            visit(MixologistFirstContinuation, "island-tail/VAC_523/first-ingredient/v1");
            visit(MixologistSecondContinuation, "island-tail/VAC_523/second-ingredient/v1");
            visit(MixologistPotionTask, "island-tail/VAC_523/cast-potion/v1");
        }

        private static void ApplyGriftah(Action<int, string, Action<Card>> Add)
        {
            // [VAC_959] Griftah, Trusted Vendor 鈥?4-mana 4/5 Neutral Legendary:
            // Battlecry: Discover an amazing Amulet to give to both players. (The enemy's is a phony version!)
            // A real Discover over the seven real amulets. The chosen real amulet enters the caster's hand and the
            // same-name phony amulet enters the opponent's hand.
            Add(108967, "VAC_959", card =>
            {
                Require(card, "VAC_959", CardType.MINION, 4, 4, 5, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.DISCOVER] == 1, "VAC_959", "Discover Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Griftah) };
            });

            // ---- Real amulets (t-suffixed printings): 1-mana Neutral Elite token spells.
            // [VAC_959t01t] Amulet of Passions 迷情护符: Take control of an enemy minion until the end of your turn.
            Add(108978, "VAC_959t01t", card =>
            {
                RequireAmulet(card, "VAC_959t01t", 108978, "Amulet of Passions");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfPassionsReal) };
            });
            // [VAC_959t05t] Amulet of Tracking 追踪护符: Get 3 random Legendary cards.
            Add(109035, "VAC_959t05t", card =>
            {
                RequireAmulet(card, "VAC_959t05t", 109035, "Amulet of Tracking");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfTrackingReal) };
            });
            // [VAC_959t06t] Amulet of Critters 生灵护符: Summon a random 4-Cost minion and give it Taunt.
            Add(109037, "VAC_959t06t", card =>
            {
                RequireAmulet(card, "VAC_959t06t", 109037, "Amulet of Critters");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfCrittersReal) };
            });
            // [VAC_959t07t] Amulet of Warding 守卫护符: Deal 6 damage.
            Add(109039, "VAC_959t07t", card =>
            {
                RequireAmulet(card, "VAC_959t07t", 109039, "Amulet of Warding");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfWardingReal) };
            });
            // [VAC_959t08t] Amulet of Energy 能量护符: Restore 12 Health to your hero.
            Add(109041, "VAC_959t08t", card =>
            {
                RequireAmulet(card, "VAC_959t08t", 109041, "Amulet of Energy");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfEnergyReal) };
            });
            // [VAC_959t09t] Amulet of Mobility 灵动护符: Draw 3 cards.
            Add(109043, "VAC_959t09t", card =>
            {
                RequireAmulet(card, "VAC_959t09t", 109043, "Amulet of Mobility");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfMobilityReal) };
            });
            // [VAC_959t10t] Amulet of Strides 挺进护符: Reduce the Cost of all cards in your hand by (1).
            Add(109045, "VAC_959t10t", card =>
            {
                RequireAmulet(card, "VAC_959t10t", 109045, "Amulet of Strides");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfStridesReal) };
            });

            // ---- Phony amulets handed to the opponent: the same 1-mana Neutral Elite token row.
            // [VAC_959t01] Amulet of Passions (phony): take control until end of turn; it has 1 Attack this turn.
            Add(108974, "VAC_959t01", card =>
            {
                RequireAmulet(card, "VAC_959t01", 108974, "Amulet of Passions");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfPassionsPhony) };
            });
            // [VAC_959t05] Amulet of Tracking (phony): Get 3 random Legendary cards. Then transform them into Commons!
            Add(109034, "VAC_959t05", card =>
            {
                RequireAmulet(card, "VAC_959t05", 109034, "Amulet of Tracking");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfTrackingPhony) };
            });
            // [VAC_959t06] Amulet of Critters (phony): Summon a random 4-Cost minion and give it Taunt. It can't attack!
            Add(109036, "VAC_959t06", card =>
            {
                RequireAmulet(card, "VAC_959t06", 109036, "Amulet of Critters");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfCrittersPhony) };
            });
            // [VAC_959t07] Amulet of Warding (phony): Deal 6 damage. (To a minion only!)
            Add(109038, "VAC_959t07", card =>
            {
                RequireAmulet(card, "VAC_959t07", 109038, "Amulet of Warding");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfWardingReal) };
            });
            // [VAC_959t08] Amulet of Energy (phony): Restore 12 Health to your hero. Then take 6 damage!
            Add(109040, "VAC_959t08", card =>
            {
                RequireAmulet(card, "VAC_959t08", 109040, "Amulet of Energy");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfEnergyPhony) };
            });
            // [VAC_959t09] Amulet of Mobility (phony): Draw 3 cards. Discard 2 of them!
            Add(109042, "VAC_959t09", card =>
            {
                RequireAmulet(card, "VAC_959t09", 109042, "Amulet of Mobility");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfMobilityPhony) };
            });
            // [VAC_959t10] Amulet of Strides (phony): Reduce the Cost of all cards in your hand by (1). (Except spells!)
            Add(109044, "VAC_959t10", card =>
            {
                RequireAmulet(card, "VAC_959t10", 109044, "Amulet of Strides");
                card.Power = new Power { PowerTask = new CustomTask(AmuletOfStridesPhony) };
            });

            // ---- Printed actors for the two Passions amulets and the phony Critters amulet.
            // [VAC_959t01e] Powerful Passions 情感之力 鈥?switched controllers this turn; returns control at turn end
            // (same TURN_END return pattern as Shadow Madness EX1_334e, with the official name/text on the actor).
            Add(108977, "VAC_959t01e", card =>
            {
                RequireAmuletEnchant(card, "VAC_959t01e", 108977, "Powerful Passions");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Charge, new Effect(GameTag.CONTROLLER_CHANGED_THIS_TURN, EffectOperator.SET, 1)),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        SingleTask = ComplexTask.Create(RemoveEnchantmentTask.Task, new ControlTask(EntityType.TARGET, true))
                    }
                };
            });
            // [VAC_959t01e2] Phony Passions 虚假情意 鈥?"Attack set to 1 this turn" one-turn actor. The actor carries a
            // one-turn Attack delta (script value = 1 - current Attack), so the shared one-turn expiry restores the
            // minion's previous Attack exactly when control returns at end of turn.
            Add(108979, "VAC_959t01e2", card =>
            {
                RequireAmuletEnchant(card, "VAC_959t01e2", 108979, "Phony Passions");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true, IsOneTurnEffect = true } };
            });
            // [VAC_959t06e] Forgery 伪造 鈥?Can't attack actor.
            Add(115992, "VAC_959t06e", card =>
            {
                RequireAmuletEnchant(card, "VAC_959t06e", 115992, "Forgery");
                card.Power = new Power { Enchant = new Enchant(GameTag.CANT_ATTACK, EffectOperator.SET, 1) };
            });
        }

        // ================================================================ battlecry

        // Discover one of the seven real amulets; the continuation hands the matching phony to the opponent.
        private static void Griftah(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card[] pool = GriftahAmulets.Select(pair => Cards.FromId(pair.Real)).OrderBy(c => c.AssetId).ToArray();
            if (pool.Length == 0) return;
            Card[] offers = pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
            if (offers.Length == 0) return;
            if (!new EffectContext(game, controller.Id, source.Id, stack: stack)
                    .Discover(offers, ChoiceAction.HAND, GriftahContinuation))
                return;
        }

        // The chosen real amulet is already in the caster's hand; give the same-name phony amulet to the opponent.
        private static void GriftahChosen(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING || target == null || target.Card == null || target.Zone != controller.HandZone) return;
            string realId = target.Card.Id;
            string phonyId = null;
            foreach (var pair in GriftahAmulets)
                if (pair.Real == realId) phonyId = pair.Phony;
            if (phonyId == null) return;
            var phony = Entity.FromCard(controller.Opponent, Cards.FromId(phonyId),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
            Generic.AddHandPhase(controller.Opponent, phony);
        }

        // ================================================================ amulet effects

        // ---- Amulet of Passions: take control of an enemy minion until the end of the turn.
        // Real: plain temporary control (VAC_959t01e carries Charge and the TURN_END return).
        // Phony: the same steal plus VAC_959t01e2 setting the stolen minion's Attack to 1 this turn.
        private static void AmuletOfPassionsReal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            StealAmuletMinion(game, controller, source, target, stack, phony: false);
        }

        private static void AmuletOfPassionsPhony(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            StealAmuletMinion(game, controller, source, target, stack, phony: true);
        }

        private static void StealAmuletMinion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack, bool phony)
        {
            if (game.State != State.RUNNING || !(target is Minion minion)) return;
            if (minion.Controller == controller || minion.Zone != minion.Controller.BoardZone || minion.IsDead || minion.ToBeDestroyed || minion.Untouchable)
                return;
            if (controller.BoardZone.IsFull) return;
            new ControlTask(EntityType.TARGET).Process(game, controller, source, target, stack);
            if (game.State != State.RUNNING || minion.Controller != controller || minion.Zone != controller.BoardZone) return;
            var spell = (IPlayable)source;
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_959t01e"), spell, minion, 0, 0);
            if (phony)
            {
                int delta = 1 - minion.AttackDamage;
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_959t01e2"), spell, minion, delta, 0);
            }
        }

        // ---- Amulet of Tracking: get three random Legendary cards.
        // Real: three random implemented collectible Wild-legal Legendary cards of any type enter hand.
        // Phony: each of the three slots becomes a random Common card instead ("then transform them into Commons").
        private static void AmuletOfTrackingReal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            AmuletOfTracking(game, controller, source, phony: false);
        }

        private static void AmuletOfTrackingPhony(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            AmuletOfTracking(game, controller, source, phony: true);
        }

        private static void AmuletOfTracking(Game game, Controller controller, IEntity source, bool phony)
        {
            if (game.State != State.RUNNING) return;
            Card[] legendaries = Cards.All.Where(c => c != null && c.Collectible && c.Implemented && c.Rarity == Rarity.LEGENDARY &&
                    WildCatalog.IsConstructed(c.Id))
                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(c => c.AssetId).ToArray();
            Card[] commons = phony
                ? Cards.All.Where(c => c != null && c.Collectible && c.Implemented && c.Rarity == Rarity.COMMON &&
                        WildCatalog.IsConstructed(c.Id))
                    .GroupBy(c => c.Id, StringComparer.Ordinal).Select(group => group.First())
                    .OrderBy(c => c.AssetId).ToArray()
                : Array.Empty<Card>();
            for (int i = 0; i < 3 && game.State == State.RUNNING; i++)
            {
                if (legendaries.Length == 0 || controller.HandZone.IsFull) break;
                Card legendary = PickRandom(game, legendaries);
                Card delivered = legendary;
                if (phony)
                {
                    if (commons.Length == 0) break;
                    delivered = PickRandom(game, commons);
                }
                var card = Entity.FromCard(controller, delivered,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
                if (!Generic.AddHandPhase(controller, card)) break;
            }
        }

        // ---- Amulet of Critters: summon a random 4-Cost minion and give it Taunt.
        // Real: it may attack normally. Phony: VAC_959t06e Forgery adds Can't attack.
        private static void AmuletOfCrittersReal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            SummonAmuletCritter(game, controller, source, phony: false);
        }

        private static void AmuletOfCrittersPhony(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            SummonAmuletCritter(game, controller, source, phony: true);
        }

        private static void SummonAmuletCritter(Game game, Controller controller, IEntity source, bool phony)
        {
            if (game.State != State.RUNNING || controller.BoardZone.IsFull) return;
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            Card[] minions = pool.WithoutSource(pool.MinionsOfCost(4), source)
                .Where(c => c != null && c.Type == CardType.MINION)
                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(c => c.AssetId).ToArray();
            if (minions.Length == 0) return;
            Card picked = PickRandom(game, minions);
            var minion = (Minion)Entity.FromCard(controller, picked,
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
            Generic.SummonBlock(game, minion, -1, source);
            if (minion.Zone != controller.BoardZone || minion.IsDead || minion.ToBeDestroyed) return;
            var tagStack = new TaskStack();
            tagStack.AddPlayable(minion);
            new SetGameTagTask(GameTag.TAUNT, 1, EntityType.STACK).Process(game, controller, source, minion, tagStack);
            if (phony) Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_959t06e"), (IPlayable)source, minion, 0, 0);
        }

        // ---- Amulet of Warding: deal 6 spell-damage-scaled damage (real: any character; phony: minions only by
        // its printed play requirement).
        private static void AmuletOfWardingReal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            new DamageTask(6, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
        }

        // ---- Amulet of Energy: real heals the hero 12; phony heals 12 and then damages the hero for 6.
        private static void AmuletOfEnergyReal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            new HealTask(12, EntityType.HERO).Process(game, controller, source, target, stack);
        }

        private static void AmuletOfEnergyPhony(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            new HealTask(12, EntityType.HERO).Process(game, controller, source, target, stack);
            if (game.State != State.RUNNING) return;
            new DamageTask(6, EntityType.HERO).Process(game, controller, source, target, stack);
        }

        // ---- Amulet of Mobility: real draws 3; phony draws 3 and then discards two of the drawn cards at random.
        private static void AmuletOfMobilityReal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            new DrawTask(3).Process(game, controller, source, target, stack);
        }

        private static void AmuletOfMobilityPhony(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var drawn = new List<IPlayable>();
            for (int i = 0; i < 3; i++)
            {
                var card = Generic.Draw(controller);
                if (card != null && card.Zone == controller.HandZone) drawn.Add(card);
            }
            for (int i = 0; i < 2 && drawn.Count > 0; i++)
            {
                int index = drawn.Count == 1 ? 0 : game.Random.Next(drawn.Count);
                if (drawn.Count > 1) game.OnRandomHappened(true);
                var victim = drawn[index];
                drawn.RemoveAt(index);
                if (victim.Zone == controller.HandZone) Generic.DiscardBlock.Invoke(controller, victim);
            }
        }

        // ---- Amulet of Strides: real reduces every card in hand by (1); phony skips spells.
        private static void AmuletOfStridesReal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            ReduceAmuletHandCosts(controller, includeSpells: true);
        }

        private static void AmuletOfStridesPhony(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            ReduceAmuletHandCosts(controller, includeSpells: false);
        }

        private static void ReduceAmuletHandCosts(Controller controller, bool includeSpells)
        {
            foreach (var card in controller.HandZone.ToArray())
            {
                if (card == null || card.ToBeDestroyed || !(card is Playable playable)) continue;
                if (!includeSpells && card.Card.Type == CardType.SPELL) continue;
                CostRules.AddModifier(playable, EffectOperator.SUB, 1);
            }
        }

        // ================================================================ printed data assertions

        private static void RequireAmulet(Card card, string id, int dbf, string name)
        {
            if (card == null || card.Id != id || card.AssetId != dbf || card.Name != name || card.Type != CardType.SPELL ||
                card.Cost != 1 || card.Class != CardClass.NEUTRAL || card.Rarity != Rarity.INVALID || card.Collectible ||
                (int)card.Set != SetId)
                throw new InvalidOperationException("Unexpected printed amulet: " + id + " got " + card?.Name + "/" + card?.AssetId
                    + "/" + card?.Cost + "/" + card?.Class + "/" + card?.Rarity);
        }

        private static void RequireAmuletEnchant(Card card, string id, int dbf, string name)
        {
            if (card == null || card.Id != id || card.AssetId != dbf || card.Name != name || card.Type != CardType.ENCHANTMENT ||
                card.Class != CardClass.NEUTRAL || card.Rarity != Rarity.INVALID || card.Collectible || (int)card.Set != SetId)
                throw new InvalidOperationException("Unexpected printed amulet actor: " + id + " got " + card?.Name + "/" + card?.AssetId
                    + "/" + card?.Class + "/" + card?.Rarity);
        }
    }
}
