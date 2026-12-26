using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    internal static partial class IslandCompletion
    {
        internal static void Apply(Action<int, string, Action<Card>> add)
        {
            add(105543, "VAC_503", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_DEATHRATTLES_BASE, EffectOperator.ADD, 1)),
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion m && m != s && m.Zone == c.BoardZone && m.HasDeathrattle) m.Destroy();
                    })
                }
            });
            add(115552, "VAC_503e", card => card.Power = new Power
            {
                Enchant = new Enchant(GameTag.EXTRA_DEATHRATTLES_BASE, EffectOperator.ADD, 1)
            });
            add(107807, "VAC_941", card => card.Power = new Power { PowerTask = new CustomTask(Announce) });
            add(109460, "VAC_941e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            add(110796, "WORK_027", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("client/WORK_027/tour/v1",
                    new DiscoverThenContinueTask("WORK_027t1", "WORK_027t2", "WORK_027t3"),
                    new CustomTask((g, c, s, t, stack) =>
                        stack.Playables.Last().Card.Power.PowerTask.Process(g, c, s, null, stack)))
            });
            for (int i = 0; i < Tours.Length; i++)
            {
                var pool = Tours[i];
                add(110820 + i, "WORK_027t" + (i + 1), card => card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int draw = 0; draw < 2; draw++)
                            new AddCardTo(Pick(g, pool), EntityType.HAND).Process(g, c, s, null, stack);
                    })
                });
            }

            RegisterCarress(add);
            RegisterCastle(add);
            RegisterEudora(add);
        }

        // The three Legacy pools include the thirteen entries absent from the pre-release related cards.
        // https://www.hearthstonetopdecks.com/dreamplanner-zephrys-travel-tour-card-pools-what-potentially-perfect-cards-you-can-get/
        private static readonly string[][] Tours =
        {
            new[] { "EX1_259", "CS2_026", "CS2_032", "EX1_312", "CS2_093", "NEW1_007", "NEW1_004",
                "EX1_309", "EX1_303", "EX1_407", "EX1_334", "EX1_626", "EX1_197", "EX1_619",
                "CS2_028", "CS2_012", "CS1_112", "EX1_246", "CS2_022", "EX1_066", "EX1_622" },
            new[] { "EX1_323", "EX1_383", "CS1_113", "EX1_016", "EX1_573", "EX1_559", "EX1_354",
                "EX1_572", "NEW1_008", "EX1_298", "EX1_295", "EX1_144", "EX1_105", "EX1_250",
                "EX1_164", "CS2_077", "EX1_110", "EX1_411", "EX1_198" },
            new[] { "CS2_029", "CS2_024", "EX1_384", "CS2_011", "EX1_124", "EX1_238", "EX1_241",
                "CS2_039", "EX1_308", "EX1_408", "EX1_414", "EX1_116", "NEW1_010", "DS1_233",
                "CS2_045", "CS2_046", "EX1_567", "EX1_543", "EX1_279" }
        };

        private static T Pick<T>(Game game, T[] pool)
        {
            game.OnRandomHappened(true);
            return pool[game.Random.Next(pool.Length)];
        }

        private static void Announce(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var discount = Cards.FromId("VAC_941e");
            // The engine retains the legacy id of HERO_07bp (DBF 300).
            new ReplaceHeroPower(Cards.FromId("CS2_056")).Process(g, c, s, null, stack);
            Generic.AddEnchantmentBlock(g, discount, (IPlayable)s, c.Hero.HeroPower);
            var hand = c.HandZone.ToArray();
            var deck = c.DeckZone.ToArray();
            Replace(hand, PoolDestination.Hand);
            Replace(deck, PoolDestination.Deck);

            void Replace(IPlayable[] cards, PoolDestination destination)
            {
                var pool = Cards.RandomPool(g, destination, s, c);
                var options = pool.WithoutSource(pool.All, s).Where(x => CardClassRules.IsClassCard(x, CardClass.WARLOCK)).ToArray();
                if (options.Length == 0) return;
                foreach (var old in cards.Where(p => !CardClassRules.IsClassCard(p.Card, CardClass.WARLOCK)))
                {
                    var next = Pick(g, options);
                    var replacement = destination == PoolDestination.Hand
                        ? HandProgressRules.TransformHeld(old, next)
                        : Generic.ChangeEntityBlock(c, old, next, true);
                    if (replacement != null) Generic.AddEnchantmentBlock(g, discount, (IPlayable)s, replacement);
                }
            }
        }

        // Ordered by printed token. The pair is unordered for transformation, but resolution follows the printed text.
        private enum School { Arcane = 1, Fire, Frost, Nature, Holy, Shadow, Fel }

        private static readonly (School First, School Second)[] Forms =
        {
            (School.Arcane, School.Fire), (School.Arcane, School.Frost), (School.Arcane, School.Nature),
            (School.Arcane, School.Holy), (School.Arcane, School.Shadow), (School.Arcane, School.Fel),
            (School.Fire, School.Frost), (School.Fire, School.Nature), (School.Fire, School.Holy),
            (School.Fire, School.Shadow), (School.Fire, School.Fel), (School.Nature, School.Frost),
            (School.Holy, School.Frost), (School.Shadow, School.Frost), (School.Fel, School.Frost),
            (School.Nature, School.Holy), (School.Nature, School.Shadow), (School.Nature, School.Fel),
            (School.Holy, School.Shadow), (School.Holy, School.Fel), (School.Fel, School.Shadow)
        };

        private static string FormId(int i) => i == 0 ? "VAC_449t" : "VAC_449t" + i;

        private static void RegisterCarress(Action<int, string, Action<Card>> add)
        {
            add(108964, "VAC_449", card => card.Power = new Power
            {
                HandEntryTask = new CustomTask((g, c, s, t, stack) =>
                {
                    s[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
                    s[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0;
                }),
                Trigger = new Trigger(TriggerType.PLAY_CARD)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] is >= 1 and <= 7),
                    SingleTask = new CustomTask(LearnSchool)
                }
            });
            add(111625, "VAC_449e1", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2), Effects.TauntEff)
            });
            for (int i = 0; i < Forms.Length; i++)
            {
                var (first, second) = Forms[i];
                add(111622 + i + (i >= 3 ? 1 : 0), FormId(i), card => card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(SchoolEffect(first), SchoolEffect(second))
                });
            }
        }

        private static void LearnSchool(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not IPlayable held || held.Zone != c.HandZone || t is not Spell) return;
            int school = t.Card[GameTag.SPELL_SCHOOL], previous = held[GameTag.TAG_SCRIPT_DATA_NUM_2];
            if (previous == school) return;
            if (previous == 0)
            {
                held[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                held[GameTag.TAG_SCRIPT_DATA_NUM_2] = school;
                return;
            }
            int index = Array.FindIndex(Forms, pair => pair == ((School)previous, (School)school)
                || pair == ((School)school, (School)previous));
            held[GameTag.TAG_SCRIPT_DATA_NUM_1] = held[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0;
            Generic.ChangeEntityBlock(c, held, Cards.FromId(FormId(index)), false);
        }

        private static ISimpleTask SchoolEffect(School school) => school switch
        {
            School.Arcane => new DrawTask(2),
            School.Fire => new DamageTask(6, EntityType.OP_HERO),
            School.Nature => new AddEnchantmentTask("VAC_449e1", EntityType.SOURCE),
            School.Holy => new HealTask(6, EntityType.HERO),
            School.Fel => new DamageTask(2, EntityType.OP_MINIONS),
            School.Frost or School.Shadow => new CustomTask((g, c, s, t, stack) =>
            {
                var live = c.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed && m.Health > 0).ToList();
                int count = school == School.Frost ? 3 : 2;
                while (count-- > 0 && live.Count > 0)
                {
                    var m = Pick(g, live.ToArray());
                    live.Remove(m);
                    if (school == School.Frost) g.Facts.Freeze(m, s);
                    else m.Destroy();
                }
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(school))
        };


        // The normal location cooldown advances even while the card is a minion. Count owner turns, including extra turns.
        private const GameTag LastCastleUse = (GameTag)43600;

        private static void RegisterCastle(Action<int, string, Action<Card>> add)
        {
            add(106449, "VAC_923", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    HandEntryTask = new CustomTask((g, c, s, t, stack) => s.NativeTags.Remove(LastCastleUse)),
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(BuildCastle)
                    }
                };
            });
            add(106450, "VAC_923t", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, p) => p is Minion && p.Controller == c,
                    Task = new CustomTask(UseCastle)
                }
            });
            add(106453, "VAC_923e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true }
            });
            add(106457, "VAC_923e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Rush) { UseScriptTag = true }
            });
        }

        private static void BuildCastle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion m || m.Zone != c.BoardZone || m.ToBeDestroyed || m.Health <= 0) return;
            int slot = m.ZonePosition;
            var location = (BoardObject)Entity.FromCard(c, Cards.FromId("VAC_923t"), new EntityData
            {
                [GameTag.DISPLAYED_CREATOR] = m.Id,
                [GameTag.TAG_SCRIPT_DATA_NUM_1] = m.AttackDamage,
                [GameTag.HEALTH] = m.Health
            });
            int elapsed = g.HistoryFacts.Query.TurnsTaken(c.Id) - m[LastCastleUse];
            if (m[LastCastleUse] > 0 && elapsed < 2)
            {
                if (elapsed == 0) location[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                location.IsExhausted = true;
                location[GameTag.EXHAUSTED] = 1;
            }
            c.SetasideZone.Add(c.BoardZone.Remove(m));
            c.BoardZone.Add(location, slot);
        }

        private static void UseCastle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not BoardObject location || t is not Minion target) return;
            int attack = location[GameTag.TAG_SCRIPT_DATA_NUM_1];
            Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_923e2"), location, target, attack, 1);
            // LocationRules spends the final charge itself. A transformed location is no longer on board.
            if (location.Durability <= 1 || location.Zone != c.BoardZone) return;
            int slot = location.ZonePosition, health = location.Durability - 1;
            c.SetasideZone.Add(c.BoardZone.Remove(location));
            var body = (Minion)Entity.FromCard(c, Cards.FromId("VAC_923"), new EntityData
            {
                [GameTag.DISPLAYED_CREATOR] = location.Id,
                [LastCastleUse] = g.HistoryFacts.Query.TurnsTaken(c.Id)
            });
            Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_923e"), location, body, attack, health);
            c.BoardZone.Add(body, slot, applyEntrySetters: false, transformedFrom: location);
        }
    }
}
