using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Yogg-Saron's Wheel of Fate, shared by the two cards of the special tail that spin it:
    ///
    /// DMF_004 尤格-萨隆，命运主宰 (Yogg-Saron, Master of Fate, dbf 60445) - 10-mana Neutral Legendary 7/5 DARKMOON_FAIRE
    /// minion: "Battlecry: If you've cast 10 spells this game, spin the Wheel of Yogg-Saron."
    ///   The condition counts completed spells cast by the controller this game (Player and Repeat casts, the same cast
    ///   ledger YOG_518/YOG_411/YOG_521/YOG_528's "cast 5 or more spells this game" Battlecries use).
    ///
    /// BE_EVENT_105 堕落的霍鲁萨斯 (Fallen Horusath, dbf 132665) - 6-mana Mage Epic 6/6 EVENT minion:
    /// "Battlecry: If you've played an Old God this game, spin Yogg-Saron's Wheel of Fate."
    ///   Old God is the printed keyword/tag 4754 introduced in the Black Empire set: exactly BE_009 Mastermind
    ///   Yogg-Saron, BE_013 C'Thun, Eye of the Empire, BE_017 N'Zoth, Dream's End and BE_784 Y'Shaarj carry it in the
    ///   pinned facts (the same catalog Drest'agath and the Old God abilities read). The condition checks the
    ///   controller's committed plays in HistoryFacts for a known definition carrying that tag, so a played Old God
    ///   counts after it leaves play or is transformed, and the opponent's Old Gods never count.
    ///
    /// Both Battlecries resolve the same SpinYoggWheel: one weighted roll of the six official 0-cost Neutral
    /// DARKMOON_FAIRE spell tokens, then the chosen spell is cast for free (CastSpell owns history, spell-twice effects,
    /// death processing and the graveyard). Official odds (hearthstone.wiki.gg "Yogg-Saron, Master of Fate" notes):
    /// Rod of Roasting 5%, each of the other five outcomes 19% (19*5 + 5 = 100).
    ///
    /// The six outcomes (facts/violet-hold-2026-09.json English text and DBF ids):
    ///   DMF_004t1 Mysterybox (62081)  "Cast a random spell for every spell you've cast this game (targets chosen randomly)"
    ///       - completed spells cast this game, each resolved through the shared CastRandomSpellTask (random spell,
    ///         random legal target, automatic choice handling; the same task Yogg-Saron, Hope's End and Puzzle Box use).
    ///   DMF_004t2 Hand of Fate (62083)  "Fill your hand with random spells. They cost (0) this turn."
    ///       - implemented collectible spells from the match's generation pool (any class, source excluded) until the
    ///         hand is full; each receives the printed DMF_188e2 one-turn "Costs (0) this turn" enchantment.
    ///   DMF_004t3 Curse of Flesh (62085)  "Fill the board with random minions, then give yours Rush."
    ///       - both boards are filled with implemented collectible minions from the match pool; then every friendly
    ///         minion (the controller's) gets Rush.
    ///   DMF_004t4 Mindflayer Goggles (62086)  "Take control of three random enemy minions."
    ///       - up to three distinct random living enemy minions are moved by the shared ControlTask (which keeps its
    ///         normal board-capacity rule: a taken minion is destroyed when the taker's board is already full).
    ///   DMF_004t5 Devouring Hunger (62087)  "Destroy all other minions. Gain their Attack and Health."
    ///       - "other" is the minion that spun the wheel (the casting Yogg-Saron or Fallen Horusath, recorded on the
    ///         outcome spell with a private tag): every other minion is destroyed through DestroyTask, and the spinner
    ///         gains the summed current Attack and Health as a bound +Attack/+Health enchantment.
    ///   DMF_004t6 Rod of Roasting (62088)  "Cast 'Pyroblast' randomly until a hero dies."
    ///       - up to 60 Pyroblasts (EX1_279), each at a random legal target, following the existing Dungeon Run
    ///         LOOTA_822 Rod of Roasting script; stops as soon as a hero dies. Official cap ruling: if both heroes are
    ///         still alive after 60 casts, the player who played Yogg-Saron (the controller of the cast spell) wins.
    /// </summary>
    internal static partial class WildSpecialTailBatch
    {
        private const int YoggMasterOfFateDbf = 60445;
        private const int FallenHorusathDbf = 132665;
        private const int MysteryboxDbf = 62081;
        private const int HandOfFateDbf = 62083;
        private const int CurseOfFleshDbf = 62085;
        private const int MindflayerGogglesDbf = 62086;
        private const int DevouringHungerDbf = 62087;
        private const int RodOfRoastingDbf = 62088;
        private const int YoggSpellGoal = 10;
        private const int RodCastCap = 60;
        private const int WheelSize = 100;
        private const GameTag OldGodTag = (GameTag)4754;
        // Private entity tag on the outcome spell entity: the minion that spun the wheel (for Devouring Hunger's "other").
        private const GameTag WheelSpinnerTag = (GameTag)34872;

        private static void ApplyWheel(Action<int, string, Action<Card>> add)
        {
            // DMF_004 Yogg-Saron, Master of Fate: the 10-spell condition and the shared wheel.
            add(YoggMasterOfFateDbf, "DMF_004", card =>
            {
                if (card.Name != "Yogg-Saron, Master of Fate" || card.Type != CardType.MINION || card.Cost != 10
                    || card.ATK != 7 || card.Health != 5 || card.Class != CardClass.NEUTRAL
                    || card.Rarity != Rarity.LEGENDARY || (int)card.Set != DarkmoonFaire || !card.Collectible
                    || card[GameTag.BATTLECRY] != 1)
                    throw new InvalidOperationException("Unexpected printed card: DMF_004");
                card.ConsumesHistory = true; // counts completed spells cast this game through HistoryFacts
                card.Power = new Power { PowerTask = new CustomTask(YoggMasterOfFate) };
            });

            // BE_EVENT_105 Fallen Horusath: the played-an-Old-God condition and the shared wheel.
            add(FallenHorusathDbf, "BE_EVENT_105", card =>
            {
                if (card.Type != CardType.MINION || card.Cost != 6 || card.ATK != 6 || card.Health != 6
                    || card.Class != CardClass.MAGE || card.Rarity != Rarity.EPIC || (int)card.Set != EventSet
                    || !card.Collectible || card[GameTag.BATTLECRY] != 1)
                    throw new InvalidOperationException("Unexpected printed card: BE_EVENT_105");
                card.ConsumesHistory = true; // checks the controller's committed Old God plays through HistoryFacts
                card.Power = new Power { PowerTask = new CustomTask(FallenHorusath) };
            });

            // DMF_004t1 Mysterybox.
            add(MysteryboxDbf, "DMF_004t1", card =>
            {
                RequireWheelToken(card, "DMF_004t1", "Mysterybox");
                card.ConsumesHistory = true; // counts the controller's completed spells cast this game
                card.Power = new Power { PowerTask = new CustomTask(Mysterybox) };
            });

            // DMF_004t2 Hand of Fate.
            add(HandOfFateDbf, "DMF_004t2", card =>
            {
                RequireWheelToken(card, "DMF_004t2", "Hand of Fate");
                card.Power = new Power { PowerTask = new CustomTask(HandOfFate) };
            });

            // DMF_004t3 Curse of Flesh.
            add(CurseOfFleshDbf, "DMF_004t3", card =>
            {
                RequireWheelToken(card, "DMF_004t3", "Curse of Flesh");
                card.Power = new Power { PowerTask = new CustomTask(CurseOfFlesh) };
            });

            // DMF_004t4 Mindflayer Goggles.
            add(MindflayerGogglesDbf, "DMF_004t4", card =>
            {
                RequireWheelToken(card, "DMF_004t4", "Mindflayer Goggles");
                card.Power = new Power { PowerTask = new CustomTask(MindflayerGoggles) };
            });

            // DMF_004t5 Devouring Hunger.
            add(DevouringHungerDbf, "DMF_004t5", card =>
            {
                RequireWheelToken(card, "DMF_004t5", "Devouring Hunger");
                card.Power = new Power { PowerTask = new CustomTask(DevouringHunger) };
            });

            // DMF_004t6 Rod of Roasting.
            add(RodOfRoastingDbf, "DMF_004t6", card =>
            {
                RequireWheelToken(card, "DMF_004t6", "Rod of Roasting");
                card.Power = new Power { PowerTask = new CustomTask(RodOfRoasting) };
            });
        }

        private static void RequireWheelToken(Card card, string id, string name)
        {
            if (card.Name != name || card.Type != CardType.SPELL || card.Cost != 0 || card.Class != CardClass.NEUTRAL
                || (int)card.Set != DarkmoonFaire || card.Collectible || card[GameTag.HIDE_COST] != 1)
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        // ---------------------------------------------------------------- Wheel of Fate conditions

        // Completed spells cast by this controller this game (Player and Repeat casts), the same ledger the TITANS
        // "If you've cast 5 or more spells this game" cards use.
        private static int WheelSpellsCastThisGame(Controller controller) =>
            controller.Game.HistoryFacts.Query.Casts()
                .Count(f => f.ControllerId == controller.Id && f.Outcome == HistoryCastOutcome.Completed
                    && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat));

        // True when the controller committed a play this game whose recorded definition carries the printed Old God
        // keyword/tag 4754 (BE_009 / BE_013 / BE_017 / BE_784). Later silence/transform/death does not erase the play.
        private static bool PlayedOldGod(Game game, Controller controller) =>
            game.HistoryFacts.Query.Plays().Any(f => f.ControllerId == controller.Id && f.DefinitionKnown
                && f.Definition.ReadDefinition()[OldGodTag] > 0);

        private static void YoggMasterOfFate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            if (WheelSpellsCastThisGame(controller) < YoggSpellGoal) return;
            SpinYoggWheel(game, controller, source as Minion, stack);
        }

        private static void FallenHorusath(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            if (!PlayedOldGod(game, controller)) return;
            SpinYoggWheel(game, controller, source as Minion, stack);
        }

        // ---------------------------------------------------------------- the wheel

        // Official odds: Rod of Roasting 5%, the other five outcomes 19% each. One roll of the game RNG, then the
        // chosen 0-cost token is cast for free through Generic.CastSpell with the spinning minion recorded on it.
        private static void SpinYoggWheel(Game game, Controller controller, Minion spinner, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            int roll = game.Random.Next(WheelSize);
            game.OnRandomHappened(true);
            // 0..18 Mysterybox, 19..37 Hand of Fate, 38..56 Curse of Flesh, 57..75 Mindflayer Goggles,
            // 76..94 Devouring Hunger (19 each), 95..99 Rod of Roasting (5).
            int dbf = roll < 19 ? MysteryboxDbf
                : roll < 38 ? HandOfFateDbf
                : roll < 57 ? CurseOfFleshDbf
                : roll < 76 ? MindflayerGogglesDbf
                : roll < 95 ? DevouringHungerDbf
                : RodOfRoastingDbf;
            Card definition = Cards.FromAssetId(dbf)
                ?? throw new InvalidOperationException("Wheel of Fate outcome is not loaded: " + dbf);
            var spell = (Spell)Entity.FromCard(controller, definition,
                new EntityData { [GameTag.DISPLAYED_CREATOR] = spinner?.Id ?? 0 });
            if (spinner != null) spell[WheelSpinnerTag] = spinner.Id;
            Generic.CastSpell.Invoke(controller, game, spell, null, 0);
            game.DeathProcessingAndAuraUpdate();
            game.CheckDeadHeroes();
        }

        // The minion that spun the wheel: recorded on the outcome spell when cast by SpinYoggWheel; a token cast
        // directly has no spinner unless the private tag was set by the caller.
        private static Minion WheelSpinner(Game game, IEntity source)
        {
            if (source is Spell spell && spell[WheelSpinnerTag] != 0
                && game.IdEntityDic.TryGetValue(spell[WheelSpinnerTag], out IPlayable owner)
                && owner is Minion minion && minion.Zone == minion.Controller.BoardZone && !minion.IsDead && !minion.ToBeDestroyed)
                return minion;
            return source as Minion;
        }

        // ---------------------------------------------------------------- DMF_004t1 Mysterybox

        // One random spell through the shared CastRandomSpellTask for every spell the controller had cast this game
        // (completed casts; the Mysterybox itself is still resolving and is not counted). Each cast picks its own
        // random spell and random legal target; choices opened by the random spell are resolved automatically by the
        // shared task. The loop stops if the game ends or the pool is empty.
        private static void Mysterybox(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            int count = WheelSpellsCastThisGame(controller);
            for (int i = 0; i < count && game.State == State.RUNNING; i++)
            {
                game.OnRandomHappened(true);
                new CastRandomSpellTask().Process(game, controller, source, null, stack);
            }
            game.DeathProcessingAndAuraUpdate();
            game.CheckDeadHeroes();
        }

        // ---------------------------------------------------------------- DMF_004t2 Hand of Fate

        // Fill the controller's hand with random implemented spells from the match's generation pool (any class, the
        // source excluded); each card that enters hand receives the printed DMF_188e2 one-turn "Costs (0) this turn".
        private static void HandOfFate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card[] spells = WheelRandomCards(game, controller, source, PoolDestination.Hand, CardType.SPELL);
            if (spells.Length == 0) return;
            Card costZero = Cards.FromId("DMF_188e2");
            var added = new List<IPlayable>();
            for (int i = 0; i < 12 && !controller.HandZone.IsFull && game.State == State.RUNNING; i++)
            {
                Card pick = spells.Length == 1 ? spells[0] : spells[game.Random.Next(spells.Length)];
                if (spells.Length > 1) game.OnRandomHappened(true);
                var card = Entity.FromCard(controller, pick, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, card);
                if (card.Zone == controller.HandZone) added.Add(card);
            }
            if (costZero == null) return;
            foreach (IPlayable card in added)
                if (card.Zone == controller.HandZone)
                    Generic.AddEnchantmentBlock(game, costZero, (IPlayable)source, card);
        }

        // ---------------------------------------------------------------- DMF_004t3 Curse of Flesh

        // Fill both boards (controller first, then opponent) with random implemented collectible minions from the
        // match's generation pool, then give every friendly minion Rush through the shared RUSH tag/effect.
        private static void CurseOfFlesh(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card[] minions = WheelRandomCards(game, controller, source, PoolDestination.Summon, CardType.MINION);
            if (minions.Length == 0) return;
            foreach (Controller side in new[] { controller, controller.Opponent })
            {
                for (int i = 0; i < 12 && !side.BoardZone.IsFull && game.State == State.RUNNING; i++)
                {
                    Card pick = minions.Length == 1 ? minions[0] : minions[game.Random.Next(minions.Length)];
                    if (minions.Length > 1) game.OnRandomHappened(true);
                    var minion = (Minion)Entity.FromCard(side, pick,
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                    Generic.SummonBlock(game, minion, -1, (IPlayable)source);
                }
            }
            game.DeathProcessingAndAuraUpdate();
            foreach (Minion mine in controller.BoardZone.GetAll()
                .Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray())
            {
                mine[GameTag.RUSH] = 1;
                new Effect(GameTag.RUSH, EffectOperator.SET, 1).ApplyTo(mine);
            }
        }

        // ---------------------------------------------------------------- DMF_004t4 Mindflayer Goggles

        // Take control of up to three distinct random living enemy minions (without replacement) through the shared
        // ControlTask, which keeps its normal board-capacity rule.
        private static void MindflayerGoggles(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var pool = controller.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToList();
            int count = Math.Min(3, pool.Count);
            if (count == 0) return;
            if (pool.Count > 1) game.OnRandomHappened(true);
            for (int i = 0; i < count && game.State == State.RUNNING; i++)
            {
                int index = pool.Count == 1 ? 0 : game.Random.Next(pool.Count);
                Minion pick = pool[index];
                pool.RemoveAt(index);
                new ControlTask(EntityType.TARGET).Process(game, controller, (IPlayable)source, pick, stack);
            }
            game.DeathProcessingAndAuraUpdate();
            game.CheckDeadHeroes();
        }

        // ---------------------------------------------------------------- DMF_004t5 Devouring Hunger

        // Destroy every other minion (both sides, the spinning minion excluded, untouchable minions untouched), then
        // the spinner gains the summed current Attack and Health of the destroyed minions as a bound stat enchantment.
        private static void DevouringHunger(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Minion spinner = WheelSpinner(game, source);
            Minion[] victims = controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable)
                .Where(m => !m.IsDead && !m.ToBeDestroyed && !m.Untouchable && (spinner == null || m.Id != spinner.Id))
                .ToArray();
            if (victims.Length == 0) return;
            int attack = victims.Sum(m => m.AttackDamage);
            int health = victims.Sum(m => m.Health);
            var destroy = new DestroyTask(EntityType.TARGET);
            foreach (Minion victim in victims)
                destroy.Process(game, controller, (IPlayable)source, victim, stack);
            game.DeathProcessingAndAuraUpdate();
            if (spinner == null || spinner.Zone != controller.BoardZone || spinner.IsDead || spinner.ToBeDestroyed) return;
            if (attack == 0 && health == 0) return;
            // Bound stat enchant: Effects.Attack_N / Health_N update the minion's modified Attack/Health mirrors, so the
            // gain is visible on the board immediately (the same +Attack/+Health values a printed enchantment leaves).
            new Enchant(Effects.Attack_N(attack), Effects.Health_N(health)).ActivateBoundTo(spinner, 0, 0, 0, false);
        }

        // ---------------------------------------------------------------- DMF_004t6 Rod of Roasting

        // Up to 60 Pyroblasts (EX1_279), each at a random legal target (the existing Dungeon Run LOOTA_822 Rod of
        // Roasting script), stopping as soon as a hero dies. Official cap ruling: if both heroes remain alive after
        // 60 casts, the player who played Yogg-Saron (the controller of this spell) wins.
        private static void RodOfRoasting(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            for (int i = 0; i < RodCastCap && game.State == State.RUNNING
                && !controller.Hero.IsDead && !controller.Opponent.Hero.IsDead; i++)
            {
                var pyroblast = (Spell)Entity.FromCard(controller, Cards.FromId("EX1_279"));
                ICharacter randomTarget = pyroblast.GetRandomValidTarget();
                if (randomTarget == null) break;
                game.OnRandomHappened(true);
                game.TaskQueue.StartEvent();
                try
                {
                    Generic.CastSpell.Invoke(controller, game, pyroblast, randomTarget, 0);
                    game.DeathProcessingAndAuraUpdate();
                }
                finally { game.TaskQueue.EndEvent(); }
            }
            if (game.State != State.RUNNING || controller.Hero.IsDead || controller.Opponent.Hero.IsDead) return;
            // Both heroes survived all 60 Pyroblasts: the player who played Yogg-Saron wins.
            controller.Opponent.Hero.ToBeDestroyed = true;
            game.DeathProcessingAndAuraUpdate();
            game.CheckDeadHeroes();
        }

        // ---------------------------------------------------------------- shared helpers

        // Implemented collectible cards of one type from the match's generation pool (any class, the source and its
        // reprints excluded). Used by Hand of Fate's spells and Curse of Flesh's minions.
        private static Card[] WheelRandomCards(Game game, Controller controller, IEntity source, PoolDestination destination, CardType type)
        {
            var pool = Cards.RandomPool(game, destination, source, controller);
            Card[] candidates = (Card[])pool.WithoutSource(pool.All
                .Where(card => card != null && card.Implemented && card.Collectible && card.Type == type).ToArray(), source);
            return candidates;
        }
    }
}
