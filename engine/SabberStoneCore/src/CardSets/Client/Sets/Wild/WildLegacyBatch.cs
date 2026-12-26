using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// LEGACY / CORE_HIDDEN legacy-batch scripts. These printings are the Wild home of the 2021 Core reserve set
    /// (CS3_*), the March of the Lich King cards that rotated into CORE_HIDDEN (RLK_*, TTN_908), the Classic
    /// records (BT_*, EX1_*), the Warcraft Rumble classics (TOY_*), and the neutral Legacy era cards
    /// (WON_113 Champions of Azeroth, WON_145 Avatar of Hearthstone). Most have a CORE_HIDDEN original and a
    /// LEGACY reprint (LEG_*); both DBFs share one script. The Death Knight cards live in
    /// <see cref="WildLegacyDeathKnight"/>; the iconic dragons, Aegwynn and Ysera live in
    /// <see cref="WildLegacyDragons"/>.
    /// </summary>
    internal static class WildLegacyBatch
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            void Twin(int dbf, string id, int twinDbf, string twinId, Action<Card> configure = null)
            {
                Add(dbf, id, configure);
                Add(twinDbf, twinId, configure);
            }

            // ============================================================ DEMON HUNTER

            // BT_036 Coordinated Strike — 3-mana spell: Summon three 1/1 Illidari with Rush.
            // The token BT_036t is already registered by WildDemonHunterCards (BT_173 Command the Illidari).
            Add(56792, "BT_036", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
                card.Power = new Power { PowerTask = new SummonTask("BT_036t", 3) };
            });

            // BT_142 Shadowhoof Slayer — 1-mana 1/2 Demon: Battlecry: Give your hero +1 Attack this turn.
            Add(56806, "BT_142", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("BT_142e", EntityType.HERO) });
            Add(56839, "BT_142e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true } });

            // BT_323 Sightless Watcher — 2-mana 2/3 Demon: Battlecry: Look at 3 cards in your deck. Choose one to put on top.
            Add(56973, "BT_323", ConfigureSightlessWatcher);

            // BT_740 Soul Cleave — 3-mana Lifesteal spell: Deal $2 damage to two random enemy minions.
            Add(57732, "BT_740", card => card.Power = new Power
            {
                // Lifesteal is printed. "$2" scales with Spell Damage; SplitTask + RandomTask pick up to two distinct
                // enemy minions (a lone enemy minion is hit once), then DamageTask heals the caster for the damage dealt.
                PowerTask = ComplexTask.DamageRandomTargets(2, EntityType.OP_MINIONS, 2, spellDmg: true)
            });

            // BT_235 Chaos Nova — 5-mana spell: Deal $4 damage to all minions.
            Add(57847, "BT_235", card => card.Power = new Power
            {
                PowerTask = new DamageTask(4, EntityType.ALLMINIONS, spellDmg: true)
            });

            // BT_352 Satyr Overseer — 3-mana 2/4 Demon: After your hero attacks, summon a 2/2 Satyr.
            Add(58489, "BT_352", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new SummonTask("BT_352t")
                }
            });
            Add(58496, "BT_352t");

            // BT_495 Glaivebound Adept — 5-mana 4/6 Demon: Battlecry: If your hero attacked this turn, deal 4 damage.
            Add(58494, "BT_495", ConfigureGlaiveboundAdept);

            // BT_512 Inner Demon — 8-mana spell: Give your hero +8 Attack this turn.
            Add(59867, "BT_512", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("BT_512e", EntityType.HERO) });
            Add(57848, "BT_512e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(8)) { IsOneTurnEffect = true } });

            // CS3_017 Gan'arg Glaivesmith — 3-mana 3/3 Demon: Outcast: Give your hero +3 Attack this turn.
            Twin(64465, "CS3_017", 130584, "LEG_CS3_017", ConfigureGanargGlaivesmith);
            Add(64466, "CS3_017e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true } });

            // CS3_019 Kor'vas Bloodthorn — 2-mana 2/2 Demon Hunter Legendary with Charge, Lifesteal:
            // After you play a card with Outcast, return this to your hand.
            Add(103103, "CS3_019", ConfigureKorvasBloodthorn);

            // ============================================================ PRIEST

            // EX1_194 Power Infusion — 4-mana spell: Give a minion +2/+6.
            Add(60067, "EX1_194", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("EX1_194e", EntityType.TARGET) };
            });
            Add(61897, "EX1_194e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(6)) });

            // EX1_195 Kul Tiran Chaplain — 2-mana 3/2: Battlecry: Give a friendly minion +2 Health.
            Add(60068, "EX1_195", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("EX1_195e", EntityType.TARGET) };
            });
            Add(60072, "EX1_195e", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2)) });

            // EX1_196 Scarlet Subjugator — 1-mana 2/1: Battlecry: Give an enemy minion -2 Attack until your next turn.
            Add(60069, "EX1_196", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("EX1_196e", EntityType.TARGET) };
            });
            // The enchantment's controller is the caster, so its TURN_START trigger removes the -2 Attack at the
            // start of the caster's next turn (the same pattern as EDR_970e Pacified / DALA_Priest_HP2e Soothed).
            Add(60073, "EX1_196e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(-2)),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = RemoveEnchantmentTask.Task,
                    RemoveAfterTriggered = true
                }
            });

            // CS3_013 Shadowed Spirit — 3-mana 4/3 Undead: Deathrattle: Deal 3 damage to the enemy hero.
            Twin(62497, "CS3_013", 113182, "LEG_CS3_013", card => card.Power = new Power
            {
                DeathrattleTask = new DamageTask(3, EntityType.OP_HERO)
            });

            // CS3_027 Focused Will — 1-mana spell: Silence a minion, then give it +3 Health.
            Add(103100, "CS3_027", ConfigureFocusedWill);
            Add(66961, "CS3_027e", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(3)) });

            // CS3_028 Thrive in the Shadows — 2-mana spell: Discover a spell from your deck.
            // Its LEGACY twin LEG_CS3_028 (DBF 130585) is registered and proved by WildPriestControlBatch; registering
            // it here too would duplicate the DBF (priest2 batch owns that printing). Discovering a card from your
            // deck draws that physical card (Master's Call precedent), so both printings use the same Draw action.
            Add(66861, "CS3_028", ConfigureThriveInTheShadows);

            // CS3_014 Crimson Clergy — 1-mana 1/3: Overheal: Draw a card.
            // The Overheal trigger itself is the shared HealingRules hook wired to OnOverheal below.
            Add(89147, "CS3_014");

            // ============================================================ HUNTER

            // CS3_015 Selective Breeder — 2-mana 3/1: Battlecry: Discover a copy of a Beast in your deck.
            Twin(62698, "CS3_015", 113351, "LEG_CS3_015", ConfigureSelectiveBreeder);

            // ============================================================ WARRIOR

            // CS3_008 Bloodsail Deckhand — 1-mana 1/2 Pirate: Battlecry: The next weapon you play costs (1) less.
            Add(103098, "CS3_008", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("CS3_008e", EntityType.CONTROLLER) });
            Add(63159, "CS3_008e", card => card.Power = new Power
            {
                // Aura on the controller's hand: only weapons in hand are discounted; the aura ends when the next
                // weapon is played (After Play Card fires after its cost was paid), and never on other cards.
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = SelfCondition.IsWeapon,
                    RemoveTrigger = (TriggerType.AFTER_PLAY_CARD, SelfCondition.IsWeapon)
                }
            });

            // CS3_009 War Cache — 3-mana spell: Add a random Warrior minion, spell, and weapon to your hand.
            Add(89145, "CS3_009", ConfigureWarCache);

            // ============================================================ DRUID

            // CS3_012 Nordrassil Druid — 4-mana 3/5: Battlecry: The next spell you cast this turn costs (3) less.
            Add(89146, "CS3_012", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("CS3_012e", EntityType.CONTROLLER) });
            Add(63158, "CS3_012e", card => card.Power = new Power
            {
                // The pinned enchantment has TAG_ONE_TURN_EFFECT (338), so Game.MainCleanup removes the whole
                // enchantment (and its aura) at end of turn even if no spell was cast; casting a spell ends it early.
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(3))
                {
                    Condition = SelfCondition.IsSpell,
                    RemoveTrigger = (TriggerType.CAST_SPELL, null)
                }
            });

            // ============================================================ WARLOCK

            // CS3_021 Enslaved Fel Lord — 7-mana 4/10 Demon with Taunt:
            // Also damages the minions next to whomever this attacks. Shared CombatRules.Cleave flag (Flamereaper).
            Add(89148, "CS3_021", card => card.Tags[CombatRules.Cleave] = 1);

            // CS3_003 Felsoul Jailer — 5-mana 6/4 Demon: Battlecry: Your opponent discards a minion. Deathrattle: Return it.
            Add(103102, "CS3_003", ConfigureFelsoulJailer);

            // ============================================================ ROGUE

            // CS3_005 Vanessa VanCleef — 2-mana 3/2 Legendary: Combo: Add a copy of the last card your opponent played to your hand.
            Add(103101, "CS3_005", ConfigureVanessaVanCleef);

            // ============================================================ PALADIN

            // CS3_029 Pursuit of Justice — 2-mana spell: Give +1 Attack to Silver Hand Recruits you summon this game.
            Add(89149, "CS3_029", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("CS3_029e", EntityType.CONTROLLER) });
            Add(67000, "CS3_029e", card => card.Power = new Power
            {
                // Playerbound enchantment: every Silver Hand Recruit summoned by its controller (now or later) gets
                // the +1 Attack buff. Existing Recruits are not retroactively touched, matching "you summon this game".
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = SelfCondition.IsSilverHandRecruit,
                    SingleTask = new AddEnchantmentTask("CS3_029e2", EntityType.TARGET)
                }
            });
            Add(67007, "CS3_029e2", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            // CS3_016 Reckoning — 1-mana Paladin Secret: After an enemy minion deals 3 or more damage, destroy it.
            Add(104221, "CS3_016", ConfigureReckoning);

            // TTN_908 Crusader Aura — 4-mana Paladin Aura spell: Whenever a friendly minion attacks, give it +2/+1.
            // Lasts 3 turns (printed QUEST_PROGRESS_TOTAL = 3, exported Aura identity tag 3429 = 1).
            Twin(96917, "TTN_908", 130586, "LEG_TTN_908", ConfigureCrusaderAura);
            Add(96918, "TTN_908e");
            Add(96919, "TTN_908e2", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) });

            // ============================================================ NEUTRAL

            // WON_113 Champions of Azeroth — 4-mana Epic spell (Legacy): Choose Alliance or Horde. Get 2 of their
            // Legendary Champions and reduce their Costs by (2). The choice tokens WON_113a/b are EVENT-set prints.
            Add(102657, "WON_113", ConfigureChampionsOfAzeroth);
            Add(118312, "WON_113a", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => GiftChampions(g, c, s, AllianceChampions))
            });
            Add(118313, "WON_113b", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => GiftChampions(g, c, s, HordeChampions))
            });

            // WON_145 Avatar of Hearthstone — 9-mana 5/5 Legendary: Battlecry: Open a Standard Pack. Play all cards
            // from it. The CORE_WON_145 reprint already owns this effect, its offline pack pools and its proof; the
            // LEGACY print reuses that tested implementation.
            Add(102691, "WON_145", AvatarOfHearthstone.Configure);

            // TOY_101 Night Elf Huntress — 5-mana 3/3: Battlecry: Deal 3 damage to three different enemies. (You pick the targets!)
            Add(109165, "TOY_101", ConfigureNightElfHuntress);

            // TOY_102 Footman — 4-mana 2/5 with Taunt: Adjacent minions are Immune while attacking.
            Add(109166, "TOY_102", card => card.Power = new Power { Aura = new AdjacentAura("TOY_102e") });
            Add(109167, "TOY_102e", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.ADD, 1))
            });

            // TOY_103 Warsong Grunt — 5-mana 3/6 with Rush: After this attacks and kills a minion, it may attack again.
            Add(109168, "TOY_103", ConfigureWarsongGrunt);

            // TOY_100 Gnomelia, S.A.F.E. Pilot — 6-mana 4/2 Legendary with Rush:
            // Also damages minions next to whomever this attacks. Deathrattle: Deal 2 damage to all enemies.
            Add(109169, "TOY_100", card =>
            {
                card.Tags[CombatRules.Cleave] = 1;
                card.Power = new Power { DeathrattleTask = new DamageTask(2, EntityType.ENEMIES) };
            });

            // ============================================================ SHARED FILES

            WildLegacyDeathKnight.Apply(register);
            WildLegacyDragons.Apply(register);
        }

        // ---------------------------------------------------------------- card draw hook (Aegwynn)

        /// <summary>Successful draw hook shared with GDB_142: forwards the drawn card to Aegwynn's Legacy inheritance.</summary>
        internal static void OnCardDrawn(Controller controller) => WildLegacyDragons.OnCardDrawn(controller);

        // ---------------------------------------------------------------- Overheal hook (CS3_014)

        /// <summary>
        /// Shared HealingRules notification: <paramref name="heal"/> was applied to <paramref name="target"/>, which was
        /// missing <paramref name="missing"/> Health before the heal (so <c>heal &gt; missing</c> is an Overheal).
        /// CS3_014 Crimson Clergy draws one card each time it is Overhealed and survives the heal.
        /// </summary>
        internal static void OnOverheal(IPlayable source, ICharacter target, int heal, int missing)
        {
            if (target is not Minion clergy || clergy.IsDead || clergy.IsSilenced || !clergy.Card.IsSameCardAs(Cards.FromId("CS3_014"))
                || clergy.Zone != clergy.Controller.BoardZone) return;
            Game game = clergy.Game;
            if (game.State != State.RUNNING) return;
            // Run the draw as a real triggered effect: one TRIGGER block and the normal draw pipeline (burn, fatigue,
            // drawn-card triggers and the OnCardDrawn hooks).
            game.TaskQueue.StartEvent();
            try
            {
                game.TaskQueue.Execute(new DrawTask(1), clergy.Controller, clergy, null, historyTrigger: true);
                game.ProcessTasks();
            }
            finally { game.TaskQueue.EndEvent(); }
        }

        // ---------------------------------------------------------------- BT_323 Sightless Watcher

        private static void ConfigureSightlessWatcher(Card card)
        {
            // "Look at 3 cards in your deck": three random distinct card identities from the actual deck (the
            // reference data tags the card Random). DeckLook binds the real deck entities so the chosen card is the
            // physical card moved to the top; the rejected two stay in the deck. This is a look, not a Discover.
            card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("client/BT_323/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.DeckLook, DiscoverEntityAction.PutOnTop))
            };
        }

        // ---------------------------------------------------------------- BT_495 Glaivebound Adept

        private static bool HeroAttacked(Controller controller) =>
            controller.Game.HistoryFacts.Query.AttacksFinished(controller.Game.HistoryFacts.Query.ThisTurn).Any(f =>
                f.ControllerId == controller.Id && f.AttackerType == CardType.HERO && f.ReachedCombat);

        private static bool HeroAttacked(IPlayable source) => SelfCondition.HasMyHeroAttackedThisTurn.Eval(source);

        internal static void ConfigureGlaiveboundAdept(Card card)
        {
            // Same conditional-target contract as FogsailFreebooter (CS3_022): the arrow appears only after the
            // hero attacked this turn; the Battlecry deals 4 damage to the chosen character (plain "4", no "$").
            card.ConsumesHistory = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
            card.TargetingAvailabilityPredicate = (c, _) => HeroAttacked(c);
            card.SourceTargetingPredicate = (source, _) => HeroAttacked(source);
            card.PoweredUpWhen(HeroAttacked);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (t != null && HeroAttacked((IPlayable)s))
                    new DamageTask(4, EntityType.TARGET).Process(g, c, s, t, stack);
            }) };
        }

        // ---------------------------------------------------------------- CS3_017 Gan'arg Glaivesmith

        private static void ConfigureGanargGlaivesmith(Card card)
        {
            // Outcast is not a Battlecry (no BATTLECRY tag), so Brann does not repeat it; the primary power runs the
            // effect only when the card was played from the hand edge. Without Outcast it is a vanilla 3/3.
            card.Power = new Power
            {
                PowerTask = EffectContext.Task(ctx => ctx.PlayedFromEdge
                    ? ctx.RunLegacy(new AddEnchantmentTask("CS3_017e", EntityType.HERO))
                    : TaskState.COMPLETE)
            };
        }

        // ---------------------------------------------------------------- CS3_019 Kor'vas Bloodthorn

        private static void ConfigureKorvasBloodthorn(Card card)
        {
            // Charge and Lifesteal are printed tags. The trigger watches friendly cards played with the Outcast
            // keyword (printed OUTCAST tag), whether or not the edge bonus was active, and returns this minion to hand.
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is IPlayable played
                        && played.Card[GameTag.OUTCAST] != 0),
                    SingleTask = new ReturnHandTask(EntityType.SOURCE)
                }
            };
        }

        // ---------------------------------------------------------------- CS3_027 Focused Will

        private static void ConfigureFocusedWill(Card card)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (t is not Minion minion || minion.Untouchable || minion.Zone != minion.Controller.BoardZone) return;
                // Silence first (removes buffs, keywords and ongoing effects), then the +3 Health buff is applied to
                // the silenced body so it survives the silence.
                minion.Silence();
                Generic.AddEnchantmentBlock(g, Cards.FromId("CS3_027e"), (IPlayable)s, minion);
            }) };
        }

        // ---------------------------------------------------------------- CS3_028 Thrive in the Shadows

        private static void ConfigureThriveInTheShadows(Card card)
        {
            // A real Discover of the actual spells in the deck: the chosen physical spell is drawn into hand (its cost
            // and buffs travel with it), and empty/oversubscribed pools follow Discover rules. This matches the
            // LEGACY twin LEG_CS3_028, owned by WildPriestControlBatch, which applies the same DiscoverEntityAction.Draw.
            card.Power = new Power
            {
                // One registered recipe per printed card: the CORE_HIDDEN and LEGACY twins each get their own key.
                PowerTask = new DecisionSpellTask("client/" + card.Id + "/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells, DiscoverEntityAction.Draw))
            };
        }

        // ---------------------------------------------------------------- CS3_015 Selective Breeder

        private static void ConfigureSelectiveBreeder(Card card)
        {
            // Discover a copy of a Beast in your deck: only actual Beast minions in the deck are sampled, the chosen
            // one is copied to hand and the original stays in the deck.
            card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("client/" + card.Id + "/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.DeckBeasts, DiscoverEntityAction.CopyToHand))
            };
        }

        // ---------------------------------------------------------------- CS3_009 War Cache

        private static void ConfigureWarCache(Card card)
        {
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                // One random Warrior minion, spell and weapon from the match's generation pool (implemented cards of
                // the current format, never the source itself). Each is an independent random pick added to hand.
                AddRandomWarriorCard(g, c, s, CardType.MINION);
                AddRandomWarriorCard(g, c, s, CardType.SPELL);
                AddRandomWarriorCard(g, c, s, CardType.WEAPON);
            }) };
        }

        private static void AddRandomWarriorCard(Game g, Controller c, IEntity s, CardType type)
        {
            if (g.State != State.RUNNING) return;
            var pool = RandomCardTask.GetCardList(s, type, CardClass.WARRIOR, controller: c);
            if (pool.Count == 0) return;
            var chosen = pool.Count == 1 ? pool[0] : pool[g.Random.Next(pool.Count)];
            if (pool.Count > 1) g.OnRandomHappened(true);
            var playable = Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.AddHandPhase(c, playable);
        }

        // ---------------------------------------------------------------- CS3_003 Felsoul Jailer

        private static void ConfigureFelsoulJailer(Card card)
        {
            card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var enemy = c.Opponent;
                    var minions = enemy.HandZone.OfType<Minion>().ToArray();
                    if (minions.Length == 0) return;
                    var victim = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                    if (minions.Length > 1) g.OnRandomHappened(true);
                    // Remember a private copy of the discarded card for the Deathrattle, bound to the opponent who
                    // discarded it. PayloadRules keeps it set aside, hidden and snapshot/clone safe (as Isorath does).
                    var stored = PayloadRules.Store(s, 1, victim, PayloadPolicy.Copy | PayloadPolicy.Silence);
                    stored[PayloadRules.Recipient] = enemy.Id;
                    Generic.DiscardBlock(enemy, victim);
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var entry in PayloadRules.Entries(s, 1))
                    {
                        var recipient = g.ControllerById(entry[PayloadRules.Recipient]);
                        if (recipient != null)
                            Generic.Copy(recipient, s, entry, Zone.HAND, preserveCapturedState: true);
                    }
                })
            };
        }

        // ---------------------------------------------------------------- CS3_005 Vanessa VanCleef

        private static void ConfigureVanessaVanCleef(Card card)
        {
            card.ConsumesHistory = true;
            // Combo is printed (GameTag.COMBO = 1), so the engine runs ComboTask only on a Combo activation; a
            // non-Combo play of the 3/2 body does nothing. The last opponent play is read from the append-only
            // play history (which includes plays even when the card has already left play or the graveyard).
            card.Power = new Power
            {
                ComboTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var play = g.HistoryFacts.Query.Plays()
                        .LastOrDefault(f => f.ControllerId == c.Opponent.Id && f.DefinitionKnown);
                    if (play == null) return;
                    var definition = play.Definition.Materialize();
                    var copy = Entity.FromCard(c, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                    Generic.AddHandPhase(c, copy);
                })
            };
        }

        // ---------------------------------------------------------------- CS3_016 Reckoning

        private static void ConfigureReckoning(Card card)
        {
            // Secret: After an enemy minion deals 3 or more damage, destroy it. DEAL_DAMAGE fires with the dealer as
            // the event source and the resolved damage as EventNumber. TriggerSource.ENEMY narrows to the caster's
            // opponent; the SelfCondition receives the dealer itself (the event sender), so it only checks that the
            // dealer is a minion still on its board and that the resolved damage reached 3.
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData is { EventSource: Minion dealer, EventNumber: >= 3 }
                        && dealer.Zone == dealer.Controller.BoardZone),
                    SingleTask = ComplexTask.Secret(new DestroyTask(EntityType.EVENT_SOURCE))
                }
            };
        }

        // ---------------------------------------------------------------- TTN_908 Crusader Aura

        private static void ConfigureCrusaderAura(Card card)
        {
            if (card.Type != CardType.SPELL || card.Name != "Crusader Aura" || card.Cost != 4
                || card.Class != CardClass.PALADIN || card.Rarity != Rarity.EPIC || card[GameTag.SPELL_SCHOOL] != 5
                || card[GameTag.QUEST_PROGRESS_TOTAL] != 3 || card[(GameTag)3429] != 1
                || card[(GameTag)1724] != 1 || card[(GameTag)2311] != 1
                || card.Text != "Whenever a friendly minion attacks, give it +2/+1. Lasts @ turns.")
                throw new InvalidOperationException("Unexpected printed Aura data: " + card.Id);
            // The shared timed-Aura rules install the spell in the SecretZone, display its remaining turns and
            // expire it at the owner's third turn end.
            AuraSpellRules.Declare(card, 3, AuraSpellClock.OwnerEnd);
            // "Whenever a friendly minion attacks, give it +2/+1." ATTACK fires on declaration, before combat damage,
            // so the +2 Attack is included in this attack. MINIONS limits the trigger to friendly minions; TARGET is
            // the attacking minion.
            card.Power.Trigger = new MultiTrigger(card.Power.Trigger, new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.MINIONS,
                SingleTask = new AddEnchantmentTask("TTN_908e2", EntityType.TARGET)
            });
        }

        // ---------------------------------------------------------------- WON_113 Champions of Azeroth

        // Official Champion pools (Hearthstone Wiki: Champions of Azeroth). The Horde printings BAR_080 and
        // RLK_593 belong to other batches and are not implemented yet; GiftChampions filters to implemented cards so
        // the offline pool never generates an inert card. Alliance has all five.
        private static readonly string[] AllianceChampions = { "LOE_077", "EX1_559", "EX1_350", "EX1_383", "AT_072" };
        private static readonly string[] HordeChampions = { "BAR_080", "EX1_110", "EX1_016", "RLK_593", "EX1_414" };

        private static void ConfigureChampionsOfAzeroth(Card card)
        {
            // "Choose Alliance or Horde": the two EVENT-set choice cards WON_113a/b (For the Alliance! / For the
            // Horde!) are offered by their real card IDs; the chosen branch grants the two champions.
            card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("client/WON_113/v1",
                    new DiscoverThenContinueTask("WON_113a", "WON_113b"),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack?.Playables?.LastOrDefault();
                        if (chosen == null) return;
                        GiftChampions(g, c, s, chosen.Card.Id == "WON_113a" ? AllianceChampions : HordeChampions);
                    }))
            };
        }

        private static void GiftChampions(Game g, Controller c, IEntity s, string[] ids)
        {
            var pool = ids.Select(Cards.FromId)
                .Where(card => card != null && card.Implemented && card.Type == CardType.MINION && card.Collectible)
                .ToArray();
            if (pool.Length == 0) return;
            // "Get 2 ... and reduce their Costs by (2)": two independent random picks (duplicates allowed, as with
            // other "get 2 random" generation); each enters the hand with a permanent (2) Cost reduction.
            for (int i = 0; i < 2 && g.State == State.RUNNING; i++)
            {
                var definition = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
                if (pool.Length > 1) g.OnRandomHappened(true);
                var playable = (Playable)Entity.FromCard(c, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                CostRules.AddModifier(playable, EffectOperator.SUB, 2);
                Generic.AddHandPhase(c, playable);
            }
        }

        // ---------------------------------------------------------------- TOY_101 Night Elf Huntress

        private static void ConfigureNightElfHuntress(Card card)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
            });
            // Same selector recipe as Flame Shock (BE_302) extended from two to three different enemies: the play
            // target is the first enemy, then two further different enemy characters (heroes included) are chosen.
            // After each 3-damage hit deaths settle before the next pick, so a dead enemy is never offered again.
            const string group = "toy-101-huntress";
            var nextPick = new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy, includeHeroes: true,
                groupKey: group, excludeEarlierPicks: true);
            card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("client/TOY_101/v1",
                    new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.PlayTargetOrBoard, SelectorSide.Enemy,
                        includeHeroes: true, groupKey: group, excludeEarlierPicks: true)),
                    HuntressHit(),
                    new CustomTask((g, c, s, t, stack) => g.DeathProcessingAndAuraUpdate()),
                    new SelectEntityThenContinueTask(nextPick),
                    HuntressHit(),
                    new CustomTask((g, c, s, t, stack) => g.DeathProcessingAndAuraUpdate()),
                    new SelectEntityThenContinueTask(nextPick),
                    HuntressHit())
            };
        }

        private static ISimpleTask HuntressHit() => new CustomTask((g, c, s, t, stack) =>
        {
            int id = g.Resolution.CurrentEffect.LastSelectionEntityId;
            if (id != 0) new EffectContext(g, c.Id, s.Id, stack: stack).Damage(id, 3, spellDamage: false);
        });

        // ---------------------------------------------------------------- TOY_103 Warsong Grunt

        private static void ConfigureWarsongGrunt(Card card)
        {
            // Rush is printed. Mirrors Hulking Overfiend (BT_487): after this attacks a minion and that defender is
            // dead, refresh the exhaustion flag so the Grunt may attack again (a second kill allows a third attack).
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion
                        && SelfCondition.IsDefenderDead.Eval(p)),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Minion grunt && !grunt.IsDead && grunt.Zone == c.BoardZone)
                            grunt.IsExhausted = false;
                    })
                }
            };
        }
    }

    /// <summary>
    /// Offline generation pools for the LEGACY print of Avatar of Hearthstone (WON_145, DBF 102691): the same four
    /// Standard-pack rarity pools as its CORE_WON_145 reprint, declared under this card's own identity so the
    /// offline-pool manifest validates the Legacy card's pack opening too.
    /// </summary>
    internal static class WildLegacyAvatarPools
    {
        [OfflinePool("WON_145", 102691)]
        internal static PoolRequirement[] Pools() => new[] { Rarity.COMMON, Rarity.RARE, Rarity.EPIC, Rarity.LEGENDARY }
            .Select(r => new PoolRequirement("avatar-pack-" + r.ToString().ToLowerInvariant(),
                OfflinePoolPolicy.StandardPackFilter(r), new[] { "NEUTRAL" })).ToArray();
    }
}
