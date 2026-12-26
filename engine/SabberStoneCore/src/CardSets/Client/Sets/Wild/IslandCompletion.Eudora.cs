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
        // No t1 or t13 exists. The forged weapon and Beautiful Beast are results, never offers.
        private static readonly int[] LootDbfs =
        {
            111940, 111941, 111942, 111943, 111944, 111945, 111946, 111947, 111948, 111949, 111950,
            111951, 111952, 111953, 111954, 111955, 111956, 111957, 111958, 111959, 111960, 111961,
            111963, 111964, 111965, 111966, 113391, 113392
        };
        private static readonly string[] Loot = LootDbfs.Select((_, i) => "VAC_464t" + (i < 11 ? i + 2 : i + 3)).ToArray();
        private static readonly string[] Annoyances = { "ETC_109", "GVG_085", "BOT_911", "OG_145", "ETC_321" };

        private static void RegisterEudora(Action<int, string, Action<Card>> add)
        {
            add(109463, "VAC_464", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var quest = Cards.FromId("VAC_464t");
                    if (QuestRules.CanInstall(c, quest) && !c.SecretZone.ModernQuests.Any(q => q.Card.IsSameCardAs(quest)))
                        QuestRules.Install((Spell)Entity.FromCard(c, quest, new EntityData
                        {
                            [GameTag.ZONE] = (int)Zone.SECRET, [GameTag.DISPLAYED_CREATOR] = s.Id
                        }));
                })
            });
            add(112025, "VAC_464t", card => Dragons.DragonsModules.ConfigureSidequest(card, 3, DiscoverLoot,
                new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    OwnerCondition = new SelfCondition(p => p.Zone == p.Controller.SecretZone),
                    Condition = new SelfCondition(p => CardClassRules.IsFromAnotherClass(p.Card, p.Controller.HeroClass)),
                    SingleTask = new CustomTask((g, c, s, t, stack) => QuestRules.Advance((Spell)s))
                }));
            QuestRules.RegisterHandPair("VAC_464t29", "VAC_464t30", "VAC_464t31");
            add(114911, "VAC_464t31", card => card.Power = new Power
            {
                Trigger = WeaponTrigger(TriggerType.AFTER_ATTACK, new DamageTask(4, EntityType.ENEMIES))
            });
            add(116260, "VAC_464t27t", card => card.Power = new Power());
            for (int i = 0; i < Loot.Length; i++)
            {
                int number = i < 11 ? i + 2 : i + 3;
                add(LootDbfs[i], Loot[i], card => ConfigureLoot(number, card));
            }
        }

        // Eudora shares non-collectible tokens with the Onyxia's Lair treasures. Register after all
        // Wild modules so a definition supplied by their own set always wins.
        internal static void RegisterSharedLoot(Action<int, string, Action<Card>> register, IReadOnlyDictionary<int, string> modules)
        {
            void Token(int dbf, string id, Power power)
            {
                if (modules.TryGetValue(dbf, out string registered))
                {
                    if (!StringComparer.Ordinal.Equals(registered, id)) throw new InvalidOperationException(id);
                    return;
                }
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Power = power;
                });
            }

            Token(81861, "ONY_005ta5t", new Power()); // 1/1 Rush
            Token(80534, "ONY_005tb5t", new Power()); // 1/1 Rush, Poisonous, Reborn
            Token(75825, "ONY_005tb7e", new Power
            {
                DeathrattleTask = ComplexTask.Create(new RandomMinionTask(GameTag.RARITY, (int)Rarity.LEGENDARY),
                    new SummonTask())
            });
            Token(75792, "ONY_005ta2e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(4), Effects.TauntEff)
            });
            Token(81909, "ONY_005ta7e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)).WithScriptStats()
            });
            Token(81896, "ONY_005tb2e", new Power
            {
                Enchant = new Enchant(Effects.Rush, Effects.Windfury, new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1),
                    Effects.Lifesteal, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1), Effects.TauntEff, Effects.StealthEff)
            });
            Token(81907, "ONY_005tb8e", new Power { Enchant = new Enchant(Effects.SetAttackHealth(1)) });
            Token(81897, "ONY_005tb9e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            Token(82095, "ONY_005tc6e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });
        }

        private static void DiscoverLoot(Spell quest)
        {
            var c = quest.Controller;
            var pool = Loot.Select(Cards.FromId).ToArray();
            for (int i = 0; i < 2; i++)
            {
                var options = DiscoverTask.GetChoices(new[] { pool }, 3, c.Game.Random);
                Generic.CreateChoiceCards(c, quest, null, ChoiceType.GENERAL, ChoiceAction.HAND, options, null);
                var choice = c.Choice;
                while (choice.NextChoice != null) choice = choice.NextChoice;
                c.Game.Facts.MarkDiscover(choice);
            }
        }

        private static Trigger WeaponTrigger(TriggerType type, ISimpleTask task) => new Trigger(type)
        {
            TriggerSource = TriggerSource.HERO,
            OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
            SingleTask = task
        };

        private static void ConfigureLoot(int number, Card card)
        {
            if (number is 2 or 3 or 6 or 7 or 8 or 15 or 19 or 20 or 28 or 30)
            {
                var requirements = new Dictionary<PlayReq, int>
                {
                    [number is 6 or 8 ? PlayReq.REQ_TARGET_IF_AVAILABLE : PlayReq.REQ_TARGET_TO_PLAY] = 0,
                    [PlayReq.REQ_MINION_TARGET] = 0
                };
                if (number == 6) requirements[PlayReq.REQ_ENEMY_TARGET] = 0;
                if (number == 20) requirements[PlayReq.REQ_FRIENDLY_TARGET] = 0;
                if (number == 19) requirements[PlayReq.REQ_NUM_MINION_SLOTS] = 1;
                card.SetPlayRequirements(requirements);
            }
            if (number is 17 or 21 or 25)
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
            if (number is 11 or 24) card.ConsumesHistory = true;

            card.Power = number switch
            {
                2 => Play(new DestroyTask(EntityType.TARGET)),
                3 => Play(new AddEnchantmentTask("ONY_005ta2e", EntityType.TARGET)),
                4 => new Power { Trigger = WeaponTrigger(TriggerType.ATTACK, new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.CurrentEventData?.EventTarget is Minion m) m.Silence();
                })) },
                5 => Play(ComplexTask.Create(new DamageTask(8, EntityType.OP_HERO, true),
                    new CustomTask((g, c, s, t, stack) => g.Facts.Freeze(c.Opponent.Hero, s)))),
                6 => Play(new CustomTask(Bubba)),
                7 => Play(new CustomTask(HolyBook)),
                8 => Play(new CustomTask((g, c, s, t, stack) =>
                {
                    if (t is not Minion victim) return;
                    int attack = victim.AttackDamage, health = victim.Health;
                    victim.Destroy();
                    Generic.AddEnchantmentBlock(g, Cards.FromId("ONY_005ta7e"), (IPlayable)s, s, attack, health);
                })),
                9 => Play(ComplexTask.Create(new DrawTask(2), new ArmorTask(4))),
                10 => Play(new CustomTask((g, c, s, t, stack) =>
                {
                    var candidates = c.Opponent.HandZone.ToArray();
                    if (candidates.Length == 0) return;
                    Generic.Copy(c, s, Pick(g, candidates), Zone.HAND, initialize: p =>
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_536t2e"), (IPlayable)s, p));
                })),
                11 => new Power { Aura = new MultiAura(new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, SpellCount),
                    new AdaptiveEffect(GameTag.HEALTH, EffectOperator.ADD, SpellCount)) },
                12 => Play(new TransformMinionTask(EntityType.ALLMINIONS, 3)),
                14 => new Power { Aura = new Aura(AuraType.HERO, new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.ADD, 1)) },
                15 => Play(new AddEnchantmentTask("ONY_005tb2e", EntityType.TARGET)),
                16 => Play(ComplexTask.Create(new SilenceTask(EntityType.OP_MINIONS), new DestroyTask(EntityType.OP_MINIONS))),
                17 => Play(new SummonTask("ONY_005tb5t", 3)),
                18 => Play(new AddEnchantmentTask("ONY_005tb7e", EntityType.MINIONS)),
                19 => Play(new CustomTask((g, c, s, t, stack) =>
                {
                    if (t is not Minion m) return;
                    int slots = c.BoardZone.FreeSpace;
                    for (int i = 0; i < slots && !c.BoardZone.IsFull && m.Zone == m.Controller.BoardZone; i++)
                        Generic.Copy(c, s, m, Zone.PLAY, preserveBoardMinionState: true, initialize: p =>
                            Generic.AddEnchantmentBlock(g, Cards.FromId("ONY_005tb8e"), (IPlayable)s, p));
                })),
                20 => Play(ComplexTask.Create(new AddEnchantmentTask("ONY_005tb9e", EntityType.TARGET),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 2 && !c.BoardZone.IsFull && t?.Zone == c.BoardZone; i++)
                            Generic.Copy(c, s, t, Zone.PLAY, preserveBoardMinionState: true);
                    }))),
                21 => Play(new SummonTask("GVG_110t", 7)),
                22 => new Power { DeathrattleTask = new SummonTask("VAC_464t22", SummonSide.DEATHRATTLE) },
                23 => Play(SplitHits.Inline(3, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 8, true),
                    deathProcessing: true)),
                24 => new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Deaths().Count()),
                    PowerTask = new DamageTask(7, EntityType.ENEMIES, true)
                },
                25 => Play(new CustomTask((g, c, s, t, stack) =>
                {
                    int slots = c.BoardZone.FreeSpace;
                    for (int i = 0; i < slots && !c.BoardZone.IsFull; i++)
                        new SummonTask(Pick(g, Annoyances)).Process(g, c, s, null, stack);
                })),
                26 => new Power { Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!c.BoardZone.IsFull && s is Minion m && m.Zone == c.BoardZone && !m.ToBeDestroyed)
                            Generic.Copy(c, s, m, Zone.PLAY, preserveBoardMinionState: true);
                    })
                }},
                27 => new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.CurrentEventData?.EventTarget is Minion && s is Minion m && m.Zone == c.BoardZone
                            && !m.ToBeDestroyed && m.Health > 0)
                            Generic.ChangeEntityBlock(c, m, Cards.FromId("VAC_464t27t"), true);
                    })
                }},
                28 => Play(new CustomTask((g, c, s, t, stack) =>
                {
                    if (t is not Minion victim) return;
                    int health = victim.Health;
                    victim.Destroy();
                    new HealTask(health, EntityType.HERO).Process(g, c, s, t, stack);
                })),
                29 => new Power(), // Unmodified 2/2 weapon. The pair is consumed on hand entry.
                30 => Play(new AddEnchantmentTask("ONY_005tc6e", EntityType.TARGET)),
                _ => throw new ArgumentOutOfRangeException(nameof(number))
            };

            static Power Play(ISimpleTask task) => new Power { PowerTask = task };
        }

        private static int SpellCount(IPlayable p) => p.Game.HistoryFacts.Query.Casts().Count(f =>
            f.ControllerId == p.Controller.Id && f.Outcome == HistoryCastOutcome.Completed &&
            f.CasterKind is HistoryCastKind.Player or HistoryCastKind.Repeat);

        private static void HolyBook(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion m) return;
            var card = m.Card;
            m.Silence();
            m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            if (c.BoardZone.IsFull) return;
            var copy = (Minion)Entity.FromCard(c, card);
            Generic.AddEnchantmentBlock(g, Cards.FromId("GILA_804e"), (IPlayable)s, copy);
            Generic.SummonBlock(g, copy, -1, s);
        }

        private static void Bubba(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var hounds = new List<Minion>();
            for (int i = 0; i < 6 && !c.BoardZone.IsFull; i++)
            {
                var hound = (Minion)Entity.FromCard(c, Cards.FromId("ONY_005ta5t"));
                Generic.SummonBlock(g, hound, -1, s);
                hounds.Add(hound);
            }
            if (t is not Minion victim) return;
            foreach (var hound in hounds)
            {
                if (victim.Zone != c.Opponent.BoardZone || victim.ToBeDestroyed || victim.Health <= 0) break;
                if (hound.Zone == c.BoardZone && !hound.ToBeDestroyed) PastColossalCombat.Force(hound, victim);
            }
        }
    }
}
