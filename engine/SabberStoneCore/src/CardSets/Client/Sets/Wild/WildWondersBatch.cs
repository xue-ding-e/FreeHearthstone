using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// WONDERS (set 1898) remakes and new cards, from the pinned 37.2.0.258741 catalog.
    /// Most are new takes on the classic Wild cards (Mana Wyrm, Lay on Hands, C'Thun, Jade Golem,
    /// Inspire, Imposters...), so the scripts adapt the existing engine rules for the new printings
    /// instead of copying old card ids. Registered by <see cref="WildModules"/> as Wild effect modules;
    /// newer cards stay out of the frozen legacy random pools.
    /// </summary>
    internal static class WildWondersBatch
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Power power, Action<Card> configure = null)
            {
                register(dbf, id, card =>
                {
                    card.Power = power;
                    configure?.Invoke(card);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                });
            }

            Add(102722, "WON_010e", new Power { Enchant = new Enchant(Effects.Health_N(5)) });
            Add(102500, "WON_010", new Power
            {
                PowerTask = ComplexTask.Create(
                    new RitualTask(),
                    new ConditionTask(EntityType.SOURCE, LegacyPoweredUpRules.CthunAttackTen),
                    new FlagTask(true, new AddEnchantmentTask("WON_010e", EntityType.SOURCE)))
            });

            Add(102530, "WON_011", new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (g.HistoricalCardReplay)
                    {
                        new MoveToDeck(EntityType.SOURCE).Process(g, c, s, t, stack);
                        return;
                    }
                    if (c.BoardZone.IsFull) return;
                    var dormant = (Minion)Entity.FromCard(c, Cards.FromId("WON_011"));
                    DormantRules.PrepareConditionalEntry(dormant);
                    Generic.SummonEntry(g, dormant, ((Minion)s).LastBoardPosition, s);
                })
            }, card =>
            {
                card.ConsumesHistory = true;
                card.Dormant = new DormantDefinition(new SelfCondition(source =>
                    source.Game.HistoryFacts.Query.Deaths().Where(f => f.Sequence > DormantRules.SleepCheckpoint(source)
                        && f.ControllerId == source.Controller.Id && f.DefinitionKnown && f.Definition.ReadDefinition().IsRace(Race.BEAST))
                        .Take(2).Count() == 2));
            });

            Add(102532, "WON_013", new Power
            {
                PowerTask = new AddCardTo("WON_013t", EntityType.HAND, 2),
                DeathrattleTask = new AddCardTo("WON_013t", EntityType.HAND, 2)
            });

            Add(102541, "WON_018", new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    SingleTask = ComplexTask.Create(
                        new ConditionTask(EntityType.EVENT_SOURCE, SelfCondition.IsStillInPlay),
                        new FlagTask(true, ComplexTask.Secret(
                            new DamageTask(6, EntityType.TARGET, true))))
                }
            });

            Add(102545, "WON_022", new Power
            {
                PowerTask = new AddEnchantmentTask("LOE_105e", EntityType.TARGET)
            }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            }));

            Add(102546, "WON_023", new Power
            {
                PowerTask = new AddEnchantmentTask("AT_061e", EntityType.CONTROLLER)
            });

            Add(102548, "WON_025", new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new DamageTask(1, EntityType.ENEMIES)
                }
            });

            Add(102554, "WON_029", new Power
            {
                Trigger = new Trigger(TriggerType.INSPIRE)
                {
                    SingleTask = new AddEnchantmentTask("AT_006e", EntityType.SOURCE)
                }
            });

            Add(102556, "WON_031", new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("NEW1_012o", EntityType.SOURCE)
                }
            });

            Add(102558, "WON_033", new Power
            {
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, new SelfCondition(p => LegacyPoweredUpRules.AnotherMech(p))),
                    new FlagTask(true, new CustomTask(RandomFireSpellToHand)))
            });

            Add(102560, "WON_035", new Power
            {
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsControllingRace(Race.MECHANICAL)),
                    new FlagTask(true, new EnqueueTask(6, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1))))
            });

            Add(102561, "WON_036", new Power
            {
                PowerTask = new CastRandomSpellTask(c => c.Cost >= 5)
            });

            Add(102562, "WON_037", new Power
            {
                PowerTask = new EnqueueTask(3, ComplexTask.Create(
                    new RandomCardTask(CardType.SPELL, CardClass.MAGE),
                    new AddStackTo(EntityType.HAND)))
            });

            Add(102563, "WON_038", new Power
            {
                TopdeckTask = ComplexTask.Create(
                    new IncludeTask(EntityType.ALL),
                    new FilterStackTask(SelfCondition.IsNotRace(Race.MECHANICAL)),
                    new DamageTask(2, EntityType.STACK))
            });

            Add(103177, "WON_041t", new Power
            {
                PowerTask = ComplexTask.Create(new EnqueueTask(2, RandomLegendaryMinionToHand)),
                TopdeckTask = ComplexTask.Create(new IncludeTask(EntityType.SOURCE), new PlayTask(PlayType.SPELL), new DrawTask())
            });
            Add(103178, "WON_041t2", new Power
            {
                PowerTask = ComplexTask.Create(
                    new IncludeTask(EntityType.MINIONS),
                    new AddEnchantmentTask("WON_041t2e", EntityType.STACK)),
                TopdeckTask = ComplexTask.Create(new IncludeTask(EntityType.SOURCE), new PlayTask(PlayType.SPELL), new DrawTask())
            });
            Add(103179, "WON_041t2e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });
            Add(103180, "WON_041t3", new Power
            {
                PowerTask = ComplexTask.Repeat(RandomSpellToHand, 2),
                TopdeckTask = ComplexTask.Create(new IncludeTask(EntityType.SOURCE), new PlayTask(PlayType.SPELL), new DrawTask())
            });
            Add(103181, "WON_041t4", new Power
            {
                PowerTask = new DamageTask(2, EntityType.ENEMIES),
                TopdeckTask = ComplexTask.Create(new IncludeTask(EntityType.SOURCE), new PlayTask(PlayType.SPELL), new DrawTask())
            });

            Add(102572, "WON_045", new Power
            {
                PowerTask = new DiscoverTask(DiscoverType.SPELL,
                    ComplexTask.Create(
                        new GetGameTagTask(GameTag.COST, EntityType.TARGET),
                        new HealNumberTask(EntityType.HERO)))
            });

            Add(102575, "WON_048", new Power
            {
                PowerTask = ComplexTask.Create(
                    new HealTask(8, EntityType.TARGET),
                    new DrawTask(count: 3))
            }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } }));

            Add(102738, "WON_056e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            Add(102590, "WON_056", new Power
            {
                PowerTask = new DiscoverTask(DiscoverType.DEATHRATTLE,
                    new AddEnchantmentTask("WON_056e", EntityType.TARGET))
            });

            Add(102591, "WON_057", new Power
            {
                PowerTask = ComplexTask.SummonRandomMinionThatDied()
            }, card => card.ConsumesHistory = true);

            Add(102592, "WON_058", new Power
            {
                PowerTask = BothHeroes(4),
                Trigger = new Trigger(TriggerType.INSPIRE) { SingleTask = BothHeroes(4) }
            });

            Add(102597, "WON_063", new Power
            {
                PowerTask = RandomLegendarySummon(),
                Trigger = new Trigger(TriggerType.INSPIRE) { SingleTask = RandomLegendarySummon() }
            });

            Add(102836, "WON_065e", new Power { Enchant = new Enchant(Effects.Health_N(1)) });
            Add(102600, "WON_065", new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    SingleTask = new AddEnchantmentTask("WON_065e", EntityType.TARGET)
                }
            });

            Add(102607, "WON_071", new Power
            {
                PowerTask = ComplexTask.Repeat(ComplexTask.AddRandomOpClassCardToHand, 3)
            });

            Add(102624, "WON_082", new Power
            {
                PowerTask = ComplexTask.Create(
                    new DamageTask(3, EntityType.TARGET, true),
                    ComplexTask.SummonJadeGolem(SummonSide.SPELL))
            }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } }));

            Add(102627, "WON_085", new Power
            {
                PowerTask = BuffTotems(),
                Trigger = new Trigger(TriggerType.INSPIRE) { SingleTask = BuffTotems() }
            });

            Add(102771, "WON_093e", new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)) });
            Add(102636, "WON_093", new Power
            {
                PowerTask = new AddEnchantmentTask("WON_093e", EntityType.TARGET)
            }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.DEMON }
            }));

            Add(102639, "WON_096", new Power
            {
                PowerTask = new DiscoverTask(DiscoverType.ONE_COST)
            });

            Add(102641, "WON_098", new Power
            {
                Trigger = new Trigger(TriggerType.DISCARD)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new SummonTask("WON_098")
                }
            });

            Add(102775, "WON_099e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) });
            Add(102642, "WON_099", new Power
            {
                Trigger = new Trigger(TriggerType.DISCARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("WON_099e", EntityType.SOURCE)
                }
            });

            Add(102780, "WON_110e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });
            Add(102654, "WON_110", new Power { PowerTask = new CustomTask(DrawTauntAndBuff) });

            Add(102842, "WON_117e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });
            Add(102661, "WON_117", new Power
            {
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.HERO, SelfCondition.IsAnyWeaponEquiped),
                    new FlagTask(true, ComplexTask.Create(
                        new IncludeTask(EntityType.HAND),
                        new IncludeTask(EntityType.DECK, null, true),
                        new FilterStackTask(SelfCondition.IsMinion),
                        new AddEnchantmentTask("WON_117e", EntityType.STACK))))
            });

            Add(102662, "WON_118", new Power
            {
                PowerTask = ComplexTask.SummonJadeGolem(SummonSide.SPELL)
            });

            Add(102796, "WON_124e", new Power { Enchant = new Enchant(Effects.TauntEff) });
            Add(102668, "WON_124", new Power
            {
                PowerTask = ComplexTask.Create(
                    new RitualTask(1),
                    new RitualTask(RitualTask.RitualType.Taunt))
            });

            Add(102669, "WON_125", new Power { PowerTask = new RitualTask(3) });

            Add(102674, "WON_130", new Power { PowerTask = new DiscoverTask(DiscoverType.MAGE_PRIEST_WARLOCK) });

            Add(102675, "WON_131", new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new RitualTask(1)
                }
            });

            Add(102680, "WON_135", new Power
            {
                PowerTask = ComplexTask.Create(
                    new GetGameTagTask(GameTag.ATK, EntityType.SOURCE),
                    new EnqueueNumberTask(ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1))),
                Trigger = new Trigger(TriggerType.ZONE)
                {
                    TriggerActivation = TriggerActivation.HAND_OR_PLAY,
                    TriggerSource = TriggerSource.SELF,
                    RemoveAfterTriggered = true,
                    FastExecution = true,
                    SingleTask = new CopyCthun()
                }
            });

            Add(102681, "WON_136", new Power
            {
                PowerTask = ComplexTask.SummonJadeGolem(SummonSide.RIGHT),
                DeathrattleTask = ComplexTask.SummonJadeGolem(SummonSide.DEATHRATTLE)
            });

            Add(102793, "WON_137e", new Power { Enchant = new Enchant(Effects.Attack_N(5), Effects.Health_N(5)) });
            Add(102682, "WON_137", new Power
            {
                PowerTask = ComplexTask.BuffRandomMinion(EntityType.HAND, "WON_137e")
            });

            Add(102797, "WON_138e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });
            Add(102684, "WON_138", new Power
            {
                DeathrattleTask = ComplexTask.BuffRandomMinion(EntityType.MINIONS, "WON_138e", SelfCondition.IsRace(Race.PIRATE))
            });

            Add(102685, "WON_139", new Power { PowerTask = new CustomTask(DrawMechDiscount) });

            Add(102798, "WON_140e", new Power
            {
                Enchant = new Enchant(Effects.ReduceCost(1), Effects.Attack_N(1), Effects.Health_N(1))
            });
            Add(102686, "WON_140", new Power
            {
                PowerTask = new CustomTask(DiscountAndBuffHandDragons)
            });

            Add(102823, "WON_142e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });
            Add(102688, "WON_142", new Power
            {
                PowerTask = MenagerieMug.Buff("WON_142e", 3)
            });

            Add(102993, "WON_300", new Power
            {
                PowerTask = new AddEnchantmentTask("CFM_752e", EntityType.TARGET)
            }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.BEAST }
            }));

            Add(102994, "WON_014s", new Power { PowerTask = new ManaCrystalEmptyTask(1) });
            Add(102996, "WON_014s2", new Power { PowerTask = new DrawTask() });

            Add(103194, "WON_304", new Power { PowerTask = new RitualTask(4) });

            Add(103216, "WON_313", new Power
            {
                Trigger = new Trigger(TriggerType.HEAL)
                {
                    SingleTask = new RitualTask(1)
                }
            });

            Add(103217, "WON_314", new Power
            {
                PowerTask = new AddEnchantmentTask("CFM_661e", EntityType.TARGET)
            }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            }));

            Add(103219, "WON_316", new Power
            {
                ComboTask = new AddEnchantmentTask("CS2_073e2", EntityType.SOURCE)
            });

            Add(103220, "WON_317", new Power
            {
                DeathrattleTask = ComplexTask.AddRandomOpClassCardToHand
            });

            Add(103221, "WON_318", new Power { InfoCardId = "AT_034e" });

            Add(103223, "WON_320", new Power
            {
                PowerTask = new RevealTask(
                    new HealTask(16, EntityType.TARGET),
                    new HealTask(8, EntityType.TARGET))
            }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } }));

            Add(103224, "WON_321", new Power
            {
                DeathrattleTask = new ReplaceHeroPower(Cards.FromId("AT_050t"))
            });

            Add(103225, "WON_322", new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.ALL_MINIONS,
                    SingleTask = new RitualTask(1)
                }
            });

            Add(103229, "WON_326", new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = ComplexTask.BuffRandomMinion(EntityType.HAND, "CFM_631e")
                }
            });

            Add(103234, "WON_331", new Power { PowerTask = new DiscoverTask(DiscoverType.HUNTER_PALADIN_WARRIOR) });
            Add(103235, "WON_332", new Power { PowerTask = new DiscoverTask(DiscoverType.DRUID_ROGUE_SHAMAN) });

            Add(103236, "WON_333", new Power
            {
                PowerTask = new DiscoverTask(CardType.MINION, CardClass.PALADIN,
                    afterDiscoverTask: new AddEnchantmentTask("OG_311e", EntityType.TARGET))
            });

            Add(103239, "WON_336", new Power
            {
                Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = SelfCondition.IsSpell,
                    FastExecution = true,
                    SingleTask = ComplexTask.Create(
                        new GetEventNumberTask(),
                        new HealNumberTask(EntityType.HERO))
                }
            });

            Add(103240, "WON_337", new Power
            {
                PowerTask = ComplexTask.Create(
                    new ArmorTask(4),
                    ComplexTask.SummonRandomMinion(GameTag.COST, 4))
            });

            Add(105562, "WON_340", new Power
            {
                DeathrattleTask = new AddCardTo("GAME_005", EntityType.HAND)
            });

            Add(105563, "WON_341", new Power
            {
                PowerTask = new DamageTask(25, EntityType.TARGET, true)
            }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            }));

            Add(105566, "WON_342", new Power
            {
                PowerTask = new CustomTask(ConvertEnemyMinion)
            }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                { PlayReq.REQ_ENEMY_TARGET, 0 }
            }));

            Add(105689, "WON_344e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            Add(105688, "WON_344", new Power { PowerTask = new CustomTask(Spellslinger) });

            Add(105693, "WON_345", new Power
            {
                DeathrattleTask = ComplexTask.Create(
                    new IncludeTask(EntityType.DECK),
                    new FilterStackTask(SelfCondition.IsMinion, SelfCondition.HasTaunt),
                    new RandomTask(1, EntityType.STACK),
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
                    new FlagTask(true, new RemoveFromDeck(EntityType.STACK)),
                    new FlagTask(true, new SummonTask()))
            });

            Add(106465, "WON_350", new Power
            {
                PowerTask = new DiscoverTask(DiscoverType.TAUNT,
                    afterDiscoverTask: new AddEnchantmentTask("CFM_940e", EntityType.TARGET))
            });

            // The pinned WON_365 row carries the boolean Spellpower marker (192=1) while its text is Spell Damage +2;
            // the remade Street Trickster replaces the original's +1, so set the printed amount the card text states.
            Add(106568, "WON_365", new Power(), card => card.SetPrintedSpellPower(2));

            Add(102981, "WON_162", new Power
            {
                // WON_162 is a continuous "Has +1 Attack for each other Beast you control", not the original
                // GVG_046 Battlecry, so it uses an adaptive Attack aura that re-evaluates as Beasts come and go.
                Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                    p => p.Controller.BoardZone.CountInteractable(m => m != p && m.Card.IsRace(Race.BEAST)))
            });

            // ------------------------------------------------ wave 2: mechanics and remakes

            // WON_014 Invigorate: Choose One - Gain an empty Mana Crystal; or Draw a card.
            ChooseOneOptions.Overrides["WON_014"] = new[] { "WON_014s", "WON_014s2" };
            Add(102537, "WON_014", new Power());

            // WON_302 Mire Keeper: the same two branches as the original printing.
            ChooseOneOptions.Overrides["WON_302"] = new[] { "OG_202a", "OG_202b" };
            Add(103109, "WON_302", new Power());

            // WON_015 Cenarion Hold: next Choose One card this turn combines both effects.
            Add(102808, "WON_015e", new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.CHOOSE_BOTH, EffectOperator.ADD, 1))
                {
                    RemoveTrigger = (TriggerType.TURN_END, null),
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card.ChooseOne),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });
            Add(102538, "WON_015", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new AddEnchantmentTask("WON_015e", EntityType.CONTROLLER)
                }
            });

            // WON_026 / WON_039 / WON_077 Imposters: each turn in hand, transform into a random
            // minion of the printed Cost that gains the printed keyword.
            Add(102549, "WON_026", new Power { Trigger = ImposterTrigger(TriggerActivation.HAND, "WON_026", "WON_026e", 3, "WON_026e2") });
            Add(102810, "WON_026e", ImposterRecurrence("WON_026e", "WON_026e2", 3), card =>
            {
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
            });
            Add(106570, "WON_026e2", new Power { Enchant = new Enchant(new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)) });

            Add(102564, "WON_039", new Power { Trigger = ImposterTrigger(TriggerActivation.HAND, "WON_039", "WON_039e", 2, "WON_039e2") });
            Add(103106, "WON_039e", ImposterRecurrence("WON_039e", "WON_039e2", 2), card =>
            {
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
            });
            Add(103107, "WON_039e2", new Power { Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)) });

            Add(102614, "WON_077", new Power { Trigger = ImposterTrigger(TriggerActivation.HAND, "WON_077", "WON_077e", 4, "WON_077e2") });
            Add(103108, "WON_077e", ImposterRecurrence("WON_077e", "WON_077e2", 4), card =>
            {
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
            });
            Add(102812, "WON_077e2", new Power { Enchant = new Enchant(Effects.StealthEff) });

            // WON_027 Time-Lost Raptor: Echo; Battlecry: Adapt your Time-Lost Raptors.
            Add(102552, "WON_027", new Power
            {
                PowerTask = ComplexTask.Create(
                    new IncludeTask(EntityType.MINIONS),
                    new FilterStackTask(SelfCondition.IsCardId("WON_027")),
                    new ConditionTask(EntityType.STACK, SelfCondition.IsNotDead),
                    new FlagTask(true, new AdaptTask(EntityType.STACK)))
            });

            Add(102553, "WON_028", new Power { PowerTask = new CustomTask(TrialOfJormungars) });

            // WON_040 Disco at the End of Time: cast five random Secrets, destroy them next turn.
            Add(102819, "WON_040e", new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask(DiscoCleanup)
                }
            });
            Add(102567, "WON_040", new Power { PowerTask = new CustomTask(DiscoAtTheEndOfTime) });

            // WON_041 Chromie, Timehopper: visit one of the four Historical Epochs; shuffle the others.
            Add(102568, "WON_041", new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/WON_041/v1",
                    new DiscoverThenContinueTask("WON_041t", "WON_041t2", "WON_041t3", "WON_041t4"),
                    new CustomTask(VisitEpoch))
            });

            Add(102820, "WON_051e", new Power { Enchant = SabberStoneCore.Enchants.Enchants.AddAttackHealthScriptTag });
            Add(102578, "WON_051", new Power { PowerTask = new CustomTask(TimelessBlessing) });

            Add(102579, "WON_052", new Power
            {
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, new SelfCondition(p => p is Minion m && m.AttackDamage >= 5)),
                    new FlagTask(true, new SummonCopyTask(EntityType.SOURCE)))
            });

            // WON_053 Runi, Time Explorer and the seven FUTURE locations she can Discover.
            Add(102580, "WON_053", new Power { PowerTask = new CustomTask(RuniDiscover) });
            Add(102581, "WON_053t", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = new CustomTask(OutskirtsOfLordaeron)
                }
            });
            Add(102824, "WON_053t2e", new Power { Enchant = new Enchant(Effects.Charge) });
            Add(102582, "WON_053t2", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new CustomTask(WindRiderRoost)
                }
            });
            Add(106236, "WON_053t3e", NextBattlecryTwice());
            Add(103096, "WON_053te", NextBattlecryTwice());
            Add(102583, "WON_053t3", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new AddEnchantmentTask("WON_053t3e", EntityType.CONTROLLER)
                }
            });
            Add(102584, "WON_053t4", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = ComplexTask.Repeat(SpecificTask.CastRandomSecret(CardClass.PALADIN), 3)
                }
            });
            Add(102826, "WON_053t5e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) });
            Add(102585, "WON_053t5", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new CustomTask(ValdrakkenDragons)
                }
            });
            Add(102586, "WON_053t6", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new CustomTask(RuinsOfKorune)
                }
            });
            Add(102829, "WON_053t7e", new Power
            {
                Enchant = new Enchant(Effects.Health_N(3), Effects.TauntEff, new Effect(GameTag.CANT_ATTACK, EffectOperator.SET, 1))
            });
            Add(102587, "WON_053t7", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (ctl, target) => target is Minion m && m.Controller == ctl,
                    Task = new CustomTask(TempleOfEarth)
                }
            });

            // WON_064 Shadow Word: Forbid: Tradeable; Corrupt becomes the all-minions version.
            Add(102598, "WON_064", new Power
            {
                PowerTask = new DestroyTask(EntityType.TARGET),
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(CorruptShadowWordForbid)
                }
            }, card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                // "Destroy a 4-Attack minion": the combined MIN/MAX attack PlayReqs share one multicast TargetingPredicate
                // whose result is the last predicate only, so use a single source predicate over the current Attack.
                card.SourceTargetingPredicate = (source, target) => target is ICharacter ch && ch.AttackDamage == 4;
            });
            Add(102599, "WON_064ts", new Power
            {
                PowerTask = ComplexTask.Create(
                    new IncludeTask(EntityType.ALLMINIONS),
                    new FilterStackTask(new SelfCondition(p => p is ICharacter ch && ch.AttackDamage == 4)),
                    new DestroyTask(EntityType.STACK))
            });

            // WON_066 Murozond, Thief of Time.
            Add(102601, "WON_066", new Power
            {
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsNoDupeInDeck),
                    new FlagTask(true, new DiscoverTask(DiscoverType.DRAGON, new CustomTask(MurozondDamage))))
            });

            // WON_078 Jade Telegram: look at three cards in the opponent's hand, shuffle one into their deck.
            Add(102617, "WON_078", new Power
            {
                // A spell must use the spell decision recipe so a hand play suspends for the player's choice.
                PowerTask = new DecisionSpellTask("wild/WON_078/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.EnemyHand, count: 3),
                    new CustomTask(ShuffleChosenIntoOpponentDeck),
                    ComplexTask.SummonJadeGolem(SummonSide.SPELL))
            });

            // WON_079 The Scarab Lord: Gong for the opponent; Combo: Rush.
            Add(102620, "WON_079t", new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask(FillEnemyBoardWithScarabs)
                }
            });
            Add(102621, "WON_079t2", new Power());
            Add(102618, "WON_079", new Power
            {
                PowerTask = new CustomTask(SummonScarabGongForOpponent),
                ComboTask = new CustomTask(GrantRush)
            });

            // WON_090 Pebbly Page: draw an Overload card; no Overload this turn.
            Add(102900, "WON_090e", new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });
            Add(102632, "WON_090", new Power
            {
                PowerTask = ComplexTask.Create(
                    new CustomTask((g, c, s, t, stack) => c.OverloadOwed = 0),
                    ComplexTask.DrawFromDeck(1, new SelfCondition(p => p.Card.HasOverload)),
                    new AddEnchantmentTask("WON_090e", EntityType.CONTROLLER))
            });

            // CS2_058 Strength Totem: a Legacy basic-Totem token missing from the pinned facts file (see
            // LegacyTokenDefinitions). At the end of your turn, give another friendly minion +1 Attack.
            Add(62320, "CS2_058", new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = ComplexTask.BuffRandomMinion(EntityType.MINIONS_NOSOURCE, "CS2_058e")
                }
            });
            Add(62321, "CS2_058e", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            // WON_091 Totally Totems: 4-mana Shaman Epic spell with Overload (1). Summon the five Totems that
            // have ever been in Totemic Call's basic pool: Healing, Searing, Stoneclaw, Strength and Wrath of Air.
            // Other basic-Totem generators keep using the four-totem Cards.BasicTotems pool (wiki note).
            Add(102633, "WON_091", new Power
            {
                PowerTask = ComplexTask.Create(
                    new SummonTask("NEW1_009", SummonSide.SPELL),
                    new SummonTask("CS2_050", SummonSide.SPELL),
                    new SummonTask("CS2_051", SummonSide.SPELL),
                    new SummonTask("CS2_058", SummonSide.SPELL),
                    new SummonTask("CS2_052", SummonSide.SPELL))
            });

            // WON_092h Al'Akir, the Winds of Time (Hero card) and his hero power.
            Add(102901, "WON_092e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), Effects.Windfury) { IsOneTurnEffect = true }
            });
            Add(102635, "WON_092p", new Power
            {
                PowerTask = ComplexTask.Create(
                    new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.HERO),
                    new AddEnchantmentTask("WON_092e", EntityType.HERO))
            });
            Add(102634, "WON_092h", new Power { PowerTask = new CustomTask(AlAkirDrawKeywords) });

            // WON_095 Darkbomb: deal 3; if it dies, draw a Shadow spell.
            Add(102638, "WON_095", new Power { PowerTask = new CustomTask(Darkbomb) }, card =>
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } }));

            // WON_104 Witch of the Arch-Thief.
            Add(102647, "WON_104", new Power { PowerTask = new CustomTask(WitchOfTheArchThief) });

            // WON_105 Cho'gall: return every card discarded this game to hand; they cost Health.
            Add(102841, "WON_105e", new Power());
            Add(102648, "WON_105", new Power { PowerTask = new CustomTask(ChoGall) });

            // WON_115 Blast from the Past.
            Add(102659, "WON_115", new Power
            {
                PowerTask = ComplexTask.Create(
                    new CustomTask(AddRandomSpareParts),
                    new SummonTask("GVG_110t", 2, SummonSide.SPELL),
                    new AddCardTo("BOT_511t", EntityType.OP_DECK))
            });

            // WON_116 Ivory Rook: Discover a Taunt minion; gain Armor equal to its Cost.
            Add(102660, "WON_116", new Power
            {
                PowerTask = new DiscoverTask(DiscoverType.TAUNT,
                    ComplexTask.Create(
                        new GetGameTagTask(GameTag.COST, EntityType.TARGET),
                        new ArmorTask()))
            });

            // WON_144 Eyestalk of C'Thun: the C'Thun gain hook lives in RitualTask.
            Add(102690, "WON_144", new Power());

            // WON_146 Soridormi: Dormant for 2 turns; on awaken, Dragons in hand cost (4) less.
            Add(103085, "WON_146e", new Power());
            Add(102692, "WON_146", new Power(), card => card.Dormant = new DormantDefinition(2, "WON_146e",
                onAwaken: new CustomTask(DiscountDragonsInHand)));
        }

        // ---------------------------------------------------------------- shared scripts

        private static ISimpleTask BothHeroes(int amount) => ComplexTask.Create(
            new DamageTask(amount, EntityType.OP_HERO),
            new DamageTask(amount, EntityType.HERO));

        private static ISimpleTask RandomLegendarySummon() => ComplexTask.Create(
            new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
            new FlagTask(true, ComplexTask.Create(
                new RandomMinionTask(GameTag.RARITY, (int)Rarity.LEGENDARY),
                new SummonTask())));

        private static ISimpleTask BuffTotems() => ComplexTask.Create(
            new IncludeTask(EntityType.MINIONS),
            new FilterStackTask(SelfCondition.IsRace(Race.TOTEM)),
            new AddEnchantmentTask("AT_049e", EntityType.STACK));

        private static ISimpleTask RandomLegendaryMinionToHand => ComplexTask.Create(
            new RandomMinionTask(GameTag.RARITY, (int)Rarity.LEGENDARY),
            new AddStackTo(EntityType.HAND));

        private static ISimpleTask RandomSpellToHand => ComplexTask.Create(
            new RandomCardTask(CardType.SPELL, CardClass.INVALID),
            new AddStackTo(EntityType.HAND));

        private static void RandomFireSpellToHand(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.All.Where(c => c.Type == CardType.SPELL &&
                c[GameTag.SPELL_SCHOOL] == 2).ToArray(), source).ToArray();
            if (candidates.Length == 0) return;
            game.OnRandomHappened(true);
            var spell = Entity.FromCard(controller, candidates.Choose(game.Random));
            spell[GameTag.DISPLAYED_CREATOR] = source.Id;
            Generic.AddHandPhase(controller, spell);
        }

        private static void DrawTauntAndBuff(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var candidates = controller.DeckZone.OfType<Minion>()
                .Where(m => SelfCondition.HasTaunt.Eval(m)).ToArray();
            if (candidates.Length == 0) return;
            Minion chosen;
            if (candidates.Length == 1) chosen = candidates[0];
            else
            {
                game.OnRandomHappened(true);
                chosen = candidates[game.Random.Next(candidates.Length)];
            }
            IPlayable drawn = Generic.Draw(controller, chosen);
            if (drawn != null && drawn.Zone == controller.HandZone)
                Generic.AddEnchantmentBlock(game, Cards.FromId("WON_110e"), (IPlayable)source, drawn);
        }

        private static void DrawMechDiscount(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var candidates = controller.DeckZone.OfType<Minion>()
                .Where(m => m.IsRace(Race.MECHANICAL)).ToArray();
            if (candidates.Length == 0) return;
            Minion chosen;
            if (candidates.Length == 1) chosen = candidates[0];
            else
            {
                game.OnRandomHappened(true);
                chosen = candidates[game.Random.Next(candidates.Length)];
            }
            IPlayable drawn = Generic.Draw(controller, chosen);
            if (drawn is Playable playable && drawn.Zone == controller.HandZone)
                CostRules.AddModifier(playable, EffectOperator.SUB, 2);
        }

        private static void ConvertEnemyMinion(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            if (!(target is Minion) || target.Zone != controller.Opponent.BoardZone) return;
            Generic.Copy(in controller, in source, in target, Zone.HAND, initialize: copy =>
            {
                if (copy is Playable playable) CostRules.AddModifier(playable, EffectOperator.SET, 1);
            });
        }

        private static void Spellslinger(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.All.Where(c => c.Type == CardType.SPELL).ToArray(), source).ToArray();
            if (candidates.Length == 0) return;
            game.OnRandomHappened(true);
            var mine = Entity.FromCard(controller, candidates[game.Random.Next(candidates.Length)]);
            mine[GameTag.DISPLAYED_CREATOR] = source.Id;
            Generic.AddHandPhase(controller, mine);
            if (mine.Zone == controller.HandZone)
                Generic.AddEnchantmentBlock(game, Cards.FromId("WON_344e"), (IPlayable)source, mine);
            game.OnRandomHappened(true);
            var theirs = Entity.FromCard(controller.Opponent, candidates[game.Random.Next(candidates.Length)]);
            theirs[GameTag.DISPLAYED_CREATOR] = source.Id;
            Generic.AddHandPhase(controller.Opponent, theirs);
        }

        // ---------------------------------------------------------------- imposters

        private static Trigger ImposterTrigger(TriggerActivation activation, string selfId, string shiftingId,
            int cost, string keywordId) => new Trigger(TriggerType.TURN_START)
        {
            TriggerActivation = activation,
            Condition = new SelfCondition(e => e is Enchantment || e.AppliedEnchantments?.Any(a => a.Card.Id == shiftingId) != true),
            SingleTask = new CustomTask((g, c, s, t, stack) => TransformImposter(g, c, s, stack, selfId, shiftingId, cost, keywordId))
        };

        private static Power ImposterRecurrence(string shiftingId, string keywordId, int cost) => new Power
        {
            RetainInHeldForm = true,
            Enchant = new Enchant(GameTag.SHIFTING_MINION, EffectOperator.SET, 1),
            Trigger = ImposterTrigger(TriggerActivation.PLAY, null, shiftingId, cost, keywordId)
        };

        private static void TransformImposter(Game game, Controller controller, IEntity source, TaskStack stack,
            string selfId, string shiftingId, int cost, string keywordId)
        {
            var actor = source as Enchantment;
            var held = actor == null ? source as IPlayable : actor.Target as IPlayable;
            if (held == null || held.Zone != controller.HandZone) return;
            if (actor == null && held.Card.Id != selfId) return;
            var candidates = RandomCardTask.GetCardList(held, CardType.MINION, controller: controller)
                .Where(x => x.Cost == cost).ToArray();
            if (candidates.Length == 0) return;
            game.OnRandomHappened(true);
            var definition = candidates[game.Random.Next(candidates.Length)];
            var result = HandProgressRules.TransformHeld(held, definition, actor);
            if (result == null) return;
            if (actor == null) HandProgressRules.EnrollHeldForm(result, shiftingId);
            Generic.AddEnchantmentBlock(game, Cards.FromId(keywordId), result, result);
        }

        // ---------------------------------------------------------------- WON_027 / WON_028

        private static void TrialOfJormungars(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var candidates = controller.DeckZone.OfType<Minion>()
                .Where(m => m.Card.IsRace(Race.BEAST) && m.Cost <= 3).ToList();
            int count = Math.Min(2, candidates.Count);
            for (int i = 0; i < count; i++)
            {
                if (controller.BoardZone.IsFull) break;
                int index = candidates.Count == 1 ? 0 : game.Random.Next(candidates.Count);
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var chosen = candidates[index];
                candidates.RemoveAt(index);
                var copy = (Minion)Entity.FromCard(controller, chosen.Card);
                Generic.SummonBlock(game, copy, -1, source);
            }
            game.DeathProcessingAndAuraUpdate();
        }

        // ---------------------------------------------------------------- WON_040

        private static void DiscoAtTheEndOfTime(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            for (int i = 0; i < 5; i++)
            {
                if (controller.SecretZone.IsFull) break;
                var pool = Cards.RandomPool(game, PoolDestination.Other, source, controller);
                var candidates = pool.All.Where(card => card.IsSecret && card.Implemented &&
                    !controller.SecretZone.HasSameCard(card)).ToArray();
                if (candidates.Length == 0) break;
                game.OnRandomHappened(true);
                var spell = (Spell)Entity.FromCard(controller, candidates[game.Random.Next(candidates.Length)]);
                Generic.AddEnchantmentBlock(game, Cards.FromId("WON_040e"), (IPlayable)source, spell);
                Generic.CastSpell(controller, game, spell, null, 0);
            }
        }

        private static void DiscoCleanup(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var actor = source as Enchantment;
            var secret = actor?.Target as Spell;
            if (secret != null && secret.Zone == controller.SecretZone)
                controller.GraveyardZone.Add(controller.SecretZone.Remove(secret));
            actor?.Remove();
        }

        // ---------------------------------------------------------------- WON_041

        private static readonly string[] Epochs = { "WON_041t", "WON_041t2", "WON_041t3", "WON_041t4" };

        private static void VisitEpoch(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            string id = chosen.Card.Id;
            switch (id)
            {
                case "WON_041t":
                    new EnqueueTask(2, RandomLegendaryMinionToHand).Process(game, controller, source, target, stack);
                    break;
                case "WON_041t2":
                    ComplexTask.Create(
                        new IncludeTask(EntityType.MINIONS),
                        new AddEnchantmentTask("WON_041t2e", EntityType.STACK))
                        .Process(game, controller, source, target, stack);
                    break;
                case "WON_041t3":
                    ComplexTask.Repeat(RandomSpellToHand, 2).Process(game, controller, source, target, stack);
                    break;
                case "WON_041t4":
                    new DamageTask(2, EntityType.ENEMIES).Process(game, controller, source, target, stack);
                    break;
                default:
                    return;
            }
            game.DeathProcessingAndAuraUpdate();
            foreach (string other in Epochs.Where(e => e != id))
                new AddCardTo(other, EntityType.DECK).Process(game, controller, source, target, stack);
        }

        // ---------------------------------------------------------------- WON_051 / WON_052

        private static void TimelessBlessing(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var remaining = controller.HandZone.OfType<Minion>().ToList();
            var chosen = new List<Minion>(4);
            while (chosen.Count < 4 && remaining.Count > 0)
            {
                int index = remaining.Count == 1 ? 0 : game.Random.Next(remaining.Count);
                if (remaining.Count > 1) game.OnRandomHappened(true);
                chosen.Add(remaining[index]);
                remaining.RemoveAt(index);
            }
            int[] amounts = { 4, 3, 2, 1 };
            for (int i = 0; i < chosen.Count; i++)
                Generic.AddEnchantmentBlock(game, Cards.FromId("WON_051e"), (IPlayable)source, chosen[i], amounts[i], amounts[i]);
        }

        // ---------------------------------------------------------------- WON_053

        private static readonly string[] FutureLocations =
        {
            "WON_053t", "WON_053t2", "WON_053t3", "WON_053t4", "WON_053t5", "WON_053t6", "WON_053t7"
        };

        private static void RuniDiscover(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            game.OnRandomHappened(true);
            Card[] picks = FutureLocations.Select(Cards.FromId).ToArray().ChooseNElements(3, game.Random);
            Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND, picks, null);
        }

        private static void OutskirtsOfLordaeron(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            if (!(target is Minion chosen)) return;
            int attack = chosen.AttackDamage;
            var victims = controller.BoardZone.GetAll().Concat(controller.Opponent.BoardZone.GetAll())
                .Where(m => m != chosen && !m.Untouchable && m.AttackDamage < attack).ToArray();
            foreach (Minion victim in victims) victim.Destroy();
            game.DeathProcessingAndAuraUpdate();
        }

        private static void WindRiderRoost(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            var candidates = pool.WithoutSource(pool.All.Where(card => card.Type == CardType.MINION && card.Cost == 3)
                .ToArray(), source).ToArray();
            if (candidates.Length == 0) return;
            game.OnRandomHappened(true);
            var minion = (Minion)Entity.FromCard(controller, candidates[game.Random.Next(candidates.Length)]);
            Generic.AddEnchantmentBlock(game, Cards.FromId("WON_053t2e"), (IPlayable)source, minion);
            Generic.SummonBlock(game, minion, -1, source);
            game.DeathProcessingAndAuraUpdate();
        }

        private static Power NextBattlecryTwice() => new Power
        {
            Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_BATTLECRIES_BASE, EffectOperator.SET, 1))
            {
                RemoveTrigger = (TriggerType.TURN_END, null),
            },
            Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p.Card[GameTag.BATTLECRY] == 1),
                SingleTask = RemoveEnchantmentTask.Task
            }
        };

        private static void ValdrakkenDragons(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            for (int i = 0; i < 2; i++)
            {
                var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
                var candidates = pool.WithoutSource(pool.All.Where(card => card.Type == CardType.MINION &&
                    card.IsRace(Race.DRAGON)).ToArray(), source).ToArray();
                if (candidates.Length == 0) break;
                game.OnRandomHappened(true);
                var dragon = Entity.FromCard(controller, candidates[game.Random.Next(candidates.Length)]);
                dragon[GameTag.DISPLAYED_CREATOR] = source.Id;
                Generic.AddHandPhase(controller, dragon);
                if (dragon.Zone == controller.HandZone)
                    Generic.AddEnchantmentBlock(game, Cards.FromId("WON_053t5e"), (IPlayable)source, dragon);
            }
        }

        private static void RuinsOfKorune(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            IPlayable first = Generic.Draw(controller);
            IPlayable second = Generic.Draw(controller);
            if (first is Playable a && second is Playable b && a.Zone == controller.HandZone && b.Zone == controller.HandZone)
            {
                int costA = a.Cost, costB = b.Cost;
                if (costA != costB)
                {
                    CostRules.AddModifier(a, EffectOperator.SET, costB);
                    CostRules.AddModifier(b, EffectOperator.SET, costA);
                }
            }
        }

        private static void TempleOfEarth(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            if (!(target is Minion chosen) || chosen.Controller != controller || controller.BoardZone.IsFull) return;
            Generic.Copy(controller, source, chosen, Zone.PLAY, initialize: copy =>
            {
                if (!(copy is Minion minion)) return;
                minion.BaseHealth += 3;
                minion.HasTaunt = true;
                minion.CantAttack = true;
            });
            game.DeathProcessingAndAuraUpdate();
        }

        // ---------------------------------------------------------------- WON_064

        private static void CorruptShadowWordForbid(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var held = source as IPlayable;
            var played = target as IPlayable ?? game.CurrentEventData?.EventSource as IPlayable;
            if (held == null || played == null || played == held || held.Card.Id != "WON_064") return;
            if (held.Zone != controller.HandZone || played.Controller != controller) return;
            if (played.Cost <= held.Cost) return;
            HandProgressRules.TransformHeld(held, Cards.FromId("WON_064ts"));
        }

        // ---------------------------------------------------------------- WON_066 / WON_078 / WON_079

        private static void MurozondDamage(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            int cost = target?.Cost ?? 0;
            if (cost <= 0) return;
            new DamageTask(cost, EntityType.ALLMINIONS_NOSOURCE).Process(game, controller, source, target, stack);
            game.DeathProcessingAndAuraUpdate();
        }

        private static void ShuffleChosenIntoOpponentDeck(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            // The suspended spell recipe hands the continuation the private offer proxy; follow its bound hand card.
            if (chosen != null && chosen.Zone == controller.SetasideZone &&
                game.IdEntityDic.TryGetValue(chosen[DiscoverRealRules.BoundEntity], out var real) && real is IPlayable bound)
                chosen = bound;
            if (chosen == null || chosen.Zone != controller.Opponent.HandZone) return;
            var moved = controller.Opponent.HandZone.Remove(chosen);
            moved.Reset();
            if (!Generic.ShuffleIntoDeck(controller.Opponent, (IPlayable)source, moved))
                controller.Opponent.GraveyardZone.Add(moved);
        }

        private static void FillEnemyBoardWithScarabs(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var owner = (source as IPlayable)?.Controller ?? controller;
            var enemy = owner.Opponent;
            while (!enemy.BoardZone.IsFull)
            {
                var scarab = (Minion)Entity.FromCard(enemy, Cards.FromId("WON_079t2"));
                Generic.SummonBlock(game, scarab, -1, source);
                game.DeathProcessingAndAuraUpdate();
            }
        }

        private static void SummonScarabGongForOpponent(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            if (controller.Opponent.BoardZone.IsFull) return;
            var gong = (Minion)Entity.FromCard(controller.Opponent, Cards.FromId("WON_079t"));
            Generic.SummonBlock(game, gong, -1, source);
            game.DeathProcessingAndAuraUpdate();
        }

        private static void GrantRush(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            if (!(source is Minion minion) || minion.Zone != controller.BoardZone) return;
            minion[GameTag.RUSH] = 1;
            new Effect(GameTag.RUSH, EffectOperator.SET, 1).ApplyTo(minion);
        }

        // ---------------------------------------------------------------- WON_092h / WON_095 / WON_104 / WON_105

        private static void AlAkirDrawKeywords(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            foreach (var tag in new[] { GameTag.CHARGE, GameTag.DIVINE_SHIELD, GameTag.TAUNT, GameTag.WINDFURY })
            {
                SelfCondition condition = SelfCondition.IsTagValue(tag, 1);
                var candidates = controller.DeckZone.OfType<Minion>().Where(m => condition.Eval(m)).ToArray();
                if (candidates.Length == 0) continue;
                game.OnRandomHappened(true);
                Generic.Draw(controller, candidates[game.Random.Next(candidates.Length)]);
            }
        }

        private static void Darkbomb(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            if (!(target is ICharacter victim)) return;
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            bool died = victim is Hero hero ? hero.Health <= 0 : victim.IsDead || victim.ToBeDestroyed;
            if (!died) return;
            game.DeathProcessingAndAuraUpdate();
            if (game.State == State.COMPLETE) return;
            ComplexTask.DrawFromDeck(1, new SelfCondition(p => p.Card.Type == CardType.SPELL &&
                p.Card[GameTag.SPELL_SCHOOL] == 6)).Process(game, controller, source, target, stack);
        }

        private static void WitchOfTheArchThief(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            do
            {
                if (controller.BoardZone.IsFull) break;
                var voidwalker = (Minion)Entity.FromCard(controller, Cards.FromId("CS2_065"));
                Generic.SummonBlock(game, voidwalker, -1, source);
                game.DeathProcessingAndAuraUpdate();
            }
            while (controller.Opponent.BoardZone.CountExceptUntouchables > controller.BoardZone.CountExceptUntouchables);
        }

        private static void ChoGall(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (int id in controller.DiscardedEntities.Distinct().ToArray())
            {
                if (!game.IdEntityDic.TryGetValue(id, out var entity) || !(entity is IPlayable card)) continue;
                if (card.Zone != controller.GraveyardZone) continue;
                var moved = controller.GraveyardZone.Remove(card);
                moved.Reset();
                Generic.AddHandPhase(controller, moved);
                if (moved.Zone == controller.HandZone)
                {
                    var actor = Enchantment.GetInstance(controller, (IPlayable)source, moved, Cards.FromId("WON_105e"));
                    CostRules.AddPaymentOverride((Playable)moved, CostPaymentKind.Health, enchantmentId: actor.Id);
                }
            }
        }

        // ---------------------------------------------------------------- WON_115 / WON_146

        private static readonly string[] SpareParts =
        {
            "PART_001", "PART_002", "PART_003", "PART_004", "PART_005", "PART_006", "PART_007"
        };

        private static void AddRandomSpareParts(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            for (int i = 0; i < 2; i++)
            {
                game.OnRandomHappened(true);
                var part = Entity.FromCard(controller, Cards.FromId(SpareParts[game.Random.Next(SpareParts.Length)]));
                part[GameTag.DISPLAYED_CREATOR] = source.Id;
                Generic.AddHandPhase(controller, part);
            }
        }

        private static void DiscountDragonsInHand(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            foreach (var dragon in controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DRAGON)).ToArray())
                if (dragon is Playable playable)
                    CostRules.AddModifier(playable, EffectOperator.SUB, 4);
        }

        // "Give" Fire Emissary: every other Dragon in hand gets the WON_140e discount + stats enchantment.
        private static void DiscountAndBuffHandDragons(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            foreach (var dragon in controller.HandZone.OfType<Minion>().ToArray())
            {
                if (ReferenceEquals(dragon, source) || !dragon.Card.IsRace(Race.DRAGON)) continue;
                Generic.AddEnchantmentBlock(game, Cards.FromId("WON_140e"), (IPlayable)source, dragon);
            }
        }
    }
}
