using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class CompleteMusic
    {
        private const GameTag RhythmBranch = (GameTag)41602;
        private const GameTag FirstUpgrade = (GameTag)41603; // four controller counters through 41606
        private const int SnapshotKey = 92333;
        private static readonly string[] Movements =
            { "ETC_085t", "ETC_085t2", "ETC_085t3", "ETC_085t4", "ETC_085t6", "ETC_085t7", "ETC_085t8" };
        private static readonly Dictionary<int, int[]> Remixes = new Dictionary<int, int[]>
        {
            [94727] = new[] { 94728, 94729, 94730, 94732 },
            [95454] = new[] { 95455, 95826, 95827, 95828 },
            [95408] = new[] { 95409, 95410, 95411, 95412 },
            [95856] = new[] { 95857, 95860, 95861, 95862 },
            [95464] = new[] { 95465, 95466, 95467, 95468 }
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, ISimpleTask task = null, Action<Card> configure = null)
            {
                register(dbf, id, card =>
                {
                    if ((int)card.Set != 1809 || card.AssetId != dbf)
                        throw new InvalidOperationException("Unexpected Festival definition " + id);
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Power = new Power { PowerTask = task };
                    configure?.Invoke(card);
                });
            }

            Add(90687, "ETC_316", new DecisionSpellTask("wild/ETC_316/v1",
                new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy,
                    cardType: CardType.MINION, excludePlayTarget: true)), new CustomTask(Fight)), card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0, [PlayReq.REQ_MINION_TARGET] = 0 });
                card.PlayAvailabilityPredicate = (c, spell) => spell.GetValidPlayTargets(c)
                    .Count(m => !m.IsDead && !m.CantBeTargetedBySpells && !m.CantBeTargetedByOpponents) >= 2;
            });

            Add(91001, "ETC_085", new DecisionSpellTask("wild/ETC_085/v1",
                new DiscoverThenContinueTask(MovementOffers, DiscoverRealRules.PrepareDiscover), new CustomTask(Symphony)));
            Add(91963, Movements[0], ComplexTask.Repeat(new MoveToGraveYard(EntityType.OP_TOPDECK), 6));
            Add(91964, Movements[1], new CustomTask(Pride));
            Add(91965, Movements[2], new DamageTask(6, EntityType.ALL, spellDmg: true));
            Add(94743, Movements[3], new CustomTask(Gluttony));
            Add(92042, Movements[4], new DamageTask(6, EntityType.OP_HERO, spellDmg: true));
            Add(94744, Movements[5], new DrawTask(6));
            Add(94745, Movements[6], new SummonTask("ETC_t8t"), RequireSpace);
            Add(94746, "ETC_t8t");
            Add(91002, "ETC_085e", configure: card => card.Power.Enchant = new Enchant(Effects.ReduceCost(6)));
            Add(94382, "ETC_085e2", configure: card =>
                card.Power.Enchant = new Enchant(Effects.Attack_N(6), Effects.Health_N(6)));

            Add(92332, "ETC_113", new CustomTask(Photograph));
            Add(104621, "ETC_113e", configure: card => card.Power.RetainEnchantmentActor = true);
            Add(92333, "ETC_113t", new CustomTask(Develop));

            ChooseOneOptions.Overrides["ETC_387"] = new[] { "ETC_387b", "ETC_387c" };
            void RequireObjectiveSlot(Card card) => card.PlayAvailabilityPredicate = (c, _) => !c.SecretZone.IsFull;
            Add(94251, "ETC_387", configure: RequireObjectiveSlot);
            Add(97610, "ETC_387b", Rhythm(1), RequireObjectiveSlot);
            Add(97611, "ETC_387c", Rhythm(2), RequireObjectiveSlot);
            Add(97613, "ETC_387ct");
            // Both branches expose the same four-step objective. Only the private mask determines early expiry.
            Add(94252, "ETC_387t", configure: card =>
                ObjectiveRules.Declare(card, 4, new CustomTask(RhythmTick), everyTick: true));

            Add(97361, "ETC_206", new DecisionSpellTask("wild/ETC_206/v1",
                new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.RemainingMana == 0) Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_206e"), (IPlayable)s, c);
                }),
                new DiscoverThenContinueTask(CardType.SPELL), new CustomTask(Infinitize)));
            Add(104589, "ETC_206e2", configure: card => card.Power.Enchant = new Enchant(Effects.ReduceCost(1)));
            Add(97845, "ETC_206e", configure: card => card.Power.Trigger = new Trigger(TriggerType.TURN_END)
            {
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var actor = (Enchantment)s;
                    actor.Remove();
                    Give(c, actor.Creator, Cards.FromId("ETC_206"));
                })
            });

            ISimpleTask Barrel(string next) => ComplexTask.Create(new SummonTask("CS2_127"), new AddCardTo(next, EntityType.HAND));
            Add(97362, "ETC_207", Barrel("ETC_207t"), RequireSpace);
            Add(97440, "ETC_207t", Barrel("ETC_207t2"), RequireSpace);
            Add(97441, "ETC_207t2", new SummonTask("CS2_127"), RequireSpace);
            WildEffectHooks.CorpsesSpent = CorpsesSpent;
            Add(97532, "ETC_210", new CustomTask(Explosion), card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0 });
                card.Power.HandEntryTask = new CustomTask((g, c, s, t, stack) => UpdateExplosion((IPlayable)s));
            });

            Add(98382, "JAM_029", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.Opponent.BaseMana <= 0 || c.Opponent.UsedMana <= 0) return;
                Generic.ChangeManaCrystal(c.Opponent, -1, false);
                Generic.ChangeManaCrystal(c, 1, false);
            }));
            Add(96621, "JAM_037", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.RemainingMana == 0) Give(c.Opponent, s, Cards.FromId("JAM_037t"));
            }));
            Add(98419, "JAM_037t", configure: card =>
            {
                card.PlayAvailabilityPredicate = (c, _) => false;
                card.Power.Trigger = Held(new CustomTask(RockDuel));
            });

            void Remix(int dbf, string root, params ISimpleTask[] tasks)
            {
                int[] forms = Remixes[dbf];
                void Configure(Card card) => card.Power.Trigger = Held(new CustomTask((g, c, s, t, stack) =>
                {
                    if (s.Zone == c.HandZone) Transform((IPlayable)s, forms);
                }));
                Add(dbf, root, dbf == 95856 ? Wave() : null, Configure);
                for (int i = 0; i < forms.Length; i++)
                    Add(forms[i], root + "t" + (i == 0 ? "" : (i + 1).ToString()), tasks.ElementAtOrDefault(i), card =>
                    {
                        Configure(card);
                        if (card.AssetId == 95411) card.Tags[CombatRules.Cleave] = 1;
                    });
            }
            Remix(94727, "JAM_000",
                Pair(x => x.Type == CardType.SPELL && x[GameTag.SPELL_SCHOOL] == 3),
                Pair(x => x.Type == CardType.MINION && x.IsRace(Race.MECHANICAL)),
                new AddCardTo("GAME_005", EntityType.HAND, 2),
                Pair(x => x.Class == CardClass.MAGE && x.IsSecret));
            Remix(95454, "JAM_012", new SummonTask("ETC_105"), new SummonTask("EX1_575"),
                new SummonTask("EX1_565"), new SummonTask("JAM_010"));
            Remix(95408, "JAM_015", new AddEnchantmentTask("JAM_015e", EntityType.SOURCE), new ArmorTask(5), null,
                new DiscoverTask(CardType.MINION, CardClass.INVALID, (GameTag.TAUNT, RelaSign.EQ, 1)));
            Add(95416, "JAM_015e", configure: card => card.Power.Enchant = new Enchant(Effects.Attack_N(2)));
            Remix(95464, "JAM_033"); // Rush and each additional combat keyword are printed on the forms.
            ISimpleTask Wave() => new DamageTask(3, EntityType.ALLMINIONS, spellDmg: true);
            Remix(95856, "JAM_018", ComplexTask.Create(Wave(), new DrawTask(3)),
                ComplexTask.Create(Wave(), new CustomTask((g, c, s, t, stack) =>
                {
                    g.DeathProcessingAndAuraUpdate();
                    if (g.State == State.RUNNING) Wave().Process(g, c, s, t, stack);
                })),
                ComplexTask.Create(Wave(), new AddEnchantmentTask("JAM_018t3e", EntityType.HERO)),
                ComplexTask.Create(Wave(), new SummonTask("JAM_018t5")));
            Add(98374, "JAM_018t3e", configure: card =>
                card.Power.Enchant = new Enchant(Effects.Attack_N(5)) { IsOneTurnEffect = true });
            Add(95863, "JAM_018t5");
        }

        private static void RequireSpace(Card card) => card.SetPlayRequirements(
            new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });

        private static Trigger Held(ISimpleTask task) => new Trigger(TriggerType.TURN_END)
            { TriggerActivation = TriggerActivation.HAND, SingleTask = task };

        private static void Give(Controller c, IEntity source, Card card) =>
            Generic.AddHandPhase(c, Entity.FromCard(c, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id }));

        private static T Pick<T>(Game g, T[] items)
        {
            if (items.Length == 1) return items[0];
            g.OnRandomHappened(true);
            return items[g.Random.Next(items.Length)];
        }

        internal static void OnHandEntered(IPlayable held)
        {
            if (held.Zone == held.Controller.HandZone && Remixes.TryGetValue(held.Card.Identity, out var forms))
                Transform(held, forms);
        }

        private static void Transform(IPlayable held, int[] forms)
        {
            var options = forms.Select(Cards.FromAssetId).Where(card => !card.IsSameCardAs(held.Card)).ToArray();
            Generic.ChangeEntityBlock(held.Controller, held, Pick(held.Game, options), false);
        }

        private static ISimpleTask Pair(Func<Card, bool> match) => new CustomTask((g, c, s, t, stack) =>
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c).All.Where(match).ToArray();
            if (pool.Length == 0) return;
            for (int i = 0; i < 2; i++) Give(c, s, Pick(g, pool));
        });

        private static void Fight(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var frame = g.Resolution.CurrentEffect;
            if (!g.IdEntityDic.TryGetValue(frame.TargetId, out var first) || !(first is Minion a)
                || !g.IdEntityDic.TryGetValue(frame.LastSelectionEntityId, out var second) || !(second is Minion b)
                || a == b || a.Zone != c.Opponent.BoardZone || b.Zone != a.Zone || a.IsDead || b.IsDead) return;
            int before = g.HistoryFacts.Query.Deaths().Count();
            var previous = g.CurrentEventData;
            try { Generic.AttackBlock(c.Opponent, a, b, true, false); }
            finally { g.CurrentEventData = previous; }
            var deaths = g.HistoryFacts.Query.Deaths().Skip(before).ToArray();
            foreach (var minion in new[] { a, b })
                if (deaths.Any(d => d.EntityId == minion.Id)) Generic.Copy(c, s, minion, Zone.HAND);
        }

        private static Card[] MovementOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var cards = Movements.Select(Cards.FromId).ToArray();
            for (int i = 0; i < 3; i++)
            {
                int j = i + g.Random.Next(cards.Length - i);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
            g.OnRandomHappened(true);
            return cards.Take(3).ToArray();
        }

        private static void Symphony(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(stack.Playables.LastOrDefault() is Spell chosen)) return;
            if (chosen.Zone != null) Generic.RemoveFromZone(c, chosen);
            var selected = chosen.Card;
            Generic.CastSpell(c, g, chosen, null, 0);
            foreach (var movement in Movements.Select(Cards.FromId))
            {
                if (g.State != State.RUNNING || c.DeckZone.IsFull) break;
                if (!movement.IsSameCardAs(selected))
                    Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, movement,
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
            }
        }

        private static void Pride(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var minions = c.DeckZone.OfType<Minion>().ToArray();
            if (minions.Length == 0) return;
            int cost = minions.Max(m => m.Cost);
            var card = Generic.Draw(c, Pick(g, minions.Where(m => m.Cost == cost).ToArray()));
            if (card?.Zone == c.HandZone) Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_085e"), (IPlayable)s, card);
        }

        private static void Gluttony(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            void Buff(IEnumerable<Minion> zone)
            {
                var pool = zone.ToArray();
                if (pool.Length > 0) Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_085e2"), (IPlayable)s, Pick(g, pool));
            }
            Buff(c.HandZone.OfType<Minion>());
            Buff(c.DeckZone.OfType<Minion>());
            Buff(c.BoardZone.Interactable.Where(m => !m.IsDead));
        }

        // The printed tracker belongs to the player. The two limits are independent, including a stolen photo.
        private static bool FirstUse(Controller c, IEntity source, GameTag flag)
        {
            var card = Cards.FromId("ETC_113e");
            var tracker = c.AppliedEnchantments?.FirstOrDefault(e => e.Card.IsSameCardAs(card))
                ?? Enchantment.GetInstance(c, (IPlayable)source, c, card);
            if (tracker[flag] != 0) return false;
            tracker[flag] = 1;
            return true;
        }

        private static void Photograph(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!FirstUse(c, s, GameTag.TAG_SCRIPT_DATA_NUM_1)) return;
            if (c.DeckZone.IsFull) return;
            var snapshot = Entity.FromCard(c, Cards.FromId("ETC_113t"), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            foreach (var held in c.HandZone.ToArray())
                PayloadRules.Store(snapshot, SnapshotKey, held, PayloadPolicy.Copy);
            Generic.ShuffleIntoDeck(c, s, snapshot);
        }

        private static void Develop(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!FirstUse(c, s, GameTag.TAG_SCRIPT_DATA_NUM_2)) return;
            foreach (var stored in PayloadRules.Entries(s, SnapshotKey))
            {
                if (c.HandZone.IsFull) break;
                Generic.Copy(c, s, stored, Zone.HAND, preserveCapturedState: true);
            }
        }

        private static ISimpleTask Rhythm(int branch) => new CustomTask((g, c, s, t, stack) =>
        {
            // Choose Both executes both option tasks. Install just one objective with two deadlines.
            bool both = Generic.UsesChooseBoth((IPlayable)s);
            if (both && branch == 2 || c.SecretZone.IsFull) return;
            var actor = (Spell)Entity.FromCard(c, Cards.FromId("ETC_387t"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            ObjectiveRules.Install(actor);
            // Store only after the public SHOW_ENTITY. No branch-specific progress or TAG_CHANGE is published.
            actor.NativeTags[RhythmBranch] = both ? 3 : branch;
        });

        private static void RhythmTick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = (Spell)s;
            int branch = actor[RhythmBranch];
            if (actor[GameTag.QUEST_PROGRESS] == 2 && (branch & 1) != 0)
            {
                if (branch == 1)
                {
                    c.SecretZone.Remove(actor);
                    actor[GameTag.ZONE_POSITION] = 0;
                    c.GraveyardZone.Add(actor);
                }
                new SummonTask("ETC_387bt", 3).Process(g, c, s, t, stack);
            }
            else if (actor[GameTag.QUEST_PROGRESS] == 4 && (branch & 2) != 0)
                new SummonTask("ETC_387ct", 3).Process(g, c, s, t, stack);
        }

        private static void Infinitize(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack.Playables.LastOrDefault();
            if (picked == null) return;
            if (picked.Zone != null) Generic.RemoveFromZone(c, picked);
            if (Generic.AddHandPhase(c, picked))
                Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_206e2"), (IPlayable)s, picked);
        }

        // Keep a single roll per Corpse, including spending before draw. Lazy catch-up for generated copies
        // avoids consuming RNG for players who never have the spell.
        private static void CorpsesSpent(Controller c)
        {
            var explosion = Cards.FromId("ETC_210");
            foreach (var spell in c.HandZone.Concat(c.DeckZone).Where(x => x.Card.IsSameCardAs(explosion)))
                UpdateExplosion(spell);
        }

        private static void UpdateExplosion(IPlayable spell)
        {
            var c = spell.Controller;
            int spent = c[GameTag.CORPSES_SPENT_THIS_GAME];
            for (int i = 0; i < 4; i++) spent -= c[FirstUpgrade + i];
            if (spent > 0) c.Game.OnRandomHappened(true);
            for (int i = 0; i < spent; i++)
            {
                bool capped = c[FirstUpgrade + 1] >= 4;
                int roll = c.Game.Random.Next(capped ? 3 : 4);
                if (capped && roll >= 1) roll++; // Skip the summon count, leaving three equally likely numbers.
                c[FirstUpgrade + roll]++;
            }
            var tags = new[] { GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2,
                GameTag.TAG_SCRIPT_DATA_NUM_3, GameTag.TAG_SCRIPT_DATA_NUM_4 };
            for (int i = 0; i < tags.Length; i++) spell[tags[i]] = spell.Card[tags[i]] + c[FirstUpgrade + i];
        }

        private static void Explosion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            UpdateExplosion((IPlayable)s);
            int count = s[GameTag.TAG_SCRIPT_DATA_NUM_2];
            int attack = s[GameTag.TAG_SCRIPT_DATA_NUM_3], health = s[GameTag.TAG_SCRIPT_DATA_NUM_4];
            new DamageTask(s[GameTag.TAG_SCRIPT_DATA_NUM_1], EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
            for (int i = 0; i < count && !c.BoardZone.IsFull && g.State == State.RUNNING; i++)
                WildBattleBatch.SummonCustomStatMinion(g, c, s, "ETC_522t", attack, health);
        }

        private static void RockDuel(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s.Zone != c.HandZone) return;
            var pick = (IPlayable)s;
            if (c.RemainingMana == 0)
            {
                pick[GameTag.TAG_SCRIPT_DATA_NUM_1] += 2;
                SwapRules.TransferHandCard(pick, c.Opponent, pick);
                return;
            }

            c.SetasideZone.Add(c.HandZone.Remove(pick));
            new DamageTask(pick[GameTag.TAG_SCRIPT_DATA_NUM_1], EntityType.HERO).Process(g, c, pick, t, stack);
        }
    }
}
