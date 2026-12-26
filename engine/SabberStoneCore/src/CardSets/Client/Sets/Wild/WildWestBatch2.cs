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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// SHOWDOWN IN THE BADLANDS (WILD_WEST, set 1892) second batch: eleven remaining non-Excavate collectible gaps.
    /// Every effect is built on an existing shared engine primitive: the HistoryFacts play record for consecutive
    /// Elemental turns (Azerite Giant, Skarr, Overflow Surger), the shared Discover / EffectContext recipes, the
    /// printed Finale tag (RemainingMana == 0), the Sigil rule for the delayed Fel Fissure echo, the printed
    /// Deathrattle-enchantment aggregation (Mining Casualties' Recruits), and the printed AURA / trigger rules.
    /// Registered by <see cref="WildModules"/> as Wild effect modules and kept out of the frozen legacy random pools.
    /// Runtime proofs: tests/engine-proof/WildWestExpansionProof.cs.
    ///
    /// Deliberately NOT here: Excavate-payoff cards (WW_001/WW_002/WW_003/WW_009/WW_322/WW_324/WW_349/WW_352/
    /// WW_356/WW_375/WW_378/WW_380/WW_413/WW_417/WW_426/WW_432/WW_437/WW_442/DEEP_007/DEEP_009/DEEP_018/DEEP_033):
    /// the base engine has no real Excavate treasure-tier tables. Also not here: WW_401 and WW_348 (initially pending
    /// for missing hand-damage / multi-target primitives, now implemented by <see cref="WildWestLastBatch"/>),
    /// WW_364/WW_337/WW_429/WW_333/WW_341/DEEP_001/DEEP_012 (dedicated engine
    /// primitives not present in this base), DEEP_015 (the shared MagneticTask only magnetizes to Mechs, not Undead), and the
    /// round-11 parallel-owned cards WW_810/WW_091/WW_422/WW_379/DEEP_003/DEEP_032/DEEP_037 (plus WW_003).
    /// Follow-up: seven of those gaps are now implemented by <see cref="WildWestTailBatch"/> (DEEP_015, WW_341,
    /// WW_333, WW_337, WW_429, DEEP_012, DEEP_001); the final pair WW_348 and WW_401 is implemented by
    /// <see cref="WildWestLastBatch"/>, so nothing from that list remains pending.
    /// </summary>
    internal static class WildWestBatch2
    {
        private const int WildWest = 1892;

        // DEEP_029 printed Finale tag (official GameTag 2820); the Finale check is RemainingMana == 0 after payment.
        private const GameTag FinaleTag = (GameTag)2820;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Ready(Card card)
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            }
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card => { Ready(card); configure?.Invoke(card); });
            }

            // ================================================================ Elemental "turns in a row" package

            // [WW_025] 艾泽里特巨人 (Azerite Giant) — 8-mana 8/8 Neutral Epic Elemental:
            // Costs (1) less for each consecutive turn you've played an Elemental. AdaptiveCostEffect evaluates the
            // streak live off HistoryFacts each time the hand cost is read: a completed turn counts when at least one
            // Elemental play is recorded for it, and the current turn starts counting as soon as an Elemental is played.
            Add(100234, "WW_025", card =>
            {
                Require(card, "WW_025", CardType.MINION, 8, 8, 8, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.ELEMENTAL), "WW_025", "Elemental");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => Math.Min(card.Cost, ConsecutiveElementalTurns(p.Controller)))
                };
            });

            // [WW_026] 灾变飓风斯卡尔 (Skarr, the Catastrophe) — 7-mana 7/7 Shaman Legendary Elemental:
            // Battlecry: Deal 1 damage to all enemies, improved by each turn in a row you've played an Elemental.
            // The printed script value 1 is the base; each consecutive turn (ending with the current turn when an
            // Elemental was played before this Battlecry resolves) adds one. Skarr's own play is excluded from its
            // own count, matching the in-hand preview: it starts extending the streak for later cards and next turn.
            Add(100288, "WW_026", card =>
            {
                Require(card, "WW_026", CardType.MINION, 7, 7, 7, CardClass.SHAMAN, Rarity.LEGENDARY);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "WW_026", "Elemental Battlecry");
                Require(card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "WW_026", "printed base damage 1");
                card.Power = new Power { PowerTask = new CustomTask(Skarr) };
            });

            // [WW_424] 溢流熔岩 (Overflow Surger) — 4-mana 3/2 Mage Common Elemental:
            // Battlecry: Summon a copy of this for each turn in a row you've played an Elemental. Same streak as
            // Skarr: the Surger's own play does not pay for one of its own copies (collection text shows "(0)" with
            // no streak); a previously played Elemental on the same turn does count. Board space caps the copies.
            Add(101873, "WW_424", card =>
            {
                Require(card, "WW_424", CardType.MINION, 4, 3, 2, CardClass.MAGE, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "WW_424", "Elemental Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(OverflowSurger) };
            });

            // [WW_428] 侵蚀沉积岩 (Eroded Sediment) — 3-mana 4/3 Neutral Common Elemental:
            // Battlecry: If you played an Elemental last turn, Discover any Elemental from the past. The condition is
            // the shared Controller.NumElementalsPlayedLastTurn counter; the offers are the implemented Elemental
            // minions of the Wild generation pool (the older-set Elementals available at 37.2, the same recipe shape
            // as WW_404/WW_824t/WW_358), and the chosen card enters hand through the shared Discover pipeline.
            Add(101877, "WW_428", card =>
            {
                Require(card, "WW_428", CardType.MINION, 3, 4, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.DISCOVER] == 1,
                    "WW_428", "Elemental Battlecry Discover");
                card.Power = new Power { PowerTask = new CustomTask(ErodedSediment) };
            });

            // ================================================================ Deathrattle / Finale / Discover

            // [WW_809] 骷髅牛 (Skeleton Cow) — 3-mana 3/3 Hunter Rare Beast:
            // Deathrattle: If this has 4 or more Attack, summon a Skeleton Cow. The dying minion's current Attack is
            // read from the still-readable graveyard entity; the summoned cow is a fresh printed 3/3, so it does not
            // chain by itself (a board aura that pushes it to 4 Attack would let it continue on its own death).
            Add(100173, "WW_809", card =>
            {
                Require(card, "WW_809", CardType.MINION, 3, 3, 3, CardClass.HUNTER, Rarity.RARE);
                Require(card.IsRace(Race.BEAST) && card.Deathrattle, "WW_809", "Beast Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(SkeletonCow) };
            });

            // [DEEP_029] 穴居人宝石投掷者 (Trogg Gemtosser) — 3-mana 3/2 Druid/Warlock Common:
            // Finale: Deal 1 damage to a random enemy for each of your Mana Crystals. Finale is checked as
            // RemainingMana == 0 after payment (shared rule used by WildBattleBatch); one independent random enemy
            // hit per current Mana Crystal (BaseMana), with death processing between hits so dead minions drop out.
            Add(102434, "DEEP_029", card =>
            {
                Require(card, "DEEP_029", CardType.MINION, 3, 3, 2, CardClass.DRUID, Rarity.COMMON);
                Require(card[FinaleTag] == 1, "DEEP_029", "printed Finale tag");
                card.Power = new Power { PowerTask = new CustomTask(TroggGemtosser) };
            });

            // [DEEP_017] 采矿事故 (Mining Casualties) — 2-mana Death Knight/Paladin Common spell:
            // Summon two 1/1 Silver Hand Recruits (the existing CS2_101t token) with "Deathrattle: Summon a 1/1 Frail
            // Ghoul" (the printed DEEP_017e Unfortunate Fate enchantment on each Recruit). The Frail Ghoul is the
            // existing HERO_11bpt token: 1/1 with Charge that dies at the end of its controller's turn. The spell is
            // playable on a full board (official patch note) and simply fills the available board space.
            Add(102418, "DEEP_017", card =>
            {
                Require(card, "DEEP_017", CardType.SPELL, 2, 0, 0, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card.PlayRequirements.Count == 0 && card.Text.Contains("Deathrattle") && card.Text.Contains("Silver Hand Recruits"),
                    "DEEP_017", "untargeted Silver Hand Recruit summon spell");
                card.Power = new Power { PowerTask = new CustomTask(MiningCasualties) };
            });
            // [DEEP_017e] 悲惨命运 (Unfortunate Fate) — official Deathrattle enchantment:
            // Deathrattle: Summon a 1/1 Ghoul with Charge that dies at end of turn (HERO_11bpt Frail Ghoul).
            Add(102420, "DEEP_017e", card =>
            {
                RequireEnchant(card, "DEEP_017e", CardClass.NEUTRAL, "Unfortunate Fate");
                Require(card.Text.Contains("Deathrattle") && card.Text.Contains("Charge"), "DEEP_017e", "Deathrattle Charge text");
                card.Power = new Power { DeathrattleTask = new SummonTask("HERO_11bpt") };
            });

            // ================================================================ Cost aura

            // [WW_430] 泰瑟兰·血望者 (Tae'thelan Bloodwatcher) — 4-mana 2/5 Mage Legendary:
            // Cards that didn't start in your deck cost (4) less (but not less than 1). HAND aura conditioned on the
            // HistoryFacts origin of each hand card: a card that started in the controller's deck keeps its cost;
            // cards generated/copied/Discovered during the game are discounted. SUB_TO_ONE floors the reduction at
            // 1 Mana and only the controller's hand is discounted.
            Add(101880, "WW_430", card =>
            {
                Require(card, "WW_430", CardType.MINION, 4, 2, 5, CardClass.MAGE, Rarity.LEGENDARY);
                Require(card[GameTag.AURA] == 1, "WW_430", "printed aura");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Cost.Effect(EffectOperator.SUB_TO_ONE, 4))
                    {
                        Condition = new SelfCondition(p =>
                            p.Game.HistoryFacts.Query.KnownOrigin(p.Id, p.Controller.Id) == false)
                    }
                };
            });
            // [WW_430e] 搜寻遗物 (Reliquary Findings) — official enchantment actor: Costs (4) less (but not less than 1).
            // The live discount and its not-below-1 floor are implemented by WW_430's OWN hand aura (which evaluates
            // HistoryFacts origin per card); this printed actor carries no separate stacking cost enchant so it can
            // never double-discount a generated card or push a 4-Cost card below the official floor.
            Add(101962, "WW_430e", card =>
            {
                RequireEnchant(card, "WW_430e", CardClass.MAGE, "Reliquary Findings");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(0)) };
            });

            // ================================================================ Fel Fissure and its Sigil echo

            // [DEEP_013] 邪能陷隙 (Fel Fissure) — 4-mana Demon Hunter Rare Fel spell:
            // Deal $2 damage to all minions. At the start of your next turn, deal $2 more damage to all minions.
            // The first half is an ordinary spell-damage-scaled AoE. The delayed half is the official DEEP_013t
            // token, which carries the printed SIGIL tag (1749): it is cast through Generic.CastSpell, so the shared
            // SigilRules install it in the Secret zone and its one-shot TURN_START trigger fires at the start of the
            // controller's next turn (SigilRules.FireThenRetire returns it to the graveyard).
            Add(102252, "DEEP_013", card =>
            {
                Require(card, "DEEP_013", CardType.SPELL, 4, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 7, "DEEP_013", "Fel spell");
                card.Power = new Power { PowerTask = new CustomTask(FelFissure) };
            });
            // [DEEP_013t] 邪能陷隙 (Fel Fissure) — 4-mana Demon Hunter Rare Fel Sigil token (non-collectible):
            // At the start of your next turn, deal $2 more damage to all minions.
            Add(105103, "DEEP_013t", card =>
            {
                Require(card, "DEEP_013t", CardType.SPELL, 4, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(!card.Collectible && card[GameTag.SPELL_SCHOOL] == 7 && card[SigilRules.Sigil] == 1,
                    "DEEP_013t", "non-collectible Fel Sigil token");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        RemoveAfterTriggered = true,
                        SingleTask = new DamageTask(2, EntityType.ALLMINIONS, spellDmg: true)
                    }
                };
            });

            // ================================================================ Trigger / Dice legendaries

            // [WW_402] 盲眼神射手 (Blindeye Sharpshooter) — 3-mana 1/3 Demon Hunter Epic Naga:
            // Alternates two modes; the printed TAG_SCRIPT_DATA_NUM_1 starts at 2 (Naga mode).
            //   Naga mode (2): After you play a Naga, deal 2 damage to a random enemy and draw a spell. Then switch to 1.
            //   Spell mode (1): After you cast a spell, deal 2 damage to a random enemy and draw a Naga. Then switch to 2.
            // Both triggers are live listeners; the mode tag decides which one answers, and the opposite event is ignored.
            Add(100358, "WW_402", card =>
            {
                Require(card, "WW_402", CardType.MINION, 3, 1, 3, CardClass.DEMONHUNTER, Rarity.EPIC);
                Require(card.IsRace(Race.NAGA) && card[GameTag.TRIGGER_VISUAL] == 1, "WW_402", "Naga trigger");
                Require(card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "WW_402", "printed Naga-mode start value 2");
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_PLAY_MINION)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(BlindeyeNaga)
                        },
                        new Trigger(TriggerType.AFTER_CAST)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(BlindeyeSpell)
                        })
                };
            });

            // [WW_400] 蛇眼 (Snake Eyes) — 3-mana 2/4 Demon Hunter Legendary Naga:
            // Battlecry: Roll two dice, then Discover two cards of those Costs. (Doubles get an extra Discover!)
            // Two independent d6 rolls; each die opens a three-offer Discover over all implemented Wild cards of that
            // exact printed Cost, the chosen card entering hand. A double queues a third Discover of the same Cost.
            Add(100296, "WW_400", card =>
            {
                Require(card, "WW_400", CardType.MINION, 3, 2, 4, CardClass.DEMONHUNTER, Rarity.LEGENDARY);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1 && card[GameTag.DISCOVER] == 1,
                    "WW_400", "Naga Battlecry Discover");
                card.Power = new Power { PowerTask = new CustomTask(SnakeEyes) };
            });
            // [WW_400t1..t6] Rolled a One!..Rolled a Six! — 1..6-mana Demon Hunter non-collectible spell tokens:
            // Discover a N-cost card. Snake Eyes resolves its discovers directly, but the six printed tokens are
            // registered with the same effect so they are complete whenever a script/copy refers to them.
            Add(100302, "WW_400t1", card => RegisterRolledToken(card, "WW_400t1", 1));
            Add(100304, "WW_400t2", card => RegisterRolledToken(card, "WW_400t2", 2));
            Add(100305, "WW_400t3", card => RegisterRolledToken(card, "WW_400t3", 3));
            Add(100306, "WW_400t4", card => RegisterRolledToken(card, "WW_400t4", 4));
            Add(100307, "WW_400t5", card => RegisterRolledToken(card, "WW_400t5", 5));
            Add(100308, "WW_400t6", card => RegisterRolledToken(card, "WW_400t6", 6));
        }

        // ---------------------------------------------------------------- Elemental streak helper

        /// <summary>
        /// Consecutive turns (ending with the controller's current turn when it is active) in which the controller
        /// has played an Elemental, read from the shared HistoryFacts play record. <paramref name="excludeEntityId"/>
        /// drops the card whose own Battlecry is asking (the in-play Elemental does not pay for its own effect).
        /// </summary>
        private static int ConsecutiveElementalTurns(Controller controller, int excludeEntityId = 0)
        {
            var game = controller.Game;
            var query = game.HistoryFacts.Query;
            var plays = query.Plays().Where(f => f.ControllerId == controller.Id).ToArray();
            var ownTurns = query.Events<TurnStartedFact>()
                .Where(f => f.ControllerId == controller.Id)
                .Select(f => f.Turn)
                .Distinct()
                .OrderByDescending(t => t)
                .ToList();
            if (game.CurrentPlayer == controller && (ownTurns.Count == 0 || ownTurns[0] != game.Turn))
                ownTurns.Insert(0, game.Turn);
            int streak = 0;
            int currentTurn = game.CurrentPlayer == controller ? game.Turn : -1;
            foreach (int turn in ownTurns)
            {
                bool played = plays.Any(f => f.Turn == turn && f.EntityId != excludeEntityId &&
                    f.Races.Contains(Race.ELEMENTAL));
                // The current turn is still open: before an Elemental is played (or when the asking Elemental itself is
                // the only play and is excluded) it does not break the streak built on the immediately previous turns.
                if (turn == currentTurn && !played) continue;
                if (!played) break;
                streak++;
            }
            return streak;
        }

        // WW_026: Deal (1 + consecutive Elemental turns before this Battlecry) damage to all enemies.
        private static void Skarr(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int turns = ConsecutiveElementalTurns(controller, source.Id);
            new DamageTask(1 + turns, EntityType.ENEMIES).Process(game, controller, source, target, stack);
        }

        // WW_424: Summon one copy of this per consecutive Elemental turn before this Battlecry, capped by board space.
        private static void OverflowSurger(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int copies = ConsecutiveElementalTurns(controller, source.Id);
            for (int i = 0; i < copies && !controller.BoardZone.IsFull; i++)
                new SummonCopyTask(EntityType.SOURCE).Process(game, controller, source, target, stack);
        }

        // WW_428: offers — three implemented Elemental minions from the shared Wild generation pool. The Badlands
        // "from the past" wording points at older-set Elementals; the pinned Wild hand pool holds exactly the
        // implemented, Wild-admitted cards of every rotated set (the manifest's narrow Past list is not that pool).
        private static Card[] PastElementalOffers(Game game, Controller controller, IEntity source)
        {
            var cards = RandomCardTask.GetCardList(source, CardType.MINION, race: Race.ELEMENTAL, controller: controller)
                .Where(c => c.Collectible && c.Implemented)
                .GroupBy(c => c.Id, StringComparer.Ordinal)
                .Select(g => g.First())
                .ToArray();
            if (cards.Length == 0) return Array.Empty<Card>();
            return cards.Length <= 3 ? cards : DiscoverTask.GetChoices(new[] { cards }, 3, game.Random);
        }

        // WW_428: only with an Elemental played last turn; opens a Discover over the Past Elemental pool, chosen to hand.
        private static void ErodedSediment(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.NumElementalsPlayedLastTurn <= 0) return;
            var offers = PastElementalOffers(game, controller, source);
            if (offers.Length == 0) return;
            new EffectContext(game, controller.Id, source.Id, stack: stack).Discover(offers, ChoiceAction.HAND);
        }

        // WW_809: 4+ Attack at death -> summon a fresh printed Skeleton Cow (never a buffed copy, so no free chain).
        private static void SkeletonCow(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion cow) || cow.AttackDamage < 4 || controller.BoardZone.IsFull) return;
            var summoned = (Minion)Entity.FromCard(controller, Cards.FromId("WW_809"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.SummonBlock(game, summoned, -1, source);
        }

        // DEEP_029: Finale only (RemainingMana == 0 after paying 3), then 1 damage to a random enemy per Mana Crystal.
        private static void TroggGemtosser(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.RemainingMana != 0) return;
            int hits = Math.Max(0, controller.BaseMana);
            for (int i = 0; i < hits && game.State == State.RUNNING; i++)
            {
                var enemies = new List<ICharacter>();
                var hero = controller.Opponent.Hero;
                if (hero != null && !hero.IsDead && !hero.ToBeDestroyed) enemies.Add(hero);
                foreach (var m in controller.Opponent.BoardZone.Interactable)
                    if (!m.IsDead && !m.ToBeDestroyed) enemies.Add(m);
                if (enemies.Count == 0) break;
                var candidates = enemies.ToArray();
                var victim = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                new DamageTask(1, EntityType.TARGET).Process(game, controller, source, victim, stack);
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // DEEP_017: Summon up to two 1/1 Silver Hand Recruits (CS2_101t) and attach the printed DEEP_017e
        // "Deathrattle: Summon a 1/1 Frail Ghoul" enchantment to each. A full board is legal and summons nothing.
        private static void MiningCasualties(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var fate = Cards.FromId("DEEP_017e");
            for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
            {
                var recruit = (Minion)Entity.FromCard(controller, Cards.FromId("CS2_101t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(game, recruit, -1, source);
                if (recruit.Zone == controller.BoardZone)
                    Generic.AddEnchantmentBlock(game, fate, (IPlayable)source, recruit);
            }
        }

        // DEEP_013: Deal $2 (spell damage scaled) to all minions, then cast the official Sigil token DEEP_013t so
        // the shared SigilRules arm its one-shot start-of-next-turn echo.
        private static void FelFissure(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(2, EntityType.ALLMINIONS, spellDmg: true).Process(game, controller, source, target, stack);
            if (game.State != State.RUNNING) return;
            var echo = (Spell)Entity.FromCard(controller, Cards.FromId("DEEP_013t"),
                new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.CastSpell.Invoke(controller, game, echo, null, 0);
        }

        // WW_402 Naga mode (tag 2): deal 2 to a random enemy, draw a spell, switch to spell mode (tag 1).
        private static void BlindeyeNaga(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            if (me[GameTag.TAG_SCRIPT_DATA_NUM_1] != 2) return;
            if (!(target is Minion played) || played.Controller != controller || !played.Card.IsRace(Race.NAGA)) return;
            ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2).Process(game, controller, source, target, stack);
            ComplexTask.DrawFromDeck(1, SelfCondition.IsSpell).Process(game, controller, source, target, stack);
            if (me.Zone == controller.BoardZone && !me.IsDead) me[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
        }

        // WW_402 Spell mode (tag 1): deal 2 to a random enemy, draw a Naga, switch back to Naga mode (tag 2).
        private static void BlindeyeSpell(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            if (me[GameTag.TAG_SCRIPT_DATA_NUM_1] != 1) return;
            ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2).Process(game, controller, source, target, stack);
            var naga = new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.NAGA));
            ComplexTask.DrawFromDeck(1, naga).Process(game, controller, source, target, stack);
            if (me.Zone == controller.BoardZone && !me.IsDead) me[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
        }

        // WW_400: two d6 rolls, then one Discover per die (a third when the dice match), each over cards of that Cost.
        private static void SnakeEyes(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            int first = game.Random.Next(1, 7);
            int second = game.Random.Next(1, 7);
            game.OnRandomHappened(true);
            game.OnRandomHappened(true);
            var costs = new List<int> { first, second };
            if (first == second) costs.Add(first);
            foreach (int cost in costs)
            {
                if (game.State != State.RUNNING) break;
                OpenCostDiscover(game, controller, source, stack, cost);
            }
        }

        // WW_400 / WW_400t1..t6: Discover a card of exactly <paramref name="cost"/> from the implemented Wild pool.
        private static void OpenCostDiscover(Game game, Controller controller, IEntity source, TaskStack stack, int cost)
        {
            var pool = RandomCardTask.GetCardList(source, CardType.INVALID, controller: controller)
                .Where(c => c.Cost == cost).ToArray();
            if (pool.Length == 0) return;
            Card[] offers = pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
            if (offers.Length == 0) return;
            new EffectContext(game, controller.Id, source.Id, stack: stack).Discover(offers, ChoiceAction.HAND);
        }

        private static void RegisterRolledToken(Card card, string id, int cost)
        {
            Require(card, id, CardType.SPELL, cost, 0, 0, CardClass.DEMONHUNTER, Rarity.INVALID);
            Require(!card.Collectible, id, "non-collectible Rolled token");
            card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => OpenCostDiscover(g, c, s, stack, cost))
            };
        }

        // ---------------------------------------------------------------- printed data assertions

        private static void Require(Card card, string id, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity)
        {
            if (card.Id != id || card.Type != type || card.Cost != cost || card.Class != cardClass ||
                card.Rarity != rarity || (int)card.Set != WildWest ||
                (type == CardType.MINION && (card.ATK != atk || card.Health != health)))
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name)
        {
            if (card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != WildWest || card.Collectible)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }
    }
}
