using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// REVENDRETH (Murder at Castle Nathria, set 1691) batch. Each registration pins the official printed
    /// definition before attaching its script. The Infuse entries reuse the shared in-hand progress rule
    /// (<see cref="HandProgressRules"/>, HandProgressMode.FriendlyMinionDeaths), which advances by one for every
    /// friendly minion death while the card sits in hand and swaps the entity to its official infused token.
    /// </summary>
    internal static class WildRevendrethBatch
    {
        private const int Revendreth = 1691;
        private const string SilverHandRecruit = "CS2_101t";
        // GameTag 1965 is the exported "is an Imp" marker (already used by CoreFlameImp / CoreVulgarHomunculus).
        private static readonly GameTag ImpTag = (GameTag)1965;
        // Pre-37.0 base rows for these collectible Wild Imps predate tag 1965; their current CORE printings carry it.
        // Keep the legacy printings eligible for "Imp you control" text exactly as the retail Imp tag does.
        private static readonly HashSet<string> LegacyImpIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "EX1_319", "EX1_597", "GIL_608"
        };
        private static bool IsImpCard(Card card) => card[ImpTag] == 1
            || LegacyImpIds.Any(id => card.IsSameCardAs(Cards.FromId(id)));
        private static bool IsImp(Minion minion) => IsImpCard(minion.Card);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    configure(card);
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                });
            }

            CompleteRevendreth.Apply(Add);

            void Token(int dbf, string id, Action<Card> configure = null) => Add(dbf, id, card =>
            {
                configure?.Invoke(card);
            });

            void Infuse(int dbf, string id, string tokenId, int count, Action<Card> configure,
                HandProgressMode mode = HandProgressMode.FriendlyMinionDeaths)
            {
                Add(dbf, id, card =>
                {
                    // The exported counter (TAG_SCRIPT_DATA_NUM_1) is the printed Infuse amount and must agree with
                    // the declaration checked by Cards' static initializer.
                    if (card[GameTag.TAG_SCRIPT_DATA_NUM_1] != count)
                        throw new InvalidOperationException("Unexpected printed Infuse amount: " + id);
                    configure(card);
                    card.Power ??= new Power();
                    card.HandProgress = new HandProgressDefinition(tokenId, count, mode);
                });
            }

            // ============================================================ SHAMAN / NEUTRAL / WARRIOR / MAGE locations

            // [REV_983] Great Hall — 2-mana Paladin Rare location, 3 Durability.
            // Set a minion's Attack and Health to 3.
            Add(82316, "REV_983", card =>
            {
                Require(card, "Great Hall", CardType.LOCATION, 2, 0, 3, CardClass.PALADIN, Rarity.RARE, Revendreth);
                card.Power = new Power { LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = ComplexTask.Create(new AddEnchantmentTask("REV_983e", EntityType.TARGET),
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                } };
            });
            Add(84047, "REV_983e", card =>
            {
                RequireEnchantment(card, "Good Food", CardClass.PALADIN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(3), Effects.SetMaxHealth(3)) };
            });

            // [REV_602] Nightcloak Sanctum — 3-mana Mage Rare location, 3 Durability.
            // Freeze a minion. Summon a 2/2 Volatile Skeleton.
            Add(84356, "REV_602", card =>
            {
                Require(card, "Nightcloak Sanctum", CardType.LOCATION, 3, 0, 3, CardClass.MAGE, Rarity.RARE, Revendreth);
                card.Power = new Power { LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = ComplexTask.Create(ComplexTask.Freeze(EntityType.TARGET),
                        new SummonTask("REV_845", SummonSide.SPELL),
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                } };
            });

            // [REV_750] Sinstone Graveyard — 3-mana Rogue Rare location, 2 Durability.
            // Summon a @/@ Ghost. (Has +1/+1 for each other card you played this turn!)
            Add(82369, "REV_750", card =>
            {
                Require(card, "Sinstone Graveyard", CardType.LOCATION, 3, 0, 2, CardClass.ROGUE, Rarity.RARE, Revendreth);
                card.Power = new Power { LocationActivation = new LocationActivation
                {
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        // "Each other card you played this turn" excludes the Graveyard itself when it was played
                        // this turn; on later turns it is not among this turn's played cards, so all count.
                        // Activating a location is not a card play.
                        int ownPlay = c.CardsPlayedThisTurn.Any(card => card.IsSameCardAs(s.Card)) ? 1 : 0;
                        int bonus = Math.Max(0, c.NumCardsPlayedThisTurn - ownPlay);
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        int id = ctx.SummonAtLocation("REV_750t2");
                        if (g.IdEntityDic.TryGetValue(id, out var summoned) && summoned is Minion ghost)
                        {
                            ghost.AttackDamage = 1 + bonus;
                            ghost.BaseHealth = 1 + bonus;
                        }
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE)
                            .Process(g, c, s, t, stack);
                    })
                } };
            });
            Token(82371, "REV_750t2", card =>
            {
                RequireToken(card, "Haunted Conscience", CardType.MINION, 1, 1, 1, CardClass.ROGUE, Revendreth);
            });

            // [REV_371] Vile Library — 2-mana Warlock Rare location, 2 Durability.
            // Give a friendly minion +1/+1. Repeat for each Imp you control.
            Add(79147, "REV_371", card =>
            {
                Require(card, "Vile Library", CardType.LOCATION, 2, 0, 2, CardClass.WARLOCK, Rarity.RARE, Revendreth);
                card.Power = new Power { LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, target) => target is Minion m && m.Controller == c,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion victim) || victim.Zone != c.BoardZone) return;
                        int repeats = 1 + c.BoardZone.GetAll().Count(IsImp);
                        for (int i = 0; i < repeats; i++)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_371e"), (IPlayable)s, victim);
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE)
                            .Process(g, c, s, t, stack);
                    })
                } };
            });
            Add(79434, "REV_371e", card =>
            {
                RequireEnchantment(card, "Imp Power", CardClass.WARLOCK, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
            });

            // [REV_923] Muck Pools — 1-mana Shaman Rare location, 3 Durability.
            // Transform a friendly minion into one that costs (1) more.
            Add(76981, "REV_923", card =>
            {
                Require(card, "Muck Pools", CardType.LOCATION, 1, 0, 3, CardClass.SHAMAN, Rarity.RARE, Revendreth);
                card.Power = new Power { LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, target) => target is Minion m && m.Controller == c,
                    Task = ComplexTask.Create(new TransformMinionTask(EntityType.TARGET, 1),
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                } };
            });

            // [REV_990] Sanguine Depths — 1-mana Warrior Rare location: Deal 1 damage to a minion and give it +2 Attack.
            // Same printed effect as CORE_REV_990 (SanguineDepths); reuse its tested module.
            register(82313, "REV_990", card =>
            {
                Require(card, "Sanguine Depths", CardType.LOCATION, 1, 0, 3, CardClass.WARRIOR, Rarity.RARE, Revendreth);
                SanguineDepths.Configure(card);
            });

            // ============================================================ REUSED CORE MODULES (REV original printings)

            // [REV_023] Demolition Renovator — 3-mana 3/3 Neutral Epic minion, Tradeable, Battlecry: Destroy an enemy location.
            register(79990, "REV_023", card =>
            {
                Require(card, "Demolition Renovator", CardType.MINION, 3, 3, 3, CardClass.NEUTRAL, Rarity.EPIC, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.TRADEABLE] != 1 || card[GameTag.DECK_ACTION_COST] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: REV_023");
                DemolitionRenovator.Configure(card);
            });

            // [REV_308] Maze Guide — 2-mana 1/1 Neutral Common minion: Battlecry: Summon a random 2-Cost minion.
            register(77491, "REV_308", card =>
            {
                Require(card, "Maze Guide", CardType.MINION, 2, 1, 1, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_308");
                // Same effect, pool (two-cost minions) and recipe declaration as CORE_REV_308.
                MazeGuide.Configure(card);
            });

            // [REV_946] Steamcleaner and [CORE_REV_946] are a verified reprint pair (VerifiedReprints.tsv): the
            // Wild printing inherits its implemented behaviour from CORE_REV_946 automatically, so REV_946 must
            // not be registered separately. Its proof below exercises the inherited behaviour.

            // ============================================================ DRUID / NEUTRAL SIMPLE SPELLS & MINIONS

            // [REV_307] Natural Causes — 2-mana Druid Common Nature spell: Deal $2 damage. Summon a 2/2 Treant.
            // Spell Damage applies to the $2 damage; the Treant is the set's official 2/2 Treant token (REV_336t2).
            Add(77490, "REV_307", card =>
            {
                Require(card, "Natural Causes", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 4 || card[GameTag.COLLECTIBLE] != 1)
                    throw new InvalidOperationException("Unexpected printed data: REV_307");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                    new SummonTask("REV_336t2", SummonSide.SPELL).Process(g, c, s, t, stack);
                }) };
            });

            // [REV_351] Roosting Gargoyle — 2-mana 2/3 Neutral Common minion.
            // Battlecry: Give a friendly Beast +2 Attack. (Target is optional when no friendly Beast exists.)
            Add(78267, "REV_351", card =>
            {
                Require(card, "Roosting Gargoyle", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_351");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                    { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.BEAST }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_351e", EntityType.TARGET) };
            });
            Add(85055, "REV_351e", card =>
            {
                RequireEnchantment(card, "Invigorated", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
            });

            // ============================================================ DEATHRATTLE TOKENS

            // [REV_356] Batty Guest — 1-mana 1/1 Hunter Common: Deathrattle: Summon a 2/1 Bat.
            // The official related token is REV_350t Thirsty Bat (COLLECTION_RELATED_CARD_DATABASE_ID 78265).
            Add(78273, "REV_356", card =>
            {
                Require(card, "Batty Guest", CardType.MINION, 1, 1, 1, CardClass.HUNTER, Rarity.COMMON, Revendreth);
                if (card[GameTag.DEATHRATTLE] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_356");
                card.Power = new Power { DeathrattleTask = new SummonTask("REV_350t") };
            });
            Token(78265, "REV_350t", card =>
            {
                RequireToken(card, "Thirsty Bat", CardType.MINION, 1, 2, 1, CardClass.HUNTER, Revendreth);
                if (!card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed race: REV_350t");
            });

            // [REV_012] Bog Beast — 6-mana 3/6 Neutral Common Taunt: Deathrattle: Summon a 2/4 Muckmare with Taunt.
            Add(79557, "REV_012", card =>
            {
                Require(card, "Bog Beast", CardType.MINION, 6, 3, 6, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (!card.Taunt || card[GameTag.DEATHRATTLE] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: REV_012");
                card.Power = new Power { DeathrattleTask = new SummonTask("REV_012t") };
            });
            Token(79558, "REV_012t", card =>
            {
                RequireToken(card, "Muckmare", CardType.MINION, 3, 2, 4, CardClass.NEUTRAL, Revendreth);
                if (!card.Taunt) throw new InvalidOperationException("Unexpected printed keywords: REV_012t");
            });

            // [REV_375] Stoneborn General — 10-mana 8/8 Neutral Common Rush: Deathrattle: Summon an 8/8 Gravewing with Rush.
            Add(79532, "REV_375", card =>
            {
                Require(card, "Stoneborn General", CardType.MINION, 10, 8, 8, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (!card.Rush || card[GameTag.DEATHRATTLE] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: REV_375");
                card.Power = new Power { DeathrattleTask = new SummonTask("REV_375t") };
            });
            Token(79533, "REV_375t", card =>
            {
                RequireToken(card, "Gravewing", CardType.MINION, 8, 8, 8, CardClass.NEUTRAL, Revendreth);
                if (!card.Rush) throw new InvalidOperationException("Unexpected printed keywords: REV_375t");
            });

            // [REV_936] Crud Caretaker — 4-mana 1/1 Shaman Common: Battlecry: Summon a 3/5 Elemental with Taunt.
            Add(77428, "REV_936", card =>
            {
                Require(card, "Crud Caretaker", CardType.MINION, 4, 1, 1, CardClass.SHAMAN, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_936");
                card.Power = new Power { PowerTask = new SummonTask("REV_936t", SummonSide.SPELL) };
            });
            Token(79529, "REV_936t", card =>
            {
                RequireToken(card, "Untreated Filth", CardType.MINION, 4, 3, 5, CardClass.SHAMAN, Revendreth);
                if (!card.Taunt || !card.IsRace(Race.ELEMENTAL))
                    throw new InvalidOperationException("Unexpected printed data: REV_936t");
            });

            // [REV_845] Volatile Skeleton — 2-mana 2/2 Neutral Common Undead: Deathrattle: Deal 2 damage to a random enemy.
            Add(84169, "REV_845", card =>
            {
                Require(card, "Volatile Skeleton", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.DEATHRATTLE] != 1 || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed keywords: REV_845");
                card.Power = new Power { DeathrattleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2) };
            });

            // [REV_251] Sinrunner — 5-mana 6/5 Neutral Common Undead Beast: Deathrattle: Destroy a random enemy minion.
            Add(77308, "REV_251", card =>
            {
                Require(card, "Sinrunner", CardType.MINION, 5, 6, 5, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.DEATHRATTLE] != 1 || !card.IsRace(Race.UNDEAD) || !card.IsRace(Race.BEAST))
                    throw new InvalidOperationException("Unexpected printed data: REV_251");
                card.Power = new Power { DeathrattleTask = ComplexTask.Create(
                    new RandomTask(1, EntityType.OP_MINIONS), new DestroyTask(EntityType.STACK)) };
            });

            // [REV_505] Cold Case — 4-mana Mage Common Frost spell: Summon two 2/2 Volatile Skeletons. Gain 4 Armor.
            Add(77659, "REV_505", card =>
            {
                Require(card, "Cold Case", CardType.SPELL, 4, 0, 0, CardClass.MAGE, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 3) throw new InvalidOperationException("Unexpected spell school: REV_505");
                card.Power = new Power { PowerTask = ComplexTask.Create(
                    new SummonTask("REV_845", 2, SummonSide.SPELL), new ArmorTask(4)) };
            });

            // ============================================================ END-OF-TURN / HAND BUFF / SECRET / BRANCHING

            // [REV_839] Sinstone Totem — 1-mana 0/3 Neutral Common Totem: At the end of your turn, gain +1 Health.
            Add(78532, "REV_839", card =>
            {
                Require(card, "Sinstone Totem", CardType.MINION, 1, 0, 3, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (!card.IsRace(Race.TOTEM) || card[GameTag.TRIGGER_VISUAL] != 1)
                    throw new InvalidOperationException("Unexpected printed data: REV_839");
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new AddEnchantmentTask("REV_839e", EntityType.SOURCE)
                } };
            });
            Add(79580, "REV_839e", card =>
            {
                RequireEnchantment(card, "Sinful Stones", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(1)) };
            });

            // [REV_338] Dredger Staff — 1-mana 1/2 Neutral Common: Battlecry: Give minions in your hand +1 Health.
            Add(78373, "REV_338", card =>
            {
                Require(card, "Dredger Staff", CardType.MINION, 1, 1, 2, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_338");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var minion in c.HandZone.OfType<Minion>().ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("REV_338e"), (IPlayable)s, minion);
                }) };
            });
            Add(87071, "REV_338e", card =>
            {
                RequireEnchantment(card, "Carving Time", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(1)) };
            });

            // [REV_900] Scuttlebutt Ghoul — 4-mana 2/5 Neutral Common Taunt: Battlecry: If you control a Secret, summon a copy of this.
            Add(75868, "REV_900", card =>
            {
                Require(card, "Scuttlebutt Ghoul", CardType.MINION, 4, 2, 5, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (!card.Taunt || card[GameTag.BATTLECRY] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: REV_900");
                card.Power = new Power { PowerTask = ComplexTask.Conditional(SelfCondition.IsControllingSecret,
                    new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT)) };
            });

            // [MAW_028] Mawsworn Bailiff — 5-mana 4/4 Warrior Common Taunt: Battlecry: If you have 4 or more Armor, gain +4/+4.
            Add(79771, "MAW_028", card =>
            {
                Require(card, "Mawsworn Bailiff", CardType.MINION, 5, 4, 4, CardClass.WARRIOR, Rarity.COMMON, Revendreth);
                if (!card.Taunt || card[GameTag.BATTLECRY] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: MAW_028");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.Hero.Armor >= 4)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("MAW_028e2"), (IPlayable)s, (IPlayable)s);
                }) };
            });
            Add(86899, "MAW_028e2", card =>
            {
                RequireEnchantment(card, "This Man Is Charged!", CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(4)) };
            });

            // [MAW_008] Sightless Magistrate — 4-mana 5/4 Neutral Common: Battlecry: Both players draw until they have 5 cards.
            Add(79549, "MAW_008", card =>
            {
                Require(card, "Sightless Magistrate", CardType.MINION, 4, 5, 4, CardClass.DEMONHUNTER, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: MAW_008");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    // The active player draws first, then the opponent; each fills to exactly five cards.
                    foreach (var player in new[] { c, c.Opponent })
                    {
                        int need = 5 - player.HandZone.Count;
                        if (need > 0 && g.State == State.RUNNING)
                            new DrawTask(need).Process(g, player, s, t, stack);
                    }
                }) };
            });

            // [MAW_027] Call to the Stand — 1-mana Warrior Common spell: Your opponent summons a random minion from their hand.
            Add(79770, "MAW_027", card =>
            {
                Require(card, "Call to the Stand", CardType.SPELL, 1, 0, 0, CardClass.WARRIOR, Rarity.COMMON, Revendreth);
                // Same hand-summon pipeline as Dirty Rat, without the caster's own Taunt body.
                card.Power = new Power { PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.OP_HERO, SelfCondition.IsNotBoardFull),
                    new FlagTask(true, ComplexTask.Create(
                        new IncludeTask(EntityType.OP_HAND),
                        new FilterStackTask(SelfCondition.IsMinion),
                        new RandomTask(1, EntityType.STACK),
                        new RemoveFromHand(EntityType.STACK),
                        new SummonOpTask()))) };
            });

            // ============================================================ COPIES / RECRUITS / ORDER / IMP SYNERGY

            // [REV_517] Criminal Lineup — 8-mana Shaman Common spell: Choose a friendly minion. Summon 3 copies of it. Overload: (2).
            Add(79531, "REV_517", card =>
            {
                Require(card, "Criminal Lineup", CardType.SPELL, 8, 0, 0, CardClass.SHAMAN, Rarity.COMMON, Revendreth);
                if (card[GameTag.OVERLOAD] != 1 || card[(GameTag)2731] != 2)
                    throw new InvalidOperationException("Unexpected printed overload data: REV_517");
                // The 37.x export stores Overload as a keyword flag (215=1) and its amount in tag 2731; the engine reads Card.Overload.
                card.Overload = 2;
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(t is Minion victim) || victim.Zone != c.BoardZone) return;
                    for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                        Generic.Copy(c, (IPlayable)s, victim, Zone.PLAY);
                }) };
            });

            // [REV_334] Burden of Pride — 4-mana Warrior Epic spell: Summon three 1/3 Jailers with Taunt. If you have 20 or less Health, give them +1/+1.
            Add(78222, "REV_334", card =>
            {
                Require(card, "Burden of Pride", CardType.SPELL, 4, 0, 0, CardClass.WARRIOR, Rarity.EPIC, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var summoned = new List<Minion>();
                    for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                    {
                        var jailer = (Minion)Entity.FromCard(c, Cards.FromId("REV_334t"),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.SummonBlock(g, jailer, -1, s);
                        summoned.Add(jailer);
                    }
                    if (c.Hero.Health <= 20)
                        foreach (var jailer in summoned)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_334e"), (IPlayable)s, jailer);
                }) };
            });
            Token(78241, "REV_334t", card =>
            {
                RequireToken(card, "Sanguine Jailer", CardType.MINION, 2, 1, 3, CardClass.WARRIOR, Revendreth);
                if (!card.Taunt) throw new InvalidOperationException("Unexpected printed keywords: REV_334t");
            });
            Add(78243, "REV_334e", card =>
            {
                RequireEnchantment(card, "Empowered", CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
            });

            // [MAW_015] Jury Duty — 3-mana Paladin Common spell: Summon two Silver Hand Recruits. Give your Silver Hand Recruits +1/+1.
            Add(78145, "MAW_015", card =>
            {
                Require(card, "Jury Duty", CardType.SPELL, 3, 0, 0, CardClass.PALADIN, Rarity.COMMON, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    new SummonTask(SilverHandRecruit, 2, SummonSide.SPELL).Process(g, c, s, t, stack);
                    foreach (var recruit in c.BoardZone.GetAll().Where(m => SelfCondition.IsSilverHandRecruit.Eval(m)).ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("MAW_015e"), (IPlayable)s, recruit);
                }) };
            });
            Add(79601, "MAW_015e", card =>
            {
                RequireEnchantment(card, "Jury Summons", CardClass.PALADIN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
            });

            // [REV_842] Promotion — 1-mana Paladin Epic spell: Give a Silver Hand Recruit +3/+3 and Taunt.
            Add(79741, "REV_842", card =>
            {
                Require(card, "Promotion", CardType.SPELL, 1, 0, 0, CardClass.PALADIN, Rarity.EPIC, Revendreth);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.SourceTargetingPredicate = (source, target) =>
                    target is Minion m && m.Controller == source.Controller && SelfCondition.IsSilverHandRecruit.Eval(m);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_842e", EntityType.TARGET) };
            });
            Add(79743, "REV_842e", card =>
            {
                RequireEnchantment(card, "Promoted", CardClass.PALADIN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3), Effects.TauntEff) };
            });

            // [REV_952] Sinful Sous Chef — 1-mana 2/1 Paladin Common Undead: Deathrattle: Add 2 Silver Hand Recruits to your hand.
            Add(78143, "REV_952", card =>
            {
                Require(card, "Sinful Sous Chef", CardType.MINION, 1, 2, 1, CardClass.PALADIN, Rarity.COMMON, Revendreth);
                if (card[GameTag.DEATHRATTLE] != 1 || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed data: REV_952");
                card.Power = new Power { DeathrattleTask = new AddCardTo(SilverHandRecruit, EntityType.HAND, 2) };
            });

            // [MAW_016] Order in the Court — 4-mana Paladin Rare spell: Reorder your deck from highest Cost to lowest Cost. Draw a card.
            Add(78144, "MAW_016", card =>
            {
                Require(card, "Order in the Court", CardType.SPELL, 4, 0, 0, CardClass.PALADIN, Rarity.RARE, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    // Same in-place reorder as Lorekeeper Polkelt: Draw takes the last entry, so ascending order puts the
                    // highest Cost card on top; equal-Cost ties are randomized once up front.
                    List<IPlayable> deck = c.DeckZone.ToList();
                    if (deck.Count >= 2)
                    {
                        if (deck.GroupBy(playable => playable.Cost).Any(group => group.Count() > 1))
                        {
                            deck.Shuffle(g.Random);
                            g.OnRandomHappened(true);
                        }
                        IPlayable[] ordered = deck.OrderBy(playable => playable.Cost).ToArray();
                        for (int i = 0; i < ordered.Length; i++) c.DeckZone.SetEntity(i, ordered[i]);
                    }
                    new DrawTask(1).Process(g, c, s, t, stack);
                }) };
            });

            // [REV_249] The Light! It Burns! — 1-mana Priest Common Holy spell: Deal damage to a minion equal to its Attack.
            // AFFECTED_BY_SPELL_POWER=1: Spell Damage is added to the Attack-derived damage (Shadowflame's pattern).
            Add(77305, "REV_249", card =>
            {
                Require(card, "The Light! It Burns!", CardType.SPELL, 1, 0, 0, CardClass.PRIEST, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 5 || card[GameTag.AFFECTED_BY_SPELL_POWER] != 1)
                    throw new InvalidOperationException("Unexpected printed data: REV_249");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = ComplexTask.Create(
                    new GetGameTagTask(GameTag.ATK, EntityType.TARGET),
                    new DamageNumberTask(EntityType.TARGET, spellDmg: true)) };
            });

            // [REV_242] Flustered Librarian — 1-mana 1/3 Warlock Common: Has +1 Attack for each Imp you control.
            Add(77057, "REV_242", card =>
            {
                Require(card, "Flustered Librarian", CardType.MINION, 1, 1, 3, CardClass.WARLOCK, Rarity.COMMON, Revendreth);
                card.Power = new Power { Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                    p => p.Controller.BoardZone.GetAll().Count(IsImp)) };
            });

            // [REV_245] Impending Catastrophe — 2-mana Warlock Epic Shadow spell: Draw a card. Repeat for each Imp you control.
            Add(77055, "REV_245", card =>
            {
                Require(card, "Impending Catastrophe", CardType.SPELL, 2, 0, 0, CardClass.WARLOCK, Rarity.EPIC, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 6) throw new InvalidOperationException("Unexpected spell school: REV_245");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int imps = c.BoardZone.GetAll().Count(IsImp);
                    new DrawTask(1 + imps).Process(g, c, s, t, stack);
                }) };
            });

            // [REV_837] Muck Plumber — 5-mana 5/5 Neutral Common: ALL minions cost (2) more.
            // Same both-hands minion surcharge as CaptiveNathrezim / Mana Wraith.
            Add(78133, "REV_837", card =>
            {
                Require(card, "Muck Plumber", CardType.MINION, 5, 5, 5, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                card.Power = new Power { Aura = new Aura(AuraType.HANDS, Effects.AddCost(2))
                {
                    Condition = SelfCondition.IsMinion
                } };
            });

            // [REV_930] Crazed Wretch — 2-mana 1/4 Warrior Common: Has +2 Attack and Charge while damaged.
            Add(77244, "REV_930", card =>
            {
                Require(card, "Crazed Wretch", CardType.MINION, 2, 1, 4, CardClass.WARRIOR, Rarity.COMMON, Revendreth);
                if (card[GameTag.ENRAGED] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_930");
                card.Power = new Power { Aura = new EnrageEffect(AuraType.SELF, "REV_930e") };
            });
            Add(77295, "REV_930e", card =>
            {
                RequireEnchantment(card, "Angry", CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Charge) };
            });

            // [MAW_020] Scribbling Stenographer — 6-mana 4/4 Rogue Rare Rush: Costs (1) less for each card you've played this turn.
            Add(79612, "MAW_020", card =>
            {
                Require(card, "Scribbling Stenographer", CardType.MINION, 6, 4, 4, CardClass.ROGUE, Rarity.RARE, Revendreth);
                if (!card.Rush) throw new InvalidOperationException("Unexpected printed keywords: MAW_020");
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsPlayedThisTurn) };
            });

            // [REV_917] Carving Chisel — 2-mana 1/3 Shaman Common weapon: After your hero attacks, summon a random basic Totem.
            Add(76970, "REV_917", card =>
            {
                Require(card, "Carving Chisel", CardType.WEAPON, 2, 1, 3, CardClass.SHAMAN, Rarity.COMMON, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = ComplexTask.SummonRandomBasicTotem
                } };
            });

            // [MAW_029] Weapons Expert — 3-mana 3/2 Warrior Rare: Battlecry: If you have a weapon equipped, give it +1/+1. Otherwise, draw a weapon.
            Add(79772, "MAW_029", card =>
            {
                Require(card, "Weapons Expert", CardType.MINION, 3, 3, 2, CardClass.WARRIOR, Rarity.RARE, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: MAW_029");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.Hero.Weapon != null)
                        new AddEnchantmentTask("MAW_029e2", EntityType.WEAPON).Process(g, c, s, t, stack);
                    else
                        ComplexTask.DrawFromDeck(1, SelfCondition.IsWeapon).Process(g, c, s, t, stack);
                }) };
            });
            Add(86221, "MAW_029e2", card =>
            {
                RequireEnchantment(card, "Sharpened", CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1),
                    new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) };
            });

            // [REV_840] Deathborne — 6-mana Mage Rare Frost spell: Deal $2 damage to all minions. Summon a 2/2 Volatile Skeleton for each killed.
            Add(79482, "REV_840", card =>
            {
                Require(card, "Deathborne", CardType.SPELL, 6, 0, 0, CardClass.MAGE, Rarity.RARE, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 3) throw new InvalidOperationException("Unexpected spell school: REV_840");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var targets = c.BoardZone.GetAll().Concat(c.Opponent.BoardZone.GetAll()).ToArray();
                    new DamageTask(2, EntityType.ALLMINIONS, spellDmg: true).Process(g, c, s, t, stack);
                    g.DeathProcessingAndAuraUpdate();
                    int killed = targets.Count(m => m.IsDead || m.Zone?.Type != Zone.PLAY);
                    if (killed > 0)
                        new SummonTask("REV_845", killed, SummonSide.SPELL).Process(g, c, s, t, stack);
                }) };
            });

            // [REV_372] Shadow Waltz — 5-mana Warlock Common Shadow spell: Summon a 3/5 Shadow with Taunt. If a minion died this turn, summon another.
            Add(79108, "REV_372", card =>
            {
                Require(card, "Shadow Waltz", CardType.SPELL, 5, 0, 0, CardClass.WARLOCK, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 6) throw new InvalidOperationException("Unexpected spell school: REV_372");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    bool died = c.NumFriendlyMinionsThatDiedThisTurn + c.Opponent.NumFriendlyMinionsThatDiedThisTurn > 0;
                    new SummonTask("REV_372t", died ? 2 : 1, SummonSide.SPELL).Process(g, c, s, t, stack);
                }) };
            });
            Token(79109, "REV_372t", card =>
            {
                RequireToken(card, "Twirling Shadow", CardType.MINION, 5, 3, 5, CardClass.WARLOCK, Revendreth);
                if (!card.Taunt || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed data: REV_372t");
            });

            // [REV_827] Sticky Situation — 2-mana Rogue Common Secret: After your opponent casts a spell, summon a 3/4 Spider with Stealth.
            Add(77150, "REV_827", card =>
            {
                Require(card, "Sticky Situation", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.COMMON, Revendreth);
                if (card[GameTag.SECRET] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_827");
                // Cat Trick's AFTER_CAST phase: the Secret resolves after the enemy spell finishes and reveals itself.
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = ComplexTask.Secret(new SummonTask("REV_827t", SummonSide.SPELL))
                } };
            });
            Token(77153, "REV_827t", card =>
            {
                RequireToken(card, "Tomb Crawler", CardType.MINION, 3, 3, 4, CardClass.ROGUE, Revendreth);
                if (!card.Stealth || !card.IsRace(Race.BEAST))
                    throw new InvalidOperationException("Unexpected printed data: REV_827t");
            });

            // ============================================================ INFUSE BATCH (in-hand friendly minion deaths)
            // Each Infuse card keeps its base effect while TAG_SCRIPT_DATA_NUM_1 > 0 and swaps to its official
            // infused token when the counter reaches zero. The shared HandProgressRules handles the counter,
            // hand-residence scoping, clone/snapshot and the definition swap; non-Infuse replacements are not offered.

            // [REV_013] Stoneborn Accuser — 5-mana 5/5 Neutral Common. Infuse (5): Gain "Battlecry: Deal 5 damage."
            Infuse(79559, "REV_013", "REV_013t", 5, card =>
            {
                Require(card, "Stoneborn Accuser", CardType.MINION, 5, 5, 5, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                card.Power = new Power();
            });
            Token(79561, "REV_013t", card =>
            {
                RequireToken(card, "Stoneborn Accuser", CardType.MINION, 5, 5, 5, CardClass.NEUTRAL, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_013t");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new DamageTask(5, EntityType.TARGET) };
            });

            // [REV_019] Famished Fool — 5-mana 3/5 Neutral Rare: Battlecry: Draw a card. Infuse (4): Draw 3 instead.
            Infuse(79932, "REV_019", "REV_019t", 4, card =>
            {
                Require(card, "Famished Fool", CardType.MINION, 5, 3, 5, CardClass.NEUTRAL, Rarity.RARE, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_019");
                card.Power = new Power { PowerTask = new DrawTask(1) };
            });
            Token(79933, "REV_019t", card =>
            {
                RequireToken(card, "Famished Fool", CardType.MINION, 5, 3, 5, CardClass.NEUTRAL, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_019t");
                card.Power = new Power { PowerTask = new DrawTask(3) };
            });

            // [REV_244] Mischievous Imp — 4-mana 3/3 Warlock Rare Imp: Battlecry: Summon a copy of this.
            // Infuse (3): Summon two copies instead.
            Infuse(77056, "REV_244", "REV_244t", 3, card =>
            {
                Require(card, "Mischievous Imp", CardType.MINION, 4, 3, 3, CardClass.WARLOCK, Rarity.RARE, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[ImpTag] != 1 || !card.IsRace(Race.DEMON))
                    throw new InvalidOperationException("Unexpected printed data: REV_244");
                card.Power = new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT) };
            });
            Token(78361, "REV_244t", card =>
            {
                RequireToken(card, "Mischievous Imp", CardType.MINION, 4, 3, 3, CardClass.WARLOCK, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[ImpTag] != 1 || !card.IsRace(Race.DEMON))
                    throw new InvalidOperationException("Unexpected printed data: REV_244t");
                card.Power = new Power { PowerTask = ComplexTask.Create(
                    new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT),
                    new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT)) };
            });

            // [REV_252] Clean the Scene — 5-mana Priest Rare Holy spell: Destroy all minions with 3 or less Attack.
            // Infuse (3): 6 or less.
            Infuse(77370, "REV_252", "REV_252t", 3, card =>
            {
                Require(card, "Clean the Scene", CardType.SPELL, 5, 0, 0, CardClass.PRIEST, Rarity.RARE, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 5) throw new InvalidOperationException("Unexpected spell school: REV_252");
                card.Power = new Power { PowerTask = DestroyMinionsAtMost(3) };
            });
            Token(79977, "REV_252t", card =>
            {
                RequireToken(card, "Clean the Scene", CardType.SPELL, 5, 0, 0, CardClass.PRIEST, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 5) throw new InvalidOperationException("Unexpected spell school: REV_252t");
                card.Power = new Power { PowerTask = DestroyMinionsAtMost(6) };
            });

            // [REV_336] Plot of Sin — 3-mana Druid Rare Nature spell: Summon two 2/2 Treants. Infuse (5): Two 5/5 Ancients instead.
            Infuse(78261, "REV_336", "REV_336t4", 5, card =>
            {
                Require(card, "Plot of Sin", CardType.SPELL, 3, 0, 0, CardClass.DRUID, Rarity.RARE, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 4) throw new InvalidOperationException("Unexpected spell school: REV_336");
                card.Power = new Power { PowerTask = new SummonTask("REV_336t2", 2, SummonSide.SPELL) };
            });
            Token(86213, "REV_336t2", card =>
            {
                RequireToken(card, "Treant", CardType.MINION, 1, 2, 2, CardClass.DRUID, Revendreth);
            });
            Token(86214, "REV_336t3", card =>
            {
                RequireToken(card, "Ancient", CardType.MINION, 5, 5, 5, CardClass.DRUID, Revendreth);
            });
            Token(86776, "REV_336t4", card =>
            {
                RequireToken(card, "Plot of Sin", CardType.SPELL, 3, 0, 0, CardClass.DRUID, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 4) throw new InvalidOperationException("Unexpected spell school: REV_336t4");
                card.Power = new Power { PowerTask = new SummonTask("REV_336t3", 2, SummonSide.SPELL) };
            });

            // [REV_350] Frenzied Fangs — 2-mana Hunter Common spell: Summon two 2/1 Bats. Infuse (3): Give them +1/+2.
            Infuse(78264, "REV_350", "REV_350t2", 3, card =>
            {
                Require(card, "Frenzied Fangs", CardType.SPELL, 2, 0, 0, CardClass.HUNTER, Rarity.COMMON, Revendreth);
                card.Power = new Power { PowerTask = new SummonTask("REV_350t", 2, SummonSide.SPELL) };
            });
            Add(78266, "REV_350e", card =>
            {
                RequireEnchantment(card, "Bloodthirsty", CardClass.HUNTER, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });
            Token(79832, "REV_350t2", card =>
            {
                RequireToken(card, "Frenzied Fangs", CardType.SPELL, 2, 0, 0, CardClass.HUNTER, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var bats = new List<Minion>();
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                    {
                        var bat = (Minion)Entity.FromCard(c, Cards.FromId("REV_350t"),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.SummonBlock(g, bat, -1, s);
                        bats.Add(bat);
                    }
                    foreach (var bat in bats)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("REV_350e"), (IPlayable)s, bat);
                }) };
            });

            // [REV_352] Stonebound Gargon — 4-mana 3/5 Hunter Common Beast with Rush.
            // Infuse (3): Also damages the minions next to whomever this attacks. Shared CombatRules.Cleave flag.
            Infuse(78268, "REV_352", "REV_352t", 3, card =>
            {
                Require(card, "Stonebound Gargon", CardType.MINION, 4, 3, 5, CardClass.HUNTER, Rarity.COMMON, Revendreth);
                if (!card.Rush || !card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed data: REV_352");
                card.Power = new Power();
            });
            Token(78269, "REV_352t", card =>
            {
                RequireToken(card, "Stonebound Gargon", CardType.MINION, 4, 3, 5, CardClass.HUNTER, Revendreth);
                if (!card.Rush || !card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed data: REV_352t");
                card.Tags[CombatRules.Cleave] = 1;
                card.Power = new Power();
            });

            // [REV_601] Frozen Touch — 2-mana Mage Common Frost spell: Deal $3 damage. Infuse (3): Add a Frozen Touch to your hand.
            Infuse(84354, "REV_601", "REV_601t", 3, card =>
            {
                Require(card, "Frozen Touch", CardType.SPELL, 2, 0, 0, CardClass.MAGE, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 3) throw new InvalidOperationException("Unexpected spell school: REV_601");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new DamageTask(3, EntityType.TARGET, spellDmg: true) };
            });
            Token(84355, "REV_601t", card =>
            {
                RequireToken(card, "Frozen Touch", CardType.SPELL, 2, 0, 0, CardClass.MAGE, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 3) throw new InvalidOperationException("Unexpected spell school: REV_601t");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = ComplexTask.Create(
                    new DamageTask(3, EntityType.TARGET, spellDmg: true),
                    new AddCardTo("REV_601", EntityType.HAND)) };
            });

            // [REV_920] Convincing Disguise — 1-mana Shaman Rare spell: Transform a friendly minion into one that costs (2) more.
            // Infuse (4): Transform all friendly minions instead.
            Infuse(76975, "REV_920", "REV_920t", 4, card =>
            {
                Require(card, "Convincing Disguise", CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Rarity.RARE, Revendreth);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new TransformMinionTask(EntityType.TARGET, 2) };
            });
            Token(79460, "REV_920t", card =>
            {
                RequireToken(card, "Convincing Disguise", CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Revendreth);
                card.Power = new Power { PowerTask = new TransformMinionTask(EntityType.MINIONS, 2) };
            });

            // [REV_933] Imbued Axe — 3-mana Warrior Common 2/3 weapon: After your hero attacks, give your damaged minions
            // +1/+2. Infuse (2): +2/+2 instead.
            Infuse(77311, "REV_933", "REV_933t", 2, card =>
            {
                Require(card, "Imbued Axe", CardType.WEAPON, 3, 2, 3, CardClass.WARRIOR, Rarity.COMMON, Revendreth);
                card.Power = new Power { Trigger = ImbuedAxeTrigger("REV_933e") };
            });
            Add(77312, "REV_933e", card =>
            {
                RequireEnchantment(card, "Thirst for Blood", CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });
            Add(83538, "REV_933e2", card =>
            {
                RequireEnchantment(card, "Thirst for Blood", CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) };
            });
            Token(83537, "REV_933t", card =>
            {
                RequireToken(card, "Imbued Axe", CardType.WEAPON, 3, 2, 3, CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Trigger = ImbuedAxeTrigger("REV_933e2") };
            });

            // [REV_935] Party Favor Totem — 3-mana 0/3 Shaman Rare Totem: At the end of your turn, summon a random basic Totem.
            // Infuse (2): Summon two instead.
            Infuse(77366, "REV_935", "REV_935t", 2, card =>
            {
                Require(card, "Party Favor Totem", CardType.MINION, 3, 0, 3, CardClass.SHAMAN, Rarity.RARE, Revendreth);
                if (!card.IsRace(Race.TOTEM)) throw new InvalidOperationException("Unexpected printed data: REV_935");
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = ComplexTask.SummonRandomBasicTotem
                } };
            });
            Token(78524, "REV_935t", card =>
            {
                RequireToken(card, "Party Favor Totem", CardType.MINION, 3, 0, 3, CardClass.SHAMAN, Revendreth);
                if (!card.IsRace(Race.TOTEM)) throw new InvalidOperationException("Unexpected printed data: REV_935t");
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = ComplexTask.Create(ComplexTask.SummonRandomBasicTotem, ComplexTask.SummonRandomBasicTotem)
                } };
            });

            // [REV_956] Priest of the Deceased — 2-mana 2/3 Neutral Common Taunt. Infuse (3): Gain +2/+2 (official 4/5 token).
            Infuse(78153, "REV_956", "REV_956t", 3, card =>
            {
                Require(card, "Priest of the Deceased", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (!card.Taunt) throw new InvalidOperationException("Unexpected printed keywords: REV_956");
                card.Power = new Power();
            });
            Token(78436, "REV_956t", card =>
            {
                RequireToken(card, "Priest of the Deceased", CardType.MINION, 2, 4, 5, CardClass.NEUTRAL, Revendreth);
                if (!card.Taunt) throw new InvalidOperationException("Unexpected printed keywords: REV_956t");
                card.Power = new Power();
            });

            // [REV_957] Murlocula — 4-mana 3/4 Neutral Common Murloc with Lifesteal. Infuse (4): This costs (0).
            Infuse(78155, "REV_957", "REV_957t", 4, card =>
            {
                Require(card, "Murlocula", CardType.MINION, 4, 3, 4, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.LIFESTEAL] != 1 || !card.IsRace(Race.MURLOC))
                    throw new InvalidOperationException("Unexpected printed data: REV_957");
                card.Power = new Power();
            });
            Token(79536, "REV_957t", card =>
            {
                RequireToken(card, "Murlocula", CardType.MINION, 0, 3, 4, CardClass.NEUTRAL, Revendreth);
                if (card[GameTag.LIFESTEAL] != 1 || !card.IsRace(Race.MURLOC))
                    throw new InvalidOperationException("Unexpected printed data: REV_957t");
                card.Power = new Power();
            });

            // [REV_958] Buffet Biggun — 4-mana 2/4 Paladin Common: Battlecry: Summon two Silver Hand Recruits.
            // Infuse (3): Give them +2 Attack and Divine Shield.
            Infuse(78156, "REV_958", "REV_958t", 3, card =>
            {
                Require(card, "Buffet Biggun", CardType.MINION, 4, 2, 4, CardClass.PALADIN, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_958");
                card.Power = new Power { PowerTask = new SummonTask(SilverHandRecruit, 2, SummonSide.SPELL) };
            });
            Add(84349, "REV_958e", card =>
            {
                RequireEnchantment(card, "Served", CardClass.PALADIN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
            });
            Token(78390, "REV_958t", card =>
            {
                RequireToken(card, "Buffet Biggun", CardType.MINION, 4, 2, 4, CardClass.PALADIN, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_958t");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var recruits = new List<Minion>();
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                    {
                        var recruit = (Minion)Entity.FromCard(c, Cards.FromId(SilverHandRecruit),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.SummonBlock(g, recruit, -1, s);
                        recruits.Add(recruit);
                    }
                    foreach (var recruit in recruits)
                    {
                        Generic.AddEnchantmentBlock(g, Cards.FromId("REV_958e"), (IPlayable)s, recruit);
                        new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.TARGET).Process(g, c, s, recruit, stack);
                    }
                }) };
            });

            // ============================================================ ROUND 4: transformations, secrets, auras, weapons, Dormant

            // [REV_924] Primordial Wave — 3-mana Shaman Epic Nature spell: Transform enemy minions into ones that cost (1) less
            // and friendly minions into ones that cost (1) more. Shared TransformMinionTask handles the evolve bands and gaps.
            Add(76982, "REV_924", card =>
            {
                Require(card, "Primordial Wave", CardType.SPELL, 3, 0, 0, CardClass.SHAMAN, Rarity.EPIC, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 4) throw new InvalidOperationException("Unexpected spell school: REV_924");
                card.Power = new Power { PowerTask = ComplexTask.Create(
                    new TransformMinionTask(EntityType.OP_MINIONS, -1),
                    new TransformMinionTask(EntityType.MINIONS, 1)) };
            });

            // [REV_362] Castle Kennels — 2-mana Hunter Rare location, 3 Durability.
            // Give a friendly minion +2 Attack. If it's a Beast, give it Rush.
            Add(78418, "REV_362", card =>
            {
                Require(card, "Castle Kennels", CardType.LOCATION, 2, 0, 3, CardClass.HUNTER, Rarity.RARE, Revendreth);
                card.Power = new Power { LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, target) => target is Minion m && m.Controller == c,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion minion && minion.Zone == c.BoardZone)
                        {
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_362e"), (IPlayable)s, minion);
                            if (minion.IsRace(Race.BEAST)) ScorchingRavager.GrantRush(minion);
                        }
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE)
                            .Process(g, c, s, t, stack);
                    })
                } };
            });
            Add(84928, "REV_362e", card =>
            {
                RequireEnchantment(card, "Beast Mode", CardClass.HUNTER, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
            });

            // [REV_333] Hedge Maze — 3-mana Druid Rare location, 2 Durability.
            // Trigger a friendly minion's Deathrattle. Like Play Dead (ICC_052), the target must have a Deathrattle.
            Add(78202, "REV_333", card =>
            {
                Require(card, "Hedge Maze", CardType.LOCATION, 3, 0, 2, CardClass.DRUID, Rarity.RARE, Revendreth);
                card.Power = new Power { LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, target) => target is Minion m && m.Controller == c && m.HasDeathrattle,
                    Task = ComplexTask.Create(new ActivateDeathrattleTask(EntityType.TARGET),
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                } };
            });

            // [MAW_101] Contract Conjurer — 6-mana 6/6 Mage Common: Costs (3) less for each Secret you control.
            Add(84351, "MAW_101", card =>
            {
                Require(card, "Contract Conjurer", CardType.MINION, 6, 6, 6, CardClass.MAGE, Rarity.COMMON, Revendreth);
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => 3 * p.Controller.SecretZone.Count) };
            });

            // [REV_841] Anonymous Informant — 2-mana 2/3 Neutral Common: Battlecry: The next Secret you play costs (0).
            // Same controller-scoped hand aura / RemoveTrigger pattern as CS3_008 Bloodsail Deckhand (next weapon).
            Add(79486, "REV_841", card =>
            {
                Require(card, "Anonymous Informant", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_841");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_841e", EntityType.CONTROLLER) };
            });
            Add(86904, "REV_841e", card =>
            {
                RequireEnchantment(card, "Informed", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power { Aura = new Aura(AuraType.HAND, Effects.SetCost(0))
                {
                    Condition = SelfCondition.IsSecret,
                    RemoveTrigger = (TriggerType.AFTER_PLAY_CARD, SelfCondition.IsSecret)
                } };
            });

            // [REV_513] Chatty Bartender — 4-mana 4/4 Mage Common: At the end of your turn, if you control a Secret, deal 2 damage to all enemies.
            Add(78371, "REV_513", card =>
            {
                Require(card, "Chatty Bartender", CardType.MINION, 4, 4, 4, CardClass.MAGE, Rarity.COMMON, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END)
                {
                    Condition = SelfCondition.IsControllingSecret,
                    SingleTask = new DamageTask(2, EntityType.ENEMIES)
                } };
            });

            // [REV_374] Shadowborn — 3-mana 3/3 Warlock Common Beast: Deathrattle: Reduce the Cost of the highest Cost Shadow spell in your hand by (3).
            Add(79142, "REV_374", card =>
            {
                Require(card, "Shadowborn", CardType.MINION, 3, 3, 3, CardClass.WARLOCK, Rarity.COMMON, Revendreth);
                if (card[GameTag.DEATHRATTLE] != 1 || !card.IsRace(Race.BEAST))
                    throw new InvalidOperationException("Unexpected printed data: REV_374");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var spells = c.HandZone.Where(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 6).ToArray();
                    if (spells.Length == 0) return;
                    int highest = spells.Max(p => p.Cost);
                    var tied = spells.Where(p => p.Cost == highest).ToArray();
                    var chosen = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
                    if (tied.Length > 1) g.OnRandomHappened(true);
                    CostRules.AddModifier((Playable)chosen, EffectOperator.SUB, 3);
                }) };
            });

            // [REV_921] The Stonewright — 4-mana 5/4 Shaman Legendary: Battlecry: For the rest of the game, your Totems have +2 Attack.
            // Playerbound controller aura (like MEND_800e) so existing and future Totems are buffed and the effect survives the body.
            Add(76977, "REV_921", card =>
            {
                Require(card, "The Stonewright", CardType.MINION, 4, 5, 4, CardClass.SHAMAN, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_921");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_921e", EntityType.CONTROLLER) };
            });
            Add(76978, "REV_921e", card =>
            {
                RequireEnchantment(card, "Living Stone", CardClass.SHAMAN, Revendreth);
                card.Power = new Power { Aura = new Aura(AuraType.BOARD, Effects.Attack_N(2))
                {
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.TOTEM))
                } };
            });

            // [REV_319] Sesselie of the Fae Court — 8-mana 8/8 Druid Legendary Taunt: Deathrattle: Draw a minion. Reduce its Cost by (8).
            Add(78383, "REV_319", card =>
            {
                Require(card, "Sesselie of the Fae Court", CardType.MINION, 8, 8, 8, CardClass.DRUID, Rarity.LEGENDARY, Revendreth);
                if (!card.Taunt || card[GameTag.DEATHRATTLE] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: REV_319");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var minions = c.DeckZone.OfType<Minion>().ToArray();
                    if (minions.Length == 0) return;
                    var chosen = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                    if (minions.Length > 1) g.OnRandomHappened(true);
                    var drawn = Generic.Draw(c, chosen);
                    if (drawn != null && drawn.Zone == c.HandZone)
                        CostRules.AddModifier((Playable)drawn, EffectOperator.SUB, 8);
                }) };
            });

            // [REV_020] Dinner Performer — 3-mana 2/3 Neutral Common: Battlecry: Summon a random minion from your deck that you can afford to play.
            Add(79992, "REV_020", card =>
            {
                Require(card, "Dinner Performer", CardType.MINION, 3, 2, 3, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_020");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.BoardZone.IsFull) return;
                    int mana = Math.Max(0, c.RemainingMana);
                    var candidates = c.DeckZone.OfType<Minion>().Where(m => m.Cost <= mana).ToArray();
                    if (candidates.Length == 0) return;
                    var chosen = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                    if (candidates.Length > 1) g.OnRandomHappened(true);
                    var playStack = new TaskStack { Playables = new List<IPlayable> { chosen } };
                    new RemoveFromDeck(EntityType.STACK).Process(g, c, s, t, playStack);
                    new SummonTask().Process(g, c, s, t, playStack);
                }) };
            });

            // [REV_940] Necrolord Draka — 5-mana 3/4 Rogue Legendary: Battlecry: Equip a @/3 Dagger.
            // (+1 Attack for each other card you played this turn, up to 10!)
            Add(77558, "REV_940", card =>
            {
                Require(card, "Necrolord Draka", CardType.MINION, 5, 3, 4, CardClass.ROGUE, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_940");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int others = Math.Max(0, c.NumCardsPlayedThisTurn - 1);
                    int attack = 1 + Math.Min(10, others);
                    var weapon = (Weapon)Entity.FromCard(c, Cards.FromId("REV_940t"));
                    weapon.AttackDamage = attack;
                    weapon.Card.Power?.Aura?.Activate(weapon);
                    weapon.Card.Power?.Trigger?.Activate(weapon);
                    c.Hero.AddWeapon(weapon);
                }) };
            });
            Token(79769, "REV_940t", card =>
            {
                RequireToken(card, "Maldraxxus Dagger", CardType.WEAPON, 1, 1, 3, CardClass.ROGUE, Revendreth);
            });

            // [REV_838] Gigantotem — 10-mana 8/8 Shaman Epic Totem: Costs (1) less for each Totem you've summoned this game.
            // Same counter as Thing from Below (OG_028).
            Add(78525, "REV_838", card =>
            {
                Require(card, "Gigantotem", CardType.MINION, 10, 8, 8, CardClass.SHAMAN, Rarity.EPIC, Revendreth);
                if (!card.IsRace(Race.TOTEM)) throw new InvalidOperationException("Unexpected printed race: REV_838");
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.NumTotemSummonedThisGame) };
            });

            // [REV_509] Magnifying Glaive — 3-mana 3/2 Demon Hunter Common weapon: After your hero attacks, draw until you have 3 cards.
            Add(78123, "REV_509", card =>
            {
                Require(card, "Magnifying Glaive", CardType.WEAPON, 3, 3, 2, CardClass.DEMONHUNTER, Rarity.COMMON, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int need = 3 - c.HandZone.Count;
                        if (need > 0) new DrawTask(need).Process(g, c, s, t, stack);
                    })
                } };
            });

            // [REV_510] Kryxis the Voracious — 4-mana 7/7 Demon Hunter Legendary: Battlecry: Discard your hand. Deathrattle: Draw 3 cards.
            Add(78125, "REV_510", card =>
            {
                Require(card, "Kryxis the Voracious", CardType.MINION, 4, 7, 7, CardClass.DEMONHUNTER, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DEATHRATTLE] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: REV_510");
                card.Power = new Power { PowerTask = new DiscardTask(EntityType.HAND), DeathrattleTask = new DrawTask(3) };
            });

            // [REV_318] Widowbloom Seedsman — 4-mana 3/2 Druid Epic: Battlecry: Draw a Nature spell. Gain an empty Mana Crystal.
            Add(77761, "REV_318", card =>
            {
                Require(card, "Widowbloom Seedsman", CardType.MINION, 4, 3, 2, CardClass.DRUID, Rarity.EPIC, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_318");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var nature = c.DeckZone.Where(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 4).ToArray();
                    if (nature.Length > 0)
                    {
                        var chosen = nature.Length == 1 ? nature[0] : nature[g.Random.Next(nature.Length)];
                        if (nature.Length > 1) g.OnRandomHappened(true);
                        Generic.Draw(c, chosen);
                    }
                    // The empty Mana Crystal is gained even when no Nature spell was in the deck.
                    new ManaCrystalEmptyTask(1).Process(g, c, s, t, stack);
                }) };
            });

            // [REV_016] Crooked Cook — 2-mana 1/4 Neutral Rare: At the end of your turn, if you dealt 3 or more damage to the enemy hero, draw a card.
            Add(79581, "REV_016", card =>
            {
                Require(card, "Crooked Cook", CardType.MINION, 2, 1, 4, CardClass.NEUTRAL, Rarity.RARE, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END)
                {
                    Condition = new SelfCondition(p => DamageDealtToEnemyHero(p) >= 3),
                    SingleTask = new DrawTask(1)
                } };
            });

            // ============================================================ ROUND 4: DORMANT (Incarceration + Wildseeds)

            // [MAW_026] Incarceration — 3-mana Druid Rare spell: Choose a minion. It goes Dormant for 3 turns.
            Add(77488, "MAW_026", card =>
            {
                Require(card, "Incarceration", CardType.SPELL, 3, 0, 0, CardClass.DRUID, Rarity.RARE, Revendreth);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(t is Minion minion) || minion.Zone != minion.Controller.BoardZone || minion.Untouchable
                        || minion.ToBeDestroyed || minion.Health <= 0) return;
                    DormantRules.Make(minion, 3, "MAW_026e", s);
                }) };
            });
            Add(77489, "MAW_026e", card =>
            {
                RequireEnchantment(card, "Doing Time", CardClass.DRUID, Revendreth);
                card.Power = new Power();
            });

            // Wildseed tokens: printed timed Dormant (1/2/3 turns) with the exported condition enchantments.
            Token(78406, "REV_360t", card =>
            {
                RequireToken(card, "Fox Spirit Wildseed", CardType.MINION, 1, 3, 1, CardClass.HUNTER, Revendreth);
                if (!card.Rush || !card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed data: REV_360t");
                card.Dormant = new DormantDefinition(1, "REV_360te");
                card.Power = new Power();
            });
            Add(78407, "REV_360te", card =>
            {
                RequireEnchantment(card, "Young Wildseed", CardClass.HUNTER, Revendreth);
                card.Power = new Power();
            });
            Token(78408, "REV_360t1", card =>
            {
                RequireToken(card, "Bear Spirit Wildseed", CardType.MINION, 2, 2, 5, CardClass.HUNTER, Revendreth);
                if (!card.Taunt || !card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed data: REV_360t1");
                card.Dormant = new DormantDefinition(2, "REV_360t1e");
                card.Power = new Power();
            });
            Add(78409, "REV_360t1e", card =>
            {
                RequireEnchantment(card, "Mature Wildseed", CardClass.HUNTER, Revendreth);
                card.Power = new Power();
            });
            Token(78410, "REV_360t2", card =>
            {
                RequireToken(card, "Stag Spirit Wildseed", CardType.MINION, 3, 5, 4, CardClass.HUNTER, Revendreth);
                if (!card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed data: REV_360t2");
                card.Dormant = new DormantDefinition(3, "REV_360t2e", onAwaken: new WeaponTask("REV_360t4"));
                card.Power = new Power();
            });
            Add(78413, "REV_360t2e", card =>
            {
                RequireEnchantment(card, "Elder Wildseed", CardClass.HUNTER, Revendreth);
                card.Power = new Power();
            });
            Token(78502, "REV_360t4", card =>
            {
                RequireToken(card, "Stagpoint Wildbow", CardType.WEAPON, 3, 4, 2, CardClass.HUNTER, Revendreth);
            });

            // [REV_360] Spirit Poacher — 2-mana 2/2 Hunter Rare: Battlecry: Summon a random Dormant Wildseed.
            Add(78412, "REV_360", card =>
            {
                Require(card, "Spirit Poacher", CardType.MINION, 2, 2, 2, CardClass.HUNTER, Rarity.RARE, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_360");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.BoardZone.IsFull) return;
                    int index = g.Random.Next(WildseedIds.Length);
                    g.OnRandomHappened(true);
                    new SummonTask(WildseedIds[index], SummonSide.SPELL).Process(g, c, s, t, stack);
                }) };
            });

            // [REV_361] Wild Spirits — 3-mana Hunter Epic spell: Summon two different Dormant Wildseeds.
            // Make your Wildseeds awaken 1 turn sooner.
            Add(78416, "REV_361", card =>
            {
                Require(card, "Wild Spirits", CardType.SPELL, 3, 0, 0, CardClass.HUNTER, Rarity.EPIC, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int first = g.Random.Next(WildseedIds.Length);
                    int second = g.Random.Next(WildseedIds.Length - 1);
                    if (second >= first) second++;
                    g.OnRandomHappened(true);
                    new SummonTask(WildseedIds[first], SummonSide.SPELL).Process(g, c, s, t, stack);
                    new SummonTask(WildseedIds[second], SummonSide.SPELL).Process(g, c, s, t, stack);
                    // untouchable-ok: Dormant Wildseed bodies are the target of the acceleration itself; BoardZone.GetAll() skips them.
                    foreach (var wildseed in c.BoardZone.Slots.OfType<Minion>().Where(IsWildseed).ToArray())
                        DormantRules.Accelerate(wildseed, 1);
                }) };
            });

            // [REV_363] Ara'lon — 5-mana 4/5 Hunter Legendary: Battlecry: Summon one of each Dormant Wildseed.
            Add(78419, "REV_363", card =>
            {
                Require(card, "Ara'lon", CardType.MINION, 5, 4, 5, CardClass.HUNTER, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_363");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (string id in WildseedIds)
                        if (!c.BoardZone.IsFull)
                            new SummonTask(id, SummonSide.SPELL).Process(g, c, s, t, stack);
                }) };
            });

            // [REV_364] Stag Charge — 3-mana Hunter Rare spell: Deal $3 damage. Summon a random Dormant Wildseed.
            Add(78420, "REV_364", card =>
            {
                Require(card, "Stag Charge", CardType.SPELL, 3, 0, 0, CardClass.HUNTER, Rarity.EPIC, Revendreth);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                    if (c.BoardZone.IsFull) return;
                    int index = g.Random.Next(WildseedIds.Length);
                    g.OnRandomHappened(true);
                    new SummonTask(WildseedIds[index], SummonSide.SPELL).Process(g, c, s, t, stack);
                }) };
            });

            // ============================================================ ROUND 6: battlecries, choose-one, secrets, triggers, discard

            // [REV_248] Boon of the Ascended — 4-mana Priest Epic Holy spell: Give a minion +2 Health.
            // Summon a Kyrian with its stats and Taunt. The token is the official 1/1 Ascended Kyrian (REV_248t).
            Add(77300, "REV_248", card =>
            {
                Require(card, "Boon of the Ascended", CardType.SPELL, 4, 0, 0, CardClass.PRIEST, Rarity.EPIC, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 5) throw new InvalidOperationException("Unexpected spell school: REV_248");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(t is Minion target) || target.Zone != target.Controller.BoardZone) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("REV_248e"), (IPlayable)s, target);
                    if (c.BoardZone.IsFull) return;
                    var kyrian = (Minion)Entity.FromCard(c, Cards.FromId("REV_248t"),
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                    kyrian.AttackDamage = target.AttackDamage;
                    kyrian.BaseHealth = Math.Max(1, target.Health);
                    Generic.SummonBlock(g, kyrian, -1, s);
                }) };
            });
            Add(77301, "REV_248e", card =>
            {
                RequireEnchantment(card, "Boon of the Ascended", CardClass.PRIEST, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2)) };
            });
            Token(77443, "REV_248t", card =>
            {
                RequireToken(card, "Ascended Kyrian", CardType.MINION, 1, 1, 1, CardClass.PRIEST, Revendreth);
                if (!card.Taunt) throw new InvalidOperationException("Unexpected printed keywords: REV_248t");
            });

            // [MAW_017] Class Action Lawyer — 2-mana 2/3 Paladin Rare: Battlecry: If your deck has no Neutral cards, set a minion's stats to 1/1.
            Add(79602, "MAW_017", card =>
            {
                Require(card, "Class Action Lawyer", CardType.MINION, 2, 2, 3, CardClass.PALADIN, Rarity.RARE, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: MAW_017");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.TargetingAvailabilityPredicate = (c, _) => DeckHasNoNeutral(c);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!DeckHasNoNeutral(c) || !(t is Minion minion) || minion.Zone != minion.Controller.BoardZone) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("MAW_017e"), (IPlayable)s, minion);
                }) };
            });
            Add(79936, "MAW_017e", card =>
            {
                RequireEnchantment(card, "Class Action", CardClass.PALADIN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) };
            });

            // [MAW_025] Attorney-at-Maw — 2-mana 1/3 Druid Common Choose One minion.
            // Options MAW_025a Guilty! (Silence a minion) and MAW_025b Innocent! (Give a minion Immune this turn).
            Add(79757, "MAW_025", card =>
            {
                Require(card, "Attorney-at-Maw", CardType.MINION, 2, 1, 3, CardClass.DRUID, Rarity.COMMON, Revendreth);
                if (!card.ChooseOne || card[GameTag.CHOOSE_ONE] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: MAW_025");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power();
            });
            Token(79758, "MAW_025a", card =>
            {
                RequireToken(card, "Guilty!", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Revendreth);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new SilenceTask(EntityType.TARGET) };
            });
            Token(79759, "MAW_025b", card =>
            {
                RequireToken(card, "Innocent!", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Revendreth);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("MAW_025e", EntityType.TARGET) };
            });
            Add(79761, "MAW_025e", card =>
            {
                RequireEnchantment(card, "Proven Innocent", CardClass.DRUID, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } };
            });

            // [MAW_000] Imp-oster — 2-mana 1/1 Warlock Common Imp: Battlecry: Choose a friendly Imp. Transform into a copy of it.
            Add(79537, "MAW_000", card =>
            {
                Require(card, "Imp-oster", CardType.MINION, 2, 1, 1, CardClass.WARLOCK, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[ImpTag] != 1 || !card.IsRace(Race.DEMON))
                    throw new InvalidOperationException("Unexpected printed data: MAW_000");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.SourceTargetingPredicate = (source, target) =>
                    target is Minion m && m.Controller == source.Controller && IsImp(m);
                card.Power = new Power { PowerTask = new TransformCopyTask() };
            });

            // [REV_314] Topior the Shrubbagazzor — 7-mana 5/5 Druid Legendary Dragon: Battlecry: For the rest of the game,
            // after you cast a Nature spell, summon a 3/3 Whelp with Rush. Playerbound controller trigger like CS3_029e.
            Add(77679, "REV_314", card =>
            {
                Require(card, "Topior the Shrubbagazzor", CardType.MINION, 7, 5, 5, CardClass.DRUID, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || !card.IsRace(Race.DRAGON))
                    throw new InvalidOperationException("Unexpected printed data: REV_314");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_314e", EntityType.CONTROLLER) };
            });
            Add(77680, "REV_314e", card =>
            {
                RequireEnchantment(card, "Winter Queen's Blessing", CardClass.DRUID, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is Spell spell
                        && spell.Card[GameTag.SPELL_SCHOOL] == 4),
                    SingleTask = new SummonTask("REV_314t", SummonSide.SPELL)
                } };
            });
            Token(77703, "REV_314t", card =>
            {
                RequireToken(card, "Whelpagazzor", CardType.MINION, 3, 3, 3, CardClass.DRUID, Revendreth);
                if (!card.Rush || !card.IsRace(Race.DRAGON))
                    throw new InvalidOperationException("Unexpected printed data: REV_314t");
            });

            // [REV_332] Anima Extractor — 2-mana 1/4 Warrior Common: Whenever a friendly minion takes damage,
            // give a random minion in your hand +1/+1. Armorsmith's TAKE_DAMAGE/MINIONS trigger shape.
            Add(78142, "REV_332", card =>
            {
                Require(card, "Anima Extractor", CardType.MINION, 2, 1, 4, CardClass.WARRIOR, Rarity.COMMON, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var minions = c.HandZone.OfType<Minion>().ToArray();
                        if (minions.Length == 0) return;
                        var chosen = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                        if (minions.Length > 1) g.OnRandomHappened(true);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("REV_332e"), (IPlayable)s, chosen);
                    })
                } };
            });
            Add(79988, "REV_332e", card =>
            {
                RequireEnchantment(card, "Extracted", CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
            });

            // [MAW_010] Motion Denied — 2-mana Hunter Common Secret: After your opponent plays three cards in a turn,
            // deal $6 damage to the enemy hero. ($6 scales with the Secret owner's Spell Damage.)
            Add(79555, "MAW_010", card =>
            {
                Require(card, "Motion Denied", CardType.SPELL, 2, 0, 0, CardClass.HUNTER, Rarity.COMMON, Revendreth);
                if (card[GameTag.SECRET] != 1) throw new InvalidOperationException("Unexpected printed keywords: MAW_010");
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    // AFTER_PLAY_CARD validates against the played card, so its controller is the opponent.
                    Condition = new SelfCondition(p => p.Controller.NumCardsPlayedThisTurn >= 3),
                    SingleTask = ComplexTask.Secret(new DamageTask(6, EntityType.OP_HERO, spellDmg: true))
                } };
            });

            // [REV_826] Private Eye — 4-mana 3/4 Rogue Common: Battlecry: Cast a Secret from your deck. Combo: Cast 2 instead.
            Add(77149, "REV_826", card =>
            {
                Require(card, "Private Eye", CardType.MINION, 4, 3, 4, CardClass.ROGUE, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.COMBO] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: REV_826");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.PutSecretFromDeck,
                    ComboTask = ComplexTask.Create(ComplexTask.PutSecretFromDeck, ComplexTask.PutSecretFromDeck)
                };
            });

            // [REV_378] Forensic Duster — 3-mana 3/4 Neutral Common: Battlecry: Your opponent's minions cost (1) more next turn.
            // Opponent-scoped hand surcharge with a TURN_END cleanup at the end of that opponent turn.
            Add(79784, "REV_378", card =>
            {
                Require(card, "Forensic Duster", CardType.MINION, 3, 3, 4, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_378");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_378e", EntityType.CONTROLLER) };
            });
            Add(85056, "REV_378e", card =>
            {
                RequireEnchantment(card, "Dusting", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power
                {
                    // Enchantments are owned by the caster, so the opponent's hand is the OP_HAND aura. The
                    // surcharge is removed at the caster's next turn start, after the opponent's next turn.
                    Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(1)) { Condition = SelfCondition.IsMinion },
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        RemoveAfterTriggered = true,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [REV_239] Suffocating Shadows — 3-mana Warlock Rare Shadow spell: When you play or discard this,
            // destroy a random enemy minion. Same play task + HAND-activated DISCARD trigger as Hand of Gul'dan (BT_300).
            Add(76922, "REV_239", card =>
            {
                Require(card, "Suffocating Shadows", CardType.SPELL, 3, 0, 0, CardClass.WARLOCK, Rarity.RARE, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 6) throw new InvalidOperationException("Unexpected spell school: REV_239");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.DestroyRandomTargets(1, EntityType.OP_MINIONS),
                    Trigger = new Trigger(TriggerType.DISCARD)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = ComplexTask.DestroyRandomTargets(1, EntityType.OP_MINIONS)
                    }
                };
            });

            // ============================================================ ROUND 6: second increment (Elusive, extra draw, Discover, Relics, damage cap)

            // [MAW_021] Clear Conscience — 3-mana Priest Common Holy spell: Give a friendly minion +2/+3 and
            // "Elusive on your opponent's turn." The attached aura is restless and follows IsOpTurn (Reliquary Prime shape).
            Add(79739, "MAW_021", card =>
            {
                Require(card, "Clear Conscience", CardType.SPELL, 3, 0, 0, CardClass.PRIEST, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 5) throw new InvalidOperationException("Unexpected spell school: MAW_021");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("MAW_021e", EntityType.TARGET) };
            });
            Add(79740, "MAW_021e", card =>
            {
                RequireEnchantment(card, "Cleared Conscience", CardClass.PRIEST, Revendreth);
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)),
                    // Attach the official "In the Clear" Elusive enchant at the caster's end of turn and remove it
                    // at the caster's next turn start, so the minion is Elusive only during the opponent's turn.
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.TURN_END)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask((g, c, s, t, stack) =>
                            {
                                var target = (s as Enchantment)?.Target as Minion ?? t as Minion;
                                if (target == null || target.Zone != target.Controller.BoardZone) return;
                                Generic.AddEnchantmentBlock(g, Cards.FromId("MAW_021e2"), (IPlayable)s, target);
                            })
                        },
                        new Trigger(TriggerType.TURN_START)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask((g, c, s, t, stack) =>
                            {
                                var target = (s as Enchantment)?.Target as Minion ?? t as Minion;
                                if (target?.AppliedEnchantments == null) return;
                                foreach (var clear in target.AppliedEnchantments.Where(e => e.Card.Id == "MAW_021e2").ToArray())
                                    RemoveEnchantmentTask.Task.Process(g, c, clear, target, stack);
                            })
                        })
                };
            });
            Add(79923, "MAW_021e2", card =>
            {
                RequireEnchantment(card, "In the Clear", CardClass.PRIEST, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.CantBeTargetedBySpellsAndHeroPowers) };
            });

            // [MAW_024] Dew Process — 4-mana Druid Rare Nature spell: For the rest of the game, players draw an extra card
            // at the start of their turn. Playerbound EitherTurn trigger draws for whoever's turn is starting.
            Add(79748, "MAW_024", card =>
            {
                Require(card, "Dew Process", CardType.SPELL, 4, 0, 0, CardClass.DRUID, Rarity.RARE, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 4) throw new InvalidOperationException("Unexpected spell school: MAW_024");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("MAW_024e3", EntityType.CONTROLLER) };
            });
            Add(86194, "MAW_024e3", card =>
            {
                RequireEnchantment(card, "Maw Rules", CardClass.DRUID, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.State != State.RUNNING) return;
                        new DrawTask(1).Process(g, g.CurrentPlayer, s, t, stack);
                    })
                } };
            });

            // [REV_313] Planted Evidence — 1-mana Druid Common Nature spell: Discover a spell. It costs (2) less this turn.
            // Same recipe/tail as Runed Orb (CORE_BAR_541), with the official one-turn REV_313e discount on the chosen card.
            Add(77654, "REV_313", card =>
            {
                Require(card, "Planted Evidence", CardType.SPELL, 1, 0, 0, CardClass.DRUID, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 4 || card[GameTag.DISCOVER] != 1)
                    throw new InvalidOperationException("Unexpected printed data: REV_313");
                card.Power = new Power { PowerTask = new DecisionSpellTask("client/REV_313/v1",
                    new DiscoverThenContinueTask(CoreCostPools.Spell(), recipeDbfId: 77654),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var chosen in stack.Playables)
                        {
                            Generic.RemoveFromZone(c, chosen);
                            Generic.AddHandPhase(c, chosen);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_313e"), (IPlayable)s, chosen);
                        }
                        stack.Playables.Clear();
                    })) };
            });
            Add(77655, "REV_313e", card =>
            {
                RequireEnchantment(card, "Ripe Spell", CardClass.DRUID, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) { IsOneTurnEffect = true } };
            });

            // [REV_947] Muckborn Servant — 3-mana 2/4 Paladin Common Taunt: Battlecry: Discover a Paladin card.
            Add(78080, "REV_947", card =>
            {
                Require(card, "Muckborn Servant", CardType.MINION, 3, 2, 4, CardClass.PALADIN, Rarity.COMMON, Revendreth);
                if (!card.Taunt || card[GameTag.BATTLECRY] != 1 || card[GameTag.DISCOVER] != 1)
                    throw new InvalidOperationException("Unexpected printed data: REV_947");
                card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/REV_947/v1",
                    new DiscoverThenContinueTask(OfflinePoolDeclarations.PaladinCard(), recipeDbfId: 78080),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var chosen in stack.Playables)
                        {
                            Generic.RemoveFromZone(c, chosen);
                            Generic.AddHandPhase(c, chosen);
                        }
                        stack.Playables.Clear();
                    })) };
            });

            // [REV_504] Solid Alibi — 3-mana Mage Epic Frost spell: Until your next turn, your hero can only take 1 damage at a time.
            Add(77642, "REV_504", card =>
            {
                Require(card, "Solid Alibi", CardType.SPELL, 3, 0, 0, CardClass.MAGE, Rarity.EPIC, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 3) throw new InvalidOperationException("Unexpected spell school: REV_504");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_504e", EntityType.HERO) };
            });
            Add(79146, "REV_504e", card =>
            {
                RequireEnchantment(card, "Solid Alibi", CardClass.MAGE, Revendreth);
                card.Tags[CombatRules.CapHeroDamageOne] = 1;
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    RemoveAfterTriggered = true,
                    SingleTask = RemoveEnchantmentTask.Task
                } };
            });

            // [REV_943] Relic of Phantasms — 3-mana Demon Hunter Rare spell: Summon two @/@ Spirits. Improve your future Relics.
            // The Relic improvement value is the number of Relics this player has played (including the current one).
            Add(77616, "REV_943", card =>
            {
                RepeatRules.RegisterRelic(card);
                Require(card, "Relic of Phantasms", CardType.SPELL, 3, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int value = RelicValue((IPlayable)s);
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                    {
                        var spirit = (Minion)Entity.FromCard(c, Cards.FromId("REV_943t"),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        spirit.AttackDamage = value;
                        spirit.BaseHealth = value;
                        Generic.SummonBlock(g, spirit, -1, s);
                    }
                }) };
            });
            Token(83743, "REV_943t", card =>
            {
                RequireToken(card, "Fleeting Spirit", CardType.MINION, 1, 1, 1, CardClass.DEMONHUNTER, Revendreth);
                if (!card.IsRace(Race.UNDEAD)) throw new InvalidOperationException("Unexpected printed data: REV_943t");
            });

            // [REV_834] Relic of Extinction — 1-mana Demon Hunter Common spell: Deal $@ damage to a random enemy minion, twice.
            // Improve your future Relics. Each hit is independently targeted and scales with Spell Damage ($@).
            Add(78469, "REV_834", card =>
            {
                RepeatRules.RegisterRelic(card);
                Require(card, "Relic of Extinction", CardType.SPELL, 1, 0, 0, CardClass.DEMONHUNTER, Rarity.COMMON, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int value = RelicValue((IPlayable)s);
                    for (int hit = 0; hit < 2; hit++)
                    {
                        var enemies = c.Opponent.BoardZone.GetAll().Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
                        if (enemies.Length == 0) break;
                        Minion target;
                        if (enemies.Length == 1) target = enemies[0];
                        else
                        {
                            g.OnRandomHappened(true);
                            target = enemies[g.Random.Next(enemies.Length)];
                        }
                        new DamageTask(value, EntityType.TARGET, spellDmg: true).Process(g, c, s, target, stack);
                    }
                }) };
            });

            // [REV_508] Relic of Dimensions — 5-mana Demon Hunter Epic spell: Draw two cards and reduce their Cost by (@).
            // Improve your future Relics. Only cards actually drawn into hand receive the persistent discount.
            Add(78122, "REV_508", card =>
            {
                RepeatRules.RegisterRelic(card);
                Require(card, "Relic of Dimensions", CardType.SPELL, 5, 0, 0, CardClass.DEMONHUNTER, Rarity.EPIC, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int value = RelicValue((IPlayable)s);
                    for (int i = 0; i < 2; i++)
                    {
                        var drawn = Generic.Draw(c);
                        if (drawn != null && drawn.Zone == c.HandZone)
                            CostRules.AddModifier((Playable)drawn, EffectOperator.SUB, value);
                    }
                }) };
            });

            // ============================================================ ROUND 8: auras, delayed copy, accusations, brand

            // [REV_014] Red Herring — 7-mana 3/12 Neutral Common Beast Taunt: Your non-Red Herring minions have Stealth.
            Add(79562, "REV_014", card =>
            {
                Require(card, "Red Herring", CardType.MINION, 7, 3, 12, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (!card.Taunt || !card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed data: REV_014");
                card.Power = new Power { Aura = new Aura(AuraType.BOARD, Effects.StealthAuraEff)
                {
                    Condition = new SelfCondition(p => p is Minion m && !m.Card.IsSameCardAs(Cards.FromId("REV_014")))
                } };
            });

            // [REV_247] Partner in Crime — 4-mana 2/5 Priest Common: Battlecry: Summon a copy of this minion at the end of your turn.
            // One-shot delayed trigger stored as the official REV_247e Alibi enchant; the copy's inert attachment never retriggers.
            Add(77299, "REV_247", card =>
            {
                Require(card, "Partner in Crime", CardType.MINION, 4, 2, 5, CardClass.PRIEST, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_247");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_247e", EntityType.SOURCE) };
            });
            Add(77643, "REV_247e", card =>
            {
                RequireEnchantment(card, "Alibi", CardClass.PRIEST, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    RemoveAfterTriggered = true,
                    SingleTask = ComplexTask.Create(new SummonCopyTask(EntityType.TARGET), RemoveEnchantmentTask.Task)
                } };
            });

            // [MAW_022] Incriminating Psychic — 4-mana 2/6 Priest Common Dragon Taunt: Deathrattle: Copy two random cards from your opponent's hand.
            Add(79742, "MAW_022", card =>
            {
                Require(card, "Incriminating Psychic", CardType.MINION, 4, 2, 6, CardClass.PRIEST, Rarity.COMMON, Revendreth);
                if (!card.Taunt || card[GameTag.DEATHRATTLE] != 1 || !card.IsRace(Race.DRAGON))
                    throw new InvalidOperationException("Unexpected printed data: MAW_022");
                card.Power = new Power { DeathrattleTask = ComplexTask.Create(
                    ComplexTask.RandomCardCopyToHandFrom(EntityType.OP_HAND),
                    ComplexTask.RandomCardCopyToHandFrom(EntityType.OP_HAND)) };
            });

            // [REV_506] Sinful Brand — 2-mana Demon Hunter Epic spell: Brand an enemy minion.
            // Whenever it takes damage, deal 1 damage to the enemy hero. Official REV_506e Branded enchant.
            Add(78111, "REV_506", card =>
            {
                Require(card, "Sinful Brand", CardType.SPELL, 2, 0, 0, CardClass.DEMONHUNTER, Rarity.EPIC, Revendreth);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_506e", EntityType.TARGET) };
            });
            Add(78116, "REV_506e", card =>
            {
                RequireEnchantment(card, "Branded", CardClass.DEMONHUNTER, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                    SingleTask = new DamageTask(1, EntityType.OP_HERO)
                } };
            });

            // [MAW_001] Arson Accusation — 2-mana Warlock Common Shadow spell: Choose a minion. Destroy it after your hero takes damage.
            Add(79538, "MAW_001", card =>
            {
                Require(card, "Arson Accusation", CardType.SPELL, 2, 0, 0, CardClass.WARLOCK, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 2) throw new InvalidOperationException("Unexpected spell school: MAW_001");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("MAW_001e", EntityType.TARGET) };
            });
            Add(79539, "MAW_001e", card =>
            {
                RequireEnchantment(card, "Arson Trial", CardClass.WARLOCK, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.HERO,
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var accused = (s as Enchantment)?.Target as Minion;
                        if (accused != null && accused.Zone == accused.Controller.BoardZone)
                            new DestroyTask(EntityType.TARGET).Process(g, c, s, accused, stack);
                    })
                } };
            });

            // [MAW_019] Murder Accusation — 2-mana Rogue Common spell: Choose a minion. Destroy it after another enemy minion dies.
            Add(79608, "MAW_019", card =>
            {
                Require(card, "Murder Accusation", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.COMMON, Revendreth);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("MAW_019e", EntityType.TARGET) };
            });
            Add(79609, "MAW_019e", card =>
            {
                RequireEnchantment(card, "Murder Trial", CardClass.ROGUE, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var accused = (s as Enchantment)?.Target as Minion;
                        if (accused != null && accused.Zone == accused.Controller.BoardZone)
                            new DestroyTask(EntityType.TARGET).Process(g, c, s, accused, stack);
                    })
                } };
            });

            // ============================================================ ROUND 8: second increment (hand shuffle, Discover)

            // [REV_511] Bibliomite — 2-mana 5/4 Demon Hunter Common: Battlecry: Choose a card in your hand to shuffle into your deck.
            // Same suspendable own-hand selector as Battlefield Blaster / Sheltered Survivor; the chosen physical card moves to deck.
            Add(78150, "REV_511", card =>
            {
                Require(card, "Bibliomite", CardType.MINION, 2, 5, 4, CardClass.DEMONHUNTER, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_511");
                card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/REV_511/v1",
                    new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Hand)),
                    EffectContext.Task(ctx =>
                    {
                        if (ctx.LastChosenEntityId == 0) return TaskState.COMPLETE;
                        return ctx.RunLegacy(new CustomTask((g, c, s, t, stack) =>
                        {
                            c.HandZone.Remove(t);
                            if (t.AppliedEnchantments != null)
                                for (int i = t.AppliedEnchantments.Count - 1; i >= 0; i--) t.AppliedEnchantments[i].Remove();
                            t.Reset();
                            if (!Generic.ShuffleIntoDeck(c, s, t)) c.GraveyardZone.Add(t);
                        }), ctx.LastChosenEntityId);
                    })) };
            });

            // [REV_253] Identity Theft — 2-mana Priest Common spell: Discover a copy of a card from your opponent's hand and deck.
            // Offers are distinct identities sampled from the union of the opponent's hand and deck; the chosen card is copied,
            // leaving the opponent's hand and deck untouched.
            Add(77368, "REV_253", card =>
            {
                Require(card, "Identity Theft", CardType.SPELL, 3, 0, 0, CardClass.PRIEST, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 6 || card[GameTag.DISCOVER] != 1)
                    throw new InvalidOperationException("Unexpected printed data: REV_253");
                card.Power = new Power { PowerTask = new DecisionSpellTask("client/REV_253/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) =>
                    {
                        var cards = c.Opponent.HandZone.Concat(c.Opponent.DeckZone).Select(p => p.Card)
                            .Distinct(CardIdentity.Comparer).ToArray();
                        return cards.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { cards }, 3, g.Random);
                    }, CompleteRevendreth.BindIdentityTheft),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var chosen in stack.Playables)
                        {
                            Generic.RemoveFromZone(c, chosen);
                            Generic.AddHandPhase(c, chosen);
                        }
                        stack.Playables.Clear();
                    })) };
            });

            // [REV_951] The Countess — 7-mana 7/7 Paladin Legendary: Battlecry: If your deck has no Neutral cards,
            // add 3 Legendary Invitations to your hand. The invitation token (REV_951t) is the Discover spell below.
            Add(78086, "REV_951", card =>
            {
                Require(card, "The Countess", CardType.MINION, 7, 7, 7, CardClass.PALADIN, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_951");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!DeckHasNoNeutral(c)) return;
                    new AddCardTo("REV_951t", EntityType.HAND, 3).Process(g, c, s, t, stack);
                }) };
            });
            Add(78500, "REV_951e", card =>
            {
                RequireEnchantment(card, "Guest of Honor", CardClass.PALADIN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) };
            });
            Token(79922, "REV_951t", card =>
            {
                RequireToken(card, "Legendary Invitation", CardType.SPELL, 2, 0, 0, CardClass.PALADIN, Revendreth);
                if (card[GameTag.DISCOVER] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_951t");
                card.Power = new Power { PowerTask = new DecisionSpellTask("client/REV_951t/v1",
                    new DiscoverThenContinueTask(OtherClassLegendaryMinion(), recipeDbfId: 79922),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var chosen in stack.Playables)
                        {
                            Generic.RemoveFromZone(c, chosen);
                            Generic.AddHandPhase(c, chosen);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_951e"), (IPlayable)s, chosen);
                        }
                        stack.Playables.Clear();
                    })) };
            });

            // [REV_945] Sketchy Stranger — 2-mana 2/2 Neutral Common: Battlecry: Discover a Secret from another class.
            // A Neutral card has no class of its own, so every class's Secret qualifies (the pool is all collectible Secrets).
            Add(77714, "REV_945", card =>
            {
                Require(card, "Sketchy Stranger", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DISCOVER] != 1)
                    throw new InvalidOperationException("Unexpected printed data: REV_945");
                card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/REV_945/v1",
                    new DiscoverThenContinueTask(AnyClassSecret(), recipeDbfId: 77714),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var chosen in stack.Playables)
                        {
                            Generic.RemoveFromZone(c, chosen);
                            Generic.AddHandPhase(c, chosen);
                        }
                        stack.Playables.Clear();
                    })) };
            });

            // ============================================================ ROUND 10: draw punishers, secrets, removal, stats, copies

            // [REV_960] Ashen Elemental — 3-mana 2/4 Neutral Epic Elemental: Battlecry: Whenever your opponent draws a card
            // next turn, they take 2 damage. REV_960e watches enemy draws only during the opponent's own turn and expires at
            // the caster's next turn start.
            Add(78375, "REV_960", card =>
            {
                Require(card, "Ashen Elemental", CardType.MINION, 3, 2, 4, CardClass.NEUTRAL, Rarity.EPIC, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || !card.IsRace(Race.ELEMENTAL))
                    throw new InvalidOperationException("Unexpected printed data: REV_960");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_960e", EntityType.CONTROLLER) };
            });
            Add(78385, "REV_960e", card =>
            {
                RequireEnchantment(card, "Ashy", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power { Trigger = new MultiTrigger(
                    new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        // DRAW validates against the drawn card; only draws during the opponent's own turn are "next turn".
                        Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller),
                        SingleTask = new DamageTask(2, EntityType.OP_HERO)
                    },
                    new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        RemoveAfterTriggered = true,
                        SingleTask = RemoveEnchantmentTask.Task
                    }) };
            });

            // [REV_825] Double Cross — 2-mana Rogue Common Secret: When your opponent spends all their Mana, draw two cards.
            // The engine's LAST_MANA_SPENT event fires after a payment leaves the payer at zero Mana.
            Add(77148, "REV_825", card =>
            {
                Require(card, "Double Cross", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.COMMON, Revendreth);
                if (card[GameTag.SECRET] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_825");
                card.Power = new Power { Trigger = new Trigger(TriggerType.LAST_MANA_SPENT)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = ComplexTask.Secret(new DrawTask(2))
                } };
            });

            // [MAW_013] Life Sentence — 4-mana Mage Rare spell: Remove a minion from the game.
            Add(79596, "MAW_013", card =>
            {
                Require(card, "Life Sentence", CardType.SPELL, 4, 0, 0, CardClass.MAGE, Rarity.RARE, Revendreth);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(t is Minion minion) || minion.Zone != minion.Controller.BoardZone) return;
                    Generic.RemoveMinionFromGame(minion);
                    g.AuraUpdate();
                }) };
            });

            // [REV_250] Pelagos — 3-mana 1/6 Priest Legendary: After you cast a spell on a friendly minion,
            // set its Attack and Health to the higher of the two. Uses script-tag stat enchants like TIME_429 (Divine Augur).
            Add(77306, "REV_250", card =>
            {
                Require(card, "Pelagos", CardType.MINION, 3, 1, 6, CardClass.PRIEST, Rarity.LEGENDARY, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion m
                        && m.Controller == p.Controller && m.Zone == m.Controller.BoardZone),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(g.CurrentEventData?.EventTarget is Minion target) || target.Controller != c
                            || target.Zone != c.BoardZone) return;
                        int value = Math.Max(target.AttackDamage, target.Health);
                        if (target.AttackDamage < value)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_250e1"), (IPlayable)s, target, value, 0, 0);
                        if (target.Health < value)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_250e2"), (IPlayable)s, target, value, 0, 0);
                    })
                } };
            });
            Add(79836, "REV_250e1", card =>
            {
                RequireEnchantment(card, "Pelagos' Blessing", CardClass.PRIEST, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0)) { UseScriptTag = true } };
            });
            Add(79927, "REV_250e2", card =>
            {
                RequireEnchantment(card, "Pelagos' Blessing", CardClass.PRIEST, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(0)) { UseScriptTag = true } };
            });

            // [REV_240] Tome Tampering — 6-mana Warlock Epic spell: Shuffle 1-Cost copies of cards in your hand into your deck,
            // then discard your hand. Fresh copies carry the official REV_240e "Cost Curse" (Costs (1)).
            Add(76921, "REV_240", card =>
            {
                Require(card, "Tome Tampering", CardType.SPELL, 6, 0, 0, CardClass.WARLOCK, Rarity.EPIC, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var original in c.HandZone.ToArray())
                    {
                        var copy = Entity.FromCard(c, original.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        if (!Generic.ShuffleIntoDeck(c, (IEntity)s, (IPlayable)copy))
                        {
                            c.GraveyardZone.Add(copy);
                            continue;
                        }
                        Generic.AddEnchantmentBlock(g, Cards.FromId("REV_240e"), (IPlayable)s, copy);
                    }
                    new DiscardTask(EntityType.HAND).Process(g, c, s, t, stack);
                }) };
            });
            Add(79462, "REV_240e", card =>
            {
                RequireEnchantment(card, "Cost Curse", CardClass.WARLOCK, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) };
            });

            // [REV_948] Service Bell — 3-mana Paladin Rare spell: Discover a Class card from your deck and draw all copies of it.
            // Offers are distinct non-Neutral identities from the deck; the chosen offer is discarded and every matching deck copy is drawn.
            Add(78081, "REV_948", card =>
            {
                Require(card, "Service Bell", CardType.SPELL, 3, 0, 0, CardClass.PALADIN, Rarity.RARE, Revendreth);
                if (card[GameTag.DISCOVER] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_948");
                card.Power = new Power { PowerTask = new DecisionSpellTask("client/REV_948/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) =>
                    {
                        var cards = c.DeckZone.Select(p => p.Card).Where(x => x.Class != CardClass.NEUTRAL)
                            .Distinct(CardIdentity.Comparer).ToArray();
                        return cards.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { cards }, 3, g.Random);
                    }),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables.LastOrDefault();
                        if (chosen == null) return;
                        c.SetasideZone.Remove(chosen);
                        var picked = chosen.Card;
                        foreach (var copy in c.DeckZone.Where(p => p.Card.IsSameCardAs(picked)).ToArray())
                            Generic.Draw(c, copy);
                        stack.Playables.Clear();
                    })) };
            });

            // [REV_901] Dispossessed Soul — 4-mana 4/5 Neutral Rare Undead: Battlecry: If you control a location,
            // Discover a copy of a card in your deck. The offers delegate returns nothing without a controlled location, so no prompt opens.
            Add(75876, "REV_901", card =>
            {
                Require(card, "Dispossessed Soul", CardType.MINION, 4, 4, 5, CardClass.NEUTRAL, Rarity.RARE, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DISCOVER] != 1 || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed data: REV_901");
                card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/REV_901/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) =>
                    {
                        if (!c.BoardZone.HasLocations) return Array.Empty<Card>();
                        var cards = c.DeckZone.Select(p => p.Card).Distinct(CardIdentity.Comparer).ToArray();
                        return cards.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { cards }, 3, g.Random);
                    }),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var chosen in stack.Playables)
                        {
                            Generic.RemoveFromZone(c, chosen);
                            Generic.AddHandPhase(c, chosen);
                        }
                        stack.Playables.Clear();
                    })) };
            });

            // [REV_955] Stewart the Steward — 3-mana 3/3 Paladin Legendary: Deathrattle: Give the next Silver Hand Recruit
            // you summon +3/+3 and this Deathrattle. Official tokens REV_955e (Open Position) and REV_955e2 (Stewart's Legacy).
            Add(78146, "REV_955", card =>
            {
                Require(card, "Stewart the Steward", CardType.MINION, 3, 3, 3, CardClass.PALADIN, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.DEATHRATTLE] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_955");
                card.Power = new Power { DeathrattleTask = new AddEnchantmentTask("REV_955e", EntityType.CONTROLLER) };
            });
            Add(78151, "REV_955e", card =>
            {
                RequireEnchantment(card, "Open Position", CardClass.PALADIN, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.SUMMON)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion m && m.Card.Id == "CS2_101t"),
                    SingleTask = ComplexTask.Create(
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Minion recruit && recruit.Card.Id == "CS2_101t")
                                Generic.AddEnchantmentBlock(g, Cards.FromId("REV_955e2"), (IPlayable)s, recruit);
                        }),
                        RemoveEnchantmentTask.Task)
                } };
            });
            Add(78152, "REV_955e2", card =>
            {
                RequireEnchantment(card, "Stewart's Legacy", CardClass.PALADIN, Revendreth);
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)),
                    DeathrattleTask = new AddEnchantmentTask("REV_955e", EntityType.CONTROLLER)
                };
            });

            // ============================================================ ROUND 10: second increment (death copy, keyword gains, resurrection)

            // [REV_916] Creepy Painting — 3-mana 0/6 Neutral Common: After another minion dies, become a copy of it.
            // DEATH/ALL_MINIONS excludes self through Trigger's standard _owner.ToBeDestroyed guard; the event target is the dead minion.
            Add(76968, "REV_916", card =>
            {
                Require(card, "Creepy Painting", CardType.MINION, 3, 0, 6, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.ALL_MINIONS,
                    OrderDeathByPlay = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion painting) || painting.Zone != painting.Controller.BoardZone
                            || painting.IsDead || painting.ToBeDestroyed) return;
                        if (!(t is Minion dead) || dead.Id == painting.Id) return;
                        new TransformCopyTask().Process(g, c, painting, dead, stack);
                        // A corpse carries lethal damage and ToBeDestroyed; the new copy is a living body at full Health.
                        if (painting.Zone == painting.Controller.BoardZone && (painting.ToBeDestroyed || painting.Health <= 0))
                        {
                            painting.ToBeDestroyed = false;
                            painting.Damage = 0;
                        }
                    })
                } };
            });

            // [MAW_030] Torghast Custodian — 8-mana 6/10 Shaman Rare: Battlecry: For each enemy minion, randomly gain
            // Rush, Divine Shield, or Windfury. Official tokens MAW_030e2 Crawling (Rush), e3 Sweeping (Divine Shield), e4 Formidable (Windfury).
            Add(79774, "MAW_030", card =>
            {
                Require(card, "Torghast Custodian", CardType.MINION, 8, 6, 10, CardClass.SHAMAN, Rarity.RARE, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: MAW_030");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion self)) return;
                    int enemies = c.Opponent.BoardZone.CountInteractable(m => !m.IsDead && !m.ToBeDestroyed);
                    string[] tokens = { "MAW_030e2", "MAW_030e3", "MAW_030e4" };
                    for (int i = 0; i < enemies; i++)
                    {
                        g.OnRandomHappened(true);
                        Generic.AddEnchantmentBlock(g, Cards.FromId(tokens[g.Random.Next(3)]), (IPlayable)s, self);
                    }
                }) };
            });
            Add(86515, "MAW_030e2", card =>
            {
                RequireEnchantment(card, "Crawling", CardClass.SHAMAN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Rush) };
            });
            Add(86516, "MAW_030e3", card =>
            {
                RequireEnchantment(card, "Sweeping", CardClass.SHAMAN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1)) };
            });
            Add(86517, "MAW_030e4", card =>
            {
                RequireEnchantment(card, "Formidable", CardClass.SHAMAN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Windfury) };
            });

            // [REV_961] Elitist Snob — 5-mana 3/4 Paladin Epic: Battlecry: For each Paladin card in your hand, randomly gain
            // Divine Shield, Lifesteal, Rush, or Taunt. No official enchant tokens exist, so the keywords are applied directly.
            Add(78393, "REV_961", card =>
            {
                Require(card, "Elitist Snob", CardType.MINION, 5, 3, 4, CardClass.PALADIN, Rarity.EPIC, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_961");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion self)) return;
                    int paladinCards = c.HandZone.Count(p => p.Card.Class == CardClass.PALADIN);
                    for (int i = 0; i < paladinCards; i++)
                    {
                        g.OnRandomHappened(true);
                        switch (g.Random.Next(4))
                        {
                            case 0:
                                new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1).ApplyTo(self);
                                break;
                            case 1:
                                Effects.Lifesteal.ApplyTo(self);
                                break;
                            case 2:
                                Effects.Rush.ApplyTo(self);
                                break;
                            default:
                                new Effect(GameTag.TAUNT, EffectOperator.SET, 1).ApplyTo(self);
                                break;
                        }
                    }
                }) };
            });

            // [MAW_002] Habeas Corpses — 3-mana Warlock Rare Shadow spell: Discover a friendly minion to resurrect and give it Rush.
            // It dies at the end of turn. Offers are distinct friendly minion identities from this game's Death facts;
            // official MAW_002e Habeas Corpse is the end-of-turn destroy trigger.
            Add(79540, "MAW_002", card =>
            {
                Require(card, "Habeas Corpses", CardType.SPELL, 3, 0, 0, CardClass.WARLOCK, Rarity.RARE, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 6 || card[GameTag.DISCOVER] != 1)
                    throw new InvalidOperationException("Unexpected printed data: MAW_002");
                card.Power = new Power { PowerTask = new DecisionSpellTask("client/MAW_002/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) =>
                    {
                        var dead = g.HistoryFacts.Query.Deaths()
                            .Where(f => f.ControllerId == c.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Type == CardType.MINION)
                            .GroupBy(f => CardIdentity.OfDbf(f.DbfId)).Select(group => group.First().Definition.Materialize())
                            .ToArray();
                        return dead.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { dead }, 3, g.Random);
                    }),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables.LastOrDefault();
                        if (chosen == null) return;
                        c.SetasideZone.Remove(chosen);
                        stack.Playables.Clear();
                        if (c.BoardZone.IsFull)
                        {
                            chosen[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
                            return;
                        }
                        var revived = (Minion)chosen;
                        Generic.SummonBlock(g, revived, -1, (IPlayable)s);
                        ScorchingRavager.GrantRush(revived);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("MAW_002e"), (IPlayable)s, revived);
                    })) };
            });
            Add(79541, "MAW_002e", card =>
            {
                RequireEnchantment(card, "Habeas Corpse", CardClass.WARLOCK, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END)
                {
                    // A TURN_END trigger without EitherTurn already fires on its controller's turn only.
                    RemoveAfterTriggered = true,
                    SingleTask = new DestroyAttachedMinionTask()
                } };
            });

            // ============================================================ ROUND 11: first increment (Deathrattle tutor, death discover, rays, deck comparison)

            // [REV_310] Death Blossom Whomper — 5-mana 6/5 Druid Common: Battlecry: Draw a Deathrattle minion and gain its Deathrattle.
            // Same random draw + PayloadRules.GainDeathrattles shape as Necrium Apothecary (DRG_031), using official REV_310e Whomping.
            Add(77525, "REV_310", card =>
            {
                Require(card, "Death Blossom Whomper", CardType.MINION, 5, 6, 5, CardClass.DRUID, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_310");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var eligible = c.DeckZone.OfType<Minion>().Where(m => m.HasDeathrattle).ToArray();
                    if (eligible.Length == 0) return;
                    if (eligible.Length > 1) g.OnRandomHappened(true);
                    var pick = eligible.Length == 1 ? eligible[0] : eligible[g.Random.Next(eligible.Length)];
                    var drawn = Generic.Draw(c, pick);
                    if (drawn != null) PayloadRules.GainDeathrattles((IPlayable)s, drawn, "REV_310e");
                }) };
            });
            Add(79986, "REV_310e", card =>
            {
                RequireEnchantment(card, "Whomping", CardClass.DRUID, Revendreth);
            });

            // [MAW_011] Defense Attorney Nathanos — 6-mana 4/4 Hunter Legendary Undead: Battlecry: Discover a friendly
            // Deathrattle minion that died this game. Gain its Deathrattle and then trigger it. Official MAW_011e Defending Death
            // is the captured-deathrattle helper; ActivateDeathrattleTask runs the freshly gained Deathrattle immediately.
            Add(79556, "MAW_011", card =>
            {
                Require(card, "Defense Attorney Nathanos", CardType.MINION, 6, 4, 4, CardClass.HUNTER, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DISCOVER] != 1 || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed data: MAW_011");
                card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/MAW_011/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) =>
                    {
                        var dead = g.HistoryFacts.Query.Deaths()
                            .Where(f => f.ControllerId == c.Id && f.DefinitionKnown)
                            .Where(f => f.Definition.ReadDefinition() is Card def && def.Type == CardType.MINION
                                && (def[GameTag.DEATHRATTLE] == 1 || def.Power?.DeathrattleTask != null))
                            .GroupBy(f => CardIdentity.OfDbf(f.DbfId)).Select(group => group.First().Definition.Materialize())
                            .ToArray();
                        return dead.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { dead }, 3, g.Random);
                    }),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables.LastOrDefault();
                        if (chosen == null) return;
                        c.SetasideZone.Remove(chosen);
                        stack.Playables.Clear();
                        var death = g.HistoryFacts.Query.Deaths().LastOrDefault(f => f.ControllerId == c.Id && f.DefinitionKnown
                            && f.Definition.ReadDefinition().IsSameCardAs(chosen.Card));
                        IPlayable donor = death != null && g.IdEntityDic.TryGetValue(death.EntityId, out var body)
                            && body is Minion deadBody && deadBody.Card.IsSameCardAs(chosen.Card)
                            ? (IPlayable)deadBody
                            : (IPlayable)Entity.FromCard(c, chosen.Card);
                        PayloadRules.GainDeathrattles((IPlayable)s, donor, "MAW_011e");
                        // ActivateTask already fires the captured enchantment Deathrattle; ActivateDeathrattleTask would enqueue it twice.
                        if (s is Minion self) self.ActivateTask(PowerActivation.DEATHRATTLE, fromDeath: false);
                    })) };
            });
            Add(79994, "MAW_011e", card =>
            {
                RequireEnchantment(card, "Defending Death", CardClass.HUNTER, Revendreth);
            });

            // [REV_950] Divine Toll — 7-mana Paladin Rare Holy spell: Shoot 5 rays at random minions. They give friendly minions
            // +2/+2 (official REV_950e) and deal $2 damage (Spell Damage scaled) to enemy minions.
            Add(78085, "REV_950", card =>
            {
                Require(card, "Divine Toll", CardType.SPELL, 7, 0, 0, CardClass.PALADIN, Rarity.RARE, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 5) throw new InvalidOperationException("Unexpected spell school: REV_950");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int ray = 0; ray < 5; ray++)
                    {
                        var minions = c.BoardZone.GetAll().Concat(c.Opponent.BoardZone.GetAll())
                            .Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
                        if (minions.Length == 0) break;
                        Minion target;
                        if (minions.Length == 1) target = minions[0];
                        else
                        {
                            g.OnRandomHappened(true);
                            target = minions[g.Random.Next(minions.Length)];
                        }
                        if (target.Controller == c)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_950e"), (IPlayable)s, target);
                        else
                            new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, target, stack);
                    }
                }) };
            });
            Add(84350, "REV_950e", card =>
            {
                RequireEnchantment(card, "Divine Toll", CardClass.PALADIN, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // [REV_931] Conqueror's Banner — 2-mana Warrior Rare spell: Reveal a card from each player's deck, three times.
            // Draw any of yours that cost more. Each round samples a random card from each nonempty deck independently.
            Add(77296, "REV_931", card =>
            {
                Require(card, "Conqueror's Banner", CardType.SPELL, 2, 0, 0, CardClass.WARRIOR, Rarity.RARE, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int round = 0; round < 3; round++)
                    {
                        if (c.DeckZone.IsEmpty || c.Opponent.DeckZone.IsEmpty) break;
                        bool randomMine = c.DeckZone.Count > 1, randomTheirs = c.Opponent.DeckZone.Count > 1;
                        var mine = c.DeckZone[randomMine ? g.Random.Next(c.DeckZone.Count) : 0];
                        var theirs = c.Opponent.DeckZone[randomTheirs ? g.Random.Next(c.Opponent.DeckZone.Count) : 0];
                        if (randomMine || randomTheirs) g.OnRandomHappened(true);
                        if (mine.Cost > theirs.Cost) Generic.Draw(c, mine);
                    }
                }) };
            });

            // ============================================================ ROUND 11: second increment (race-filtered Infuse, Totemic Evidence, Imp King Rafaam)

            // [MAW_009] Shadehound — 5-mana 6/5 Hunter Rare Beast: Whenever this attacks, give your other Beasts +2/+2
            // (official MAW_009e Maw Bound). Infuse (3 Beasts): Gain Rush. Race-filtered Infuse via HandProgressMode.FriendlyBeastDeaths.
            Infuse(79552, "MAW_009", "MAW_009t", 3, card =>
            {
                Require(card, "Shadehound", CardType.MINION, 5, 6, 5, CardClass.HUNTER, Rarity.RARE, Revendreth);
                if (!card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed race: MAW_009");
                card.Power = ShadehoundPower();
            }, mode: HandProgressMode.FriendlyBeastDeaths);
            Token(79554, "MAW_009t", card =>
            {
                RequireToken(card, "Shadehound", CardType.MINION, 5, 6, 5, CardClass.HUNTER, Revendreth);
                if (!card.IsRace(Race.BEAST) || !card.Rush) throw new InvalidOperationException("Unexpected printed data: MAW_009t");
                card.Power = ShadehoundPower();
            });
            Add(79553, "MAW_009e", card =>
            {
                RequireEnchantment(card, "Maw Bound", CardClass.HUNTER, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // [MAW_012] All Fel Breaks Loose — 5-mana Demon Hunter Common Fel spell: Summon a friendly Demon that died this game.
            // Infuse (3 Demons): Summon three instead. Race-filtered Infuse via HandProgressMode.FriendlyDemonDeaths.
            Infuse(79593, "MAW_012", "MAW_012t", 3, card =>
            {
                Require(card, "All Fel Breaks Loose", CardType.SPELL, 5, 0, 0, CardClass.DEMONHUNTER, Rarity.COMMON, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 7) throw new InvalidOperationException("Unexpected spell school: MAW_012");
                card.Power = new Power { PowerTask = ComplexTask.SummonRandomMinionThatDied(race: Race.DEMON, amount: 1) };
            }, mode: HandProgressMode.FriendlyDemonDeaths);
            Token(79595, "MAW_012t", card =>
            {
                RequireToken(card, "All Fel Breaks Loose", CardType.SPELL, 5, 0, 0, CardClass.DEMONHUNTER, Revendreth);
                if (card[GameTag.SPELL_SCHOOL] != 7) throw new InvalidOperationException("Unexpected spell school: MAW_012t");
                card.Power = new Power { PowerTask = ComplexTask.SummonRandomMinionThatDied(race: Race.DEMON, amount: 3) };
            });

            // [MAW_003] Totemic Evidence — 1-mana Shaman Common spell: Choose a basic Totem and summon it.
            // Infuse (3 Totems): Summon all 4 instead. The base choice is a fixed 4-option suspendable choice (CS2_050 Searing,
            // CS2_051 Stoneclaw, CS2_052 Wrath of Air, NEW1_009 Healing); race-filtered Infuse via FriendlyTotemDeaths.
            Infuse(79542, "MAW_003", "MAW_003t", 3, card =>
            {
                Require(card, "Totemic Evidence", CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Rarity.COMMON, Revendreth);
                card.Power = new Power { PowerTask = new DecisionSpellTask("client/MAW_003/v1",
                    new DiscoverThenContinueTask("CS2_050", "CS2_051", "CS2_052", "NEW1_009"),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables.LastOrDefault();
                        if (chosen == null) return;
                        c.SetasideZone.Remove(chosen);
                        stack.Playables.Clear();
                        if (c.BoardZone.IsFull)
                        {
                            chosen[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
                            return;
                        }
                        Generic.SummonBlock(g, (Minion)chosen, -1, (IPlayable)s);
                    })) };
            }, mode: HandProgressMode.FriendlyTotemDeaths);
            Token(79545, "MAW_003t", card =>
            {
                RequireToken(card, "Totemic Evidence", CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var totem in new[] { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" })
                    {
                        if (c.BoardZone.IsFull) break;
                        new SummonTask(totem, SummonSide.SPELL).Process(g, c, s, t, stack);
                    }
                }) };
            });

            // [REV_835] Imp King Rafaam — 6-mana 6/6 Warlock Legendary: Battlecry: Resurrect four friendly Imps.
            // Infuse (5): Give your Imps +2/+2. Infused token REV_835t both resurrects four dead Imps and gives friendly Imps
            // +2/+2 via official REV_835e Impfused Anima.
            Infuse(78363, "REV_835", "REV_835t", 5, card =>
            {
                Require(card, "Imp King Rafaam", CardType.MINION, 6, 6, 6, CardClass.WARLOCK, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_835");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                    ResurrectImps(g, c, (IPlayable)s, 4)) };
            });
            Token(78367, "REV_835t", card =>
            {
                RequireToken(card, "Imp King Rafaam", CardType.MINION, 6, 6, 6, CardClass.WARLOCK, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_835t");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    ResurrectImps(g, c, (IPlayable)s, 4);
                    foreach (var imp in c.BoardZone.Interactable.Where(m => !m.IsDead && IsImp(m)).ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("REV_835e"), (IPlayable)s, imp);
                }) };
            });
            Add(78368, "REV_835e", card =>
            {
                RequireEnchantment(card, "Impfused Anima", CardClass.WARLOCK, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // ============================================================ ROUND 12: Relic Vault / Artificer Xy'mox / Kael'thas Sinstrider

            // [REV_942] Relic Vault — 2-mana Demon Hunter Rare location, 2 Durability: The next Relic you play this turn
            // casts twice. RepeatRules.Grant with relicOnly keeps the charge through non-Relic spells and consumes it on
            // the next Relic spell (REV_943 / REV_834 / REV_508). Official one-turn token REV_942e2 Relics of Old.
            Add(77615, "REV_942", card =>
            {
                Require(card, "Relic Vault", CardType.LOCATION, 2, 0, 2, CardClass.DEMONHUNTER, Rarity.RARE, Revendreth);
                card.Power = new Power { LocationActivation = new LocationActivation
                {
                    Task = ComplexTask.Create(
                        new CustomTask((g, c, s, t, stack) =>
                            RepeatRules.Grant(c, (IPlayable)s, "REV_942e2", relicOnly: true)),
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                } };
            });
            Add(89534, "REV_942e2", card =>
            {
                RequireEnchantment(card, "Relics of Old", CardClass.SHAMAN, Revendreth);
                card.Power = new Power();
            });

            // [REV_937] Artificer Xy'mox — 8-mana 8/8 Demon Hunter Legendary: Battlecry: Discover and cast a Relic.
            // Infuse (5): Cast all three instead. The base Discover samples the curated three-Relic spell pool and casts the
            // chosen Relic; the infused token REV_937t casts all three Relics in turn (Phantasms, Extinction, Dimensions).
            Infuse(77482, "REV_937", "REV_937t", 5, card =>
            {
                Require(card, "Artificer Xy'mox", CardType.MINION, 8, 8, 8, CardClass.DEMONHUNTER, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DISCOVER] != 1)
                    throw new InvalidOperationException("Unexpected printed data: REV_937");
                card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/REV_937/v1",
                    new DiscoverThenContinueTask("REV_943", "REV_834", "REV_508"),
                    new CustomTask(CastDiscoveredRelic)) };
            });
            Token(84549, "REV_937t", card =>
            {
                RequireToken(card, "Artificer Xy'mox", CardType.MINION, 8, 8, 8, CardClass.DEMONHUNTER, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_937t");
                card.Power = new Power { PowerTask = new CustomTask(CastAllRelics) };
            });

            // [REV_021] Kael'thas Sinstrider — 8-mana 4/7 Neutral Legendary: Every third minion you play each turn costs (0).
            // Same restless hand aura as Kael'thas Sunstrider (BT_255): active when the controller has played exactly
            // two-minions-modulo-three this turn, so the third, sixth, ... minion costs (0) and the cost restores afterwards.
            Add(79934, "REV_021", card =>
            {
                Require(card, "Kael'thas Sinstrider", CardType.MINION, 8, 4, 7, CardClass.NEUTRAL, Rarity.LEGENDARY, Revendreth);
                card.ConsumesHistory = true;
                card.Power = new Power { Aura = new Aura(AuraType.HAND, Effects.SetCost(0))
                {
                    Condition = new SelfCondition(IsThirdMinionDiscounted),
                    Restless = true
                } };
            });
            Add(84168, "REV_021e", card =>
            {
                RequireEnchantment(card, "Sinstrider", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power();
            });

            // ============================================================ ROUND 12: second increment (Soul Seeker, Nightshade Bud, Framester)

            // [MAW_004] Soul Seeker — 5-mana 3/3 Neutral Common: Battlecry: Swap this with a random minion from your opponent's deck.
            // The opponent's minion is summoned under the caster's control; Soul Seeker is reset and shuffled into the opponent's deck.
            Add(79546, "MAW_004", card =>
            {
                Require(card, "Soul Seeker", CardType.MINION, 5, 3, 3, CardClass.NEUTRAL, Rarity.COMMON, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: MAW_004");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion self) || self.Zone != c.BoardZone) return;
                    var candidates = c.Opponent.DeckZone.OfType<Minion>().ToArray();
                    if (candidates.Length == 0) return;
                    if (candidates.Length > 1) g.OnRandomHappened(true);
                    var incoming = candidates[g.Random.Next(candidates.Length)];
                    c.Opponent.DeckZone.Remove(incoming);
                    incoming.Controller = c;
                    incoming[GameTag.CONTROLLER] = c.PlayerId;
                    var outgoing = c.BoardZone.Remove(self);
                    outgoing.Reset();
                    outgoing.Controller = c.Opponent;
                    outgoing[GameTag.CONTROLLER] = c.Opponent.PlayerId;
                    if (!Generic.ShuffleIntoDeck(c.Opponent, (IPlayable)s, outgoing))
                        c.Opponent.GraveyardZone.Add(outgoing);
                    Generic.SummonBlock(g, incoming, -1, (IPlayable)s);
                }) };
            });

            // [REV_311] Nightshade Bud — 8-mana Druid Rare Nature spell: Choose One - Discover a minion from your deck to summon;
            // or a spell to cast. Official options REV_311t2 Moonlight Blossom (minion) and REV_311t Sunlight Blossom
            // (spell). The chosen deck card is pulled out of the deck (minion summoned / spell auto-cast), not merely copied.
            Token(84432, "REV_311t2", card =>
            {
                RequireToken(card, "Moonlight Blossom", CardType.SPELL, 8, 0, 0, CardClass.DRUID, Revendreth);
                if (card[GameTag.DISCOVER] != 1 || card[GameTag.SPELL_SCHOOL] != 4)
                    throw new InvalidOperationException("Unexpected printed data: REV_311t2");
                card.Power = new Power { PowerTask = new DecisionSpellTask("client/REV_311t2/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) =>
                    {
                        var cards = c.DeckZone.OfType<Minion>().Select(m => m.Card).Distinct(CardIdentity.Comparer).ToArray();
                        return cards.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { cards }, 3, g.Random);
                    }),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables.LastOrDefault();
                        if (chosen == null) return;
                        c.SetasideZone.Remove(chosen);
                        stack.Playables.Clear();
                        var actual = c.DeckZone.OfType<Minion>().FirstOrDefault(m => m.Card.IsSameCardAs(chosen.Card));
                        if (actual == null) return;
                        c.DeckZone.Remove(actual);
                        if (c.BoardZone.IsFull)
                        {
                            c.GraveyardZone.Add(actual);
                            return;
                        }
                        Generic.SummonBlock(g, actual, -1, (IPlayable)s);
                    })) };
            });
            Token(84430, "REV_311t", card =>
            {
                RequireToken(card, "Sunlight Blossom", CardType.SPELL, 8, 0, 0, CardClass.DRUID, Revendreth);
                if (card[GameTag.DISCOVER] != 1 || card[GameTag.SPELL_SCHOOL] != 4)
                    throw new InvalidOperationException("Unexpected printed data: REV_311t");
                card.Power = new Power { PowerTask = new DecisionSpellTask("client/REV_311t/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) =>
                    {
                        var cards = c.DeckZone.OfType<Spell>().Select(m => m.Card).Distinct(CardIdentity.Comparer).ToArray();
                        return cards.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { cards }, 3, g.Random);
                    }),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables.LastOrDefault();
                        if (chosen == null) return;
                        c.SetasideZone.Remove(chosen);
                        stack.Playables.Clear();
                        var actual = c.DeckZone.OfType<Spell>().FirstOrDefault(m => m.Card.IsSameCardAs(chosen.Card));
                        if (actual == null) return;
                        c.DeckZone.Remove(actual);
                        AutoPlayRules.Play(actual, (IPlayable)s);
                    })) };
            });

            Add(77562, "REV_311", card =>
            {
                Require(card, "Nightshade Bud", CardType.SPELL, 8, 0, 0, CardClass.DRUID, Rarity.RARE, Revendreth);
                if (!card.ChooseOne || card[GameTag.CHOOSE_ONE] != 1 || card[GameTag.DISCOVER] != 1
                    || card[GameTag.SPELL_SCHOOL] != 4)
                    throw new InvalidOperationException("Unexpected printed data: REV_311");
                Loader.ChooseOneOptions.Overrides[card.Id] = new[] { "REV_311t2", "REV_311t" };
                // A combined cast must suspend at the first Discover before opening the second.
                // Reuse the two registered option bodies with the same saved parent and stack.
                Loader.ChooseOneOptions.RegisterCombinedForm(card);
                var options = Loader.ChooseOneOptions.Overrides[card.Id];
                card.Power = new Power { PowerTask = StateTaskList.Suspendable("client/REV_311/both/v1",
                    options.Select(id => ((DecisionSpellTask)Cards.FromId(id).Power.PowerTask).Recipe).ToArray()) };
            });

            // [MAW_005] Framester — 3-mana 3/3 Shaman Rare: Battlecry: Shuffle 3 'Framed' cards into the opponent's deck.
            // When drawn, they Overload for (2). Framed (MAW_005t) is a Casts-When-Drawn spell whose TopdeckTask applies
            // Overload (2) to the drawing player (the card's owner is the opponent, so the drawing hero is overloaded).
            Add(77033, "MAW_005", card =>
            {
                Require(card, "Framester", CardType.MINION, 3, 3, 3, CardClass.SHAMAN, Rarity.RARE, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: MAW_005");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        // The Framed cards belong to the opponent's deck, so they must be created under its controller.
                        var framed = (IPlayable)Entity.FromCard(c.Opponent, Cards.FromId("MAW_005t"),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        if (!Generic.ShuffleIntoDeck(c.Opponent, (IPlayable)s, framed))
                            c.Opponent.GraveyardZone.Add(framed);
                    }
                }) };
            });
            Token(86229, "MAW_005t", card =>
            {
                RequireToken(card, "Framed", CardType.SPELL, 0, 0, 0, CardClass.SHAMAN, Revendreth);
                if (card[GameTag.CASTSWHENDRAWN] != 1 || card[GameTag.OVERLOAD] != 1)
                    throw new InvalidOperationException("Unexpected printed data: MAW_005t");
                card.Overload = 2;
                card.Power = new Power { TopdeckTask = OverloadTask.Task };
            });

            // ============================================================ ROUND 13: Sylvanas / Insatiable Devourer / Party Crasher / Riot!

            // [MAW_033] Sylvanas, the Accused — 6-mana 5/5 Neutral Legendary Undead: Battlecry: Destroy an enemy minion.
            // Infuse (7): Take control of it instead. Official token MAW_033t uses ControlTask on the chosen enemy minion.
            Infuse(79780, "MAW_033", "MAW_033t", 7, card =>
            {
                Require(card, "Sylvanas, the Accused", CardType.MINION, 6, 5, 5, CardClass.NEUTRAL, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed data: MAW_033");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new DestroyTask(EntityType.TARGET) };
            });
            Token(79781, "MAW_033t", card =>
            {
                RequireToken(card, "Sylvanas, the Accused", CardType.MINION, 6, 5, 5, CardClass.NEUTRAL, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed data: MAW_033t");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new ControlTask(EntityType.TARGET) };
            });

            // [REV_017] Insatiable Devourer — 9-mana 4/4 Neutral Epic: Battlecry: Devour an enemy minion and gain its stats.
            // Infuse (5): And its neighbors. Official token REV_017t and stat enchant REV_017e Satiated.
            Infuse(79584, "REV_017", "REV_017t", 5, card =>
            {
                Require(card, "Insatiable Devourer", CardType.MINION, 9, 4, 4, CardClass.NEUTRAL, Rarity.EPIC, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_017");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => DevourEnemy(g, c, s, t, neighbors: false)) };
            });
            Token(79585, "REV_017t", card =>
            {
                RequireToken(card, "Insatiable Devourer", CardType.MINION, 9, 4, 4, CardClass.NEUTRAL, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_017t");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => DevourEnemy(g, c, s, t, neighbors: true)) };
            });
            Add(93489, "REV_017e", card =>
            {
                RequireEnchantment(card, "Satiated", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true } };
            });

            // [REV_370] Party Crasher — 8-mana 7/9 Neutral Epic: Battlecry: Choose an enemy minion. Throw a random minion from your hand
            // at it. The thrown minion is summoned from hand and forced to attack the chosen enemy minion (AttackTask, as RaithVanGeist).
            Add(78547, "REV_370", card =>
            {
                Require(card, "Party Crasher", CardType.MINION, 8, 7, 9, CardClass.NEUTRAL, Rarity.EPIC, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_370");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(ThrowHandMinion) };
            });

            // [REV_337] Riot! — 2-mana Warrior Epic spell: Your minions can't be reduced below 1 Health this turn.
            // They each attack a random enemy minion. Official REV_337e/REV_337e2 reuse Commanding Shout's HEALTH_MINIMUM aura shape;
            // each friendly minion then performs a forced AttackTask against a random living enemy minion in turn.
            Add(78262, "REV_337", card =>
            {
                Require(card, "Riot!", CardType.SPELL, 2, 0, 0, CardClass.WARRIOR, Rarity.EPIC, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    // Official minion enchant REV_337e carries HEALTH_MINIMUM = 1 for this turn on every friendly minion
                    // that will attack; applying it directly also covers every board state before forced attacks begin.
                    foreach (var minion in c.BoardZone.GetAll().ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("REV_337e"), (IPlayable)s, minion);
                    RiotAttacks(g, c, s, t, stack);
                }) };
            });
            Add(86103, "REV_337e", card =>
            {
                RequireEnchantment(card, "Riot!", CardClass.WARRIOR, Revendreth);
                card.Power = new Power
                {
                    Enchant = new Enchant(GameTag.HEALTH_MINIMUM, EffectOperator.SET, 1) { IsOneTurnEffect = true },
                    // Same PREDAMAGE floor as Commanding Shout's NEW1_036e: cap incoming damage at Health - 1.
                    Trigger = new Trigger(TriggerType.PREDAMAGE)
                    {
                        TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                        FastExecution = true,
                        SingleTask = ComplexTask.Create(
                            new IncludeTask(EntityType.TARGET),
                            new FuncPlayablesTask(p =>
                            {
                                var m = (Minion)p[0];
                                if (m.Game.CurrentEventData.EventNumber >= m.Health)
                                    m.Game.CurrentEventData.EventNumber = m.Health - 1;
                                return p;
                            }))
                    }
                };
            });
            Add(86104, "REV_337e2", card =>
            {
                RequireEnchantment(card, "Riot!", CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Aura = new Aura(AuraType.BOARD, "REV_337e") };
            });

            // ============================================================ ROUND 14: Orion, Mansion Manager / Sire Denathrius

            // [REV_515] Orion, Mansion Manager — 4-mana 3/5 Mage Legendary: After a friendly Secret is revealed,
            // cast a different Mage Secret and gain +2/+2. The trigger listens to SECRET_REVEALED; the replacement Secret
            // is chosen from the deck (different identity, not already active), placed with ComplexTask.PlaceSecret, and
            // the official REV_515e Cosmic Power enchant grants +2/+2 even when no different Secret is available.
            Add(78397, "REV_515", card =>
            {
                Require(card, "Orion, Mansion Manager", CardType.MINION, 4, 3, 5, CardClass.MAGE, Rarity.LEGENDARY, Revendreth);
                card.Power = new Power { Trigger = new Trigger(TriggerType.SECRET_REVEALED)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(OrionSecretRevealed)
                } };
            });
            Add(95829, "REV_515e", card =>
            {
                RequireEnchantment(card, "Cosmic Power", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // [REV_906] Sire Denathrius — 10-mana 10/10 Neutral Legendary with Lifesteal: Battlecry: Deal 5 damage amongst enemies.
            // Endlessly Infuse (2): Deal 1 more. A HAND-activated DEATH trigger advances the printed counter (TAG_SCRIPT_DATA_NUM_1,
            // starting at 2) for every friendly minion death; every completed pair resets the counter and raises the damage stored in
            // TAG_SCRIPT_DATA_NUM_2 (starting at 5). Battlecry fires that many 1-damage missiles at random enemy characters.
            Add(75881, "REV_906", card =>
            {
                Require(card, "Sire Denathrius", CardType.MINION, 10, 10, 10, CardClass.NEUTRAL, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.LIFESTEAL] != 1)
                    throw new InvalidOperationException("Unexpected printed data: REV_906");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask(DenathriusInfuse)
                    },
                    PowerTask = new CustomTask(DenathriusBattlecry)
                };
            });

            // ============================================================ ROUND 16: Collateral Damage / The Inevitable

            // [REV_369] Collateral Damage — 8-mana Hunter Rare spell: Deal $6 damage to three random enemy minions.
            // Excess damage hits the enemy hero. Three independent random enemy-minion hits like Bursting Leyline's Burst:
            // each hit resolves with deaths processed before retargeting, and overkill beyond the target's Health goes face.
            Add(84345, "REV_369", card =>
            {
                Require(card, "Collateral Damage", CardType.SPELL, 8, 0, 0, CardClass.HUNTER, Rarity.RARE, Revendreth);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var spell = (IPlayable)s;
                    for (int hit = 0; hit < 3; hit++)
                    {
                        g.TaskQueue.StartEvent();
                        try
                        {
                            var targets = c.Opponent.BoardZone.GetAll().Where(m => m.Health > 0 && !m.ToBeDestroyed).ToArray();
                            if (targets.Length > 0)
                            {
                                Minion target;
                                if (targets.Length == 1) target = targets[0];
                                else
                                {
                                    g.OnRandomHappened(true);
                                    target = targets[g.Random.Next(targets.Length)];
                                }
                                int health = target.Health;
                                int dealt = Generic.DamageCharFunc(spell, target, 6, true);
                                int excess = Math.Max(0, dealt - health);
                                if (excess > 0) Generic.DamageCharFunc(spell, c.Opponent.Hero, excess, false);
                            }
                            g.ProcessTasks();
                        }
                        finally { g.TaskQueue.EndEvent(); }
                        g.DeathProcessingAndAuraUpdate();
                    }
                }) };
            });

            // [REV_514] Kel'Thuzad, the Inevitable — 8-mana 6/8 Mage Legendary Undead: Battlecry: Resurrect your
            // Volatile Skeletons. Any that can't fit on the battlefield instantly explode! Each friendly REV_845 death record
            // is resurrected as a fresh 2/2 Volatile Skeleton while board space remains; overflow records explode instead,
            // each dealing the skeleton's Deathrattle damage (2 to a random enemy).
            Add(78394, "REV_514", card =>
            {
                Require(card, "Kel'Thuzad, the Inevitable", CardType.MINION, 8, 6, 8, CardClass.MAGE, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed data: REV_514");
                card.Power = new Power { PowerTask = new CustomTask(ResurrectVolatileSkeletons) };
            });

            // ============================================================ ROUND 17: Lady Darkvein / Kidnap

            // [REV_373] Lady Darkvein — 5-mana 3/6 Warlock Legendary: Battlecry: Summon two 2/1 Shades. Each gains a Deathrattle
            // to cast your last Shadow spell. Token REV_373t Shadow Manifestation; enchant REV_373e Dark Bidding stores the last
            // completed Shadow (school 6) spell cast by the controller as CapturedCard and auto-casts it from the graveyard.
            Add(79111, "REV_373", card =>
            {
                Require(card, "Lady Darkvein", CardType.MINION, 5, 3, 6, CardClass.WARLOCK, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_373");
                card.Power = new Power { PowerTask = new CustomTask(LadyDarkveinBattlecry) };
            });
            Token(79311, "REV_373t", card =>
            {
                RequireToken(card, "Shadow Manifestation", CardType.MINION, 1, 2, 1, CardClass.WARLOCK, Revendreth);
                if (!card.IsRace(Race.UNDEAD)) throw new InvalidOperationException("Unexpected printed data: REV_373t");
            });
            Add(79320, "REV_373e", card =>
            {
                RequireEnchantment(card, "Dark Bidding", CardClass.WARLOCK, Revendreth);
                card.Power = new Power { DeathrattleTask = new CustomTask(CastCapturedShadowSpell) };
            });

            // [REV_828] Kidnap — 2-mana Rogue Epic Secret: After your opponent plays a minion, stuff it in a 0/4 Sack.
            // Token REV_828t Kidnapper's Sack (0/4) is summoned for the Secret's owner; REV_828e stores the kidnapped minion's
            // card as CapturedCard and its Deathrattle returns a fresh copy to the kidnapped minion's owner's hand.
            Add(77151, "REV_828", card =>
            {
                Require(card, "Kidnap", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.EPIC, Revendreth);
                if (card[GameTag.SECRET] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_828");
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    SingleTask = new CustomTask(KidnapMinion)
                } };
            });
            Token(79617, "REV_828t", card =>
            {
                RequireToken(card, "Kidnapper's Sack", CardType.MINION, 1, 0, 4, CardClass.ROGUE, Revendreth);
            });
            Add(77154, "REV_828e", card =>
            {
                RequireEnchantment(card, "Kidnapper's Sack", CardClass.ROGUE, Revendreth);
                card.Power = new Power { DeathrattleTask = new CustomTask(ReturnKidnappedMinion) };
            });

            // ============================================================ ROUND 17: second increment (Huntsman Altimor two-stage Infuse)

            // [REV_353] Huntsman Altimor — 7-mana 5/4 Hunter Legendary: Battlecry: Summon a Gargon Companion.
            // Infuse (4): Summon another. Infuse (8): And another! Two-stage Infuse: base (4) -> REV_353t, whose own
            // HandProgressDefinition (4 more deaths) upgrades to REV_353t2. Each Battlecry summons 1/2/3 distinct random
            // companions from Hecutis (REV_353t3), Barghast (REV_353t4) and Margore (REV_353t5).
            Infuse(78270, "REV_353", "REV_353t", 4, card =>
            {
                Require(card, "Huntsman Altimor", CardType.MINION, 7, 5, 4, CardClass.HUNTER, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_353");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => SummonGargonCompanions(g, c, (IPlayable)s, 1)) };
            });
            Token(78271, "REV_353t", card =>
            {
                RequireToken(card, "Huntsman Altimor", CardType.MINION, 7, 5, 4, CardClass.HUNTER, Revendreth);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 4)
                    throw new InvalidOperationException("Unexpected printed data: REV_353t");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => SummonGargonCompanions(g, c, (IPlayable)s, 2)) };
                card.HandProgress = new HandProgressDefinition("REV_353t2", 4, HandProgressMode.FriendlyMinionDeaths);
            });
            Token(78272, "REV_353t2", card =>
            {
                RequireToken(card, "Huntsman Altimor", CardType.MINION, 7, 5, 4, CardClass.HUNTER, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_353t2");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => SummonGargonCompanions(g, c, (IPlayable)s, 3)) };
            });
            Token(79799, "REV_353t3", card =>
            {
                RequireToken(card, "Hecutis", CardType.MINION, 3, 4, 4, CardClass.HUNTER, Revendreth);
                if (!card.Taunt || !card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed data: REV_353t3");
            });
            Token(79800, "REV_353t4", card =>
            {
                RequireToken(card, "Barghast", CardType.MINION, 3, 2, 4, CardClass.HUNTER, Revendreth);
                if (!card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed data: REV_353t4");
                card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "REV_353t4e") };
            });
            Add(79802, "REV_353t4e", card =>
            {
                RequireEnchantment(card, "Bone from the Stone", CardClass.HUNTER, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });
            Token(79801, "REV_353t5", card =>
            {
                RequireToken(card, "Margore", CardType.MINION, 3, 4, 2, CardClass.HUNTER, Revendreth);
                if (!card.Charge || !card.IsRace(Race.BEAST)) throw new InvalidOperationException("Unexpected printed data: REV_353t5");
            });

            // ============================================================ ROUND 19: Sinfueled Golem (Infuse attack-sum stats)

            // [REV_843] Sinfueled Golem — 7-mana 2/2 Neutral Epic: Infuse (3): Gain stats equal to the Attack of the minions
            // that Infused this. A HAND-activated DEATH trigger accumulates the Attack of each friendly minion that dies
            // (TAG_SCRIPT_DATA_NUM_2) while counting down the printed counter (TAG_SCRIPT_DATA_NUM_1, starts 3). Only when
            // the third death completes the Infuse does the hand card become official REV_843t and receive REV_843e Animated
            // (+total/+total) via script-tag Attack/Health; a partially infused Golem played early stays a plain 2/2.
            Add(79928, "REV_843", card =>
            {
                Require(card, "Sinfueled Golem", CardType.MINION, 7, 2, 2, CardClass.NEUTRAL, Rarity.EPIC, Revendreth);
                if (card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 3)
                    throw new InvalidOperationException("Unexpected printed Infuse amount: REV_843");
                card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask(InfuseSinfueledGolem)
                } };
            });
            Token(79929, "REV_843t", card =>
            {
                RequireToken(card, "Sinfueled Golem", CardType.MINION, 7, 2, 2, CardClass.NEUTRAL, Revendreth);
            });
            Add(79982, "REV_843e", card =>
            {
                RequireEnchantment(card, "Animated", CardClass.NEUTRAL, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true } };
            });

            // [REV_934] Decimator Olgra — 6-mana 3/7 Warrior Legendary: Battlecry: Gain +1/+1 for each damaged minion,
            // then attack all enemies. Counts every damaged minion on both boards, applies official REV_934e Bloodthirsty
            // with that many +Attack/+Health via script tags, then forces an AttackTask against every enemy character
            // (all enemy minions plus the enemy hero) in random order, stopping if Olgra leaves play or the game ends.
            Add(77313, "REV_934", card =>
            {
                Require(card, "Decimator Olgra", CardType.MINION, 6, 3, 7, CardClass.WARRIOR, Rarity.LEGENDARY, Revendreth);
                if (card[GameTag.BATTLECRY] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_934");
                card.Power = new Power { PowerTask = new CustomTask(OlgraBattlecry) };
            });
            Add(87082, "REV_934e", card =>
            {
                RequireEnchantment(card, "Bloodthirsty", CardClass.WARRIOR, Revendreth);
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true } };
            });

            // ============================================================ ROUND 20: Vengeful Visage / Perjury

            // [REV_516] Vengeful Visage — 3-mana Mage Epic Secret: After an enemy minion attacks your hero, summon a copy of it
            // to attack the enemy hero. AFTER_ATTACK/ENEMY trigger with Condition checking the defender is the Secret owner's hero;
            // ComplexTask.Secret wraps a custom task that copies the attacker to the owner's board and forces an attack on the
            // enemy hero, then marks REVEALED and moves the Secret to the graveyard (same chain shape as Mirror Entity).
            Add(78508, "REV_516", card =>
            {
                Require(card, "Vengeful Visage", CardType.SPELL, 3, 0, 0, CardClass.MAGE, Rarity.EPIC, Revendreth);
                if (card[GameTag.SECRET] != 1) throw new InvalidOperationException("Unexpected printed keywords: REV_516");
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Hero hero
                        && hero == p.Controller.Opponent.Hero),
                    SingleTask = ComplexTask.Secret(new CustomTask(VengefulVisageAttack))
                } };
            });

            // [MAW_018] Perjury — 2-mana Rogue Common Secret: When your turn starts, Discover and cast a Secret from another class.
            // TURN_START secret trigger (Competitive Spirit shape); the trigger creates a 3-option choice of implemented Secrets
            // from other classes (OfflineCardPools, OtherClass + Secret keyword) and reveals itself; the choice's AfterChooseTask
            // places the selected Secret into the Secret zone with ComplexTask.PlaceSecret.
            Add(79607, "MAW_018", card =>
            {
                Require(card, "Perjury", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.COMMON, Revendreth);
                if (card[GameTag.SECRET] != 1 || card[GameTag.DISCOVER] != 1)
                    throw new InvalidOperationException("Unexpected printed data: MAW_018");
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = ComplexTask.Secret(new CustomTask(PerjuryOffer))
                } };
            });
        }

        // ---------------------------------------------------------------- reusable Infuse effect helpers

        private static OfflinePoolFilter OtherClassLegendaryMinion() =>
            new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, type: CardType.MINION, rarity: Rarity.LEGENDARY);

        private static OfflinePoolFilter AnyClassSecret() =>
            new OfflinePoolFilter(type: CardType.SPELL, keyword: GameTag.SECRET);

        // Relic improvement: the current Relic's printed @ equals the number of Relic cards its controller has played,
        // counting the Relic being resolved (PlayCard records the play fact before the effect runs).
        private static int RelicValue(IPlayable source)
        {
            Controller controller = source.Controller;
            var query = source.Game.HistoryFacts.Query;
            // Hand-played Relics are counted through their play facts (including the one being resolved). Relics cast
            // by effects such as Artificer Xy'mox record an Effect cast instead, so count those too; Relic Vault's
            // Repeat casts (CasterKind.Repeat) deliberately ride on the same improvement value as their first cast.
            int plays = query.Plays().Count(f => f.ControllerId == controller.Id && RepeatRules.IsRelic(f.DbfId));
            int effectCasts = query.Casts().Where(f => f.ControllerId == controller.Id
                && f.CasterKind == HistoryCastKind.Effect && f.Outcome != HistoryCastOutcome.Countered
                && RepeatRules.IsRelic(f.DbfId)).Select(f => f.CastId).Distinct().Count();
            return plays + effectCasts;
        }

        private static Power ShadehoundPower() => new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
        {
            TriggerSource = TriggerSource.SELF,
            SingleTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (!(s is Minion self) || self.Zone != c.BoardZone) return;
                foreach (var beast in c.BoardZone.Interactable.Where(m => m.Id != self.Id && !m.IsDead && m.IsRace(Race.BEAST)).ToArray())
                    Generic.AddEnchantmentBlock(g, Cards.FromId("MAW_009e"), (IPlayable)s, beast);
            })
        } };

        private static void ResurrectImps(Game g, Controller c, IPlayable source, int amount)
        {
            var deaths = g.HistoryFacts.Query.Deaths()
                .Where(f => f.ControllerId == c.Id && f.DefinitionKnown && IsImpCard(f.Definition.ReadDefinition())
                    && f.Definition.ReadDefinition().Type == CardType.MINION)
                .ToArray();
            if (deaths.Length == 0) return;
            if (deaths.Length > amount)
            {
                g.OnRandomHappened(true);
                deaths = deaths.ChooseNElements(amount, g.Random);
            }
            foreach (var death in deaths)
            {
                if (c.BoardZone.IsFull) break;
                var minion = (Minion)Entity.FromCard(c, death.Definition.Materialize(),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(g, minion, -1, source);
            }
        }

        private static void CastDiscoveredRelic(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables.LastOrDefault();
            if (chosen == null) return;
            c.SetasideZone.Remove(chosen);
            stack.Playables.Clear();
            AutoPlayRules.Play(chosen, s);
        }

        private static void CastAllRelics(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var id in new[] { "REV_943", "REV_834", "REV_508" })
            {
                if (g.State != State.RUNNING) break;
                var relic = (IPlayable)Entity.FromCard(c, Cards.FromId(id),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                AutoPlayRules.Play(relic, s);
            }
        }

        private static bool IsThirdMinionDiscounted(IPlayable card) =>
            card is Minion && card.Game.HistoryFacts.Query
                .Plays(card.Game.HistoryFacts.Query.ThisTurn)
                .Count(f => f.ControllerId == card.Controller.Id && f.CardType == CardType.MINION) % 3 == 2;

        private static void DevourEnemy(Game g, Controller c, IEntity s, IPlayable t, bool neighbors)
        {
            if (!(s is Minion self) || self.Zone != c.BoardZone || !(t is Minion victim)
                || victim.Zone != c.Opponent.BoardZone || victim.IsDead) return;
            var board = c.Opponent.BoardZone.GetAll().ToArray();
            int index = Array.IndexOf(board, victim);
            if (index < 0) return;
            var victims = neighbors ? board.Where((m, i) => Math.Abs(i - index) <= 1).ToArray() : new[] { victim };
            int attack = 0, health = 0;
            foreach (var v in victims)
            {
                attack += v.AttackDamage;
                health += v.Health;
            }
            foreach (var v in victims) v.Destroy();
            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_017e"), (IPlayable)s, self, attack, health);
        }

        private static void ThrowHandMinion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion enemy) || enemy.Zone != c.Opponent.BoardZone || enemy.IsDead || enemy.ToBeDestroyed) return;
            var minions = c.HandZone.OfType<Minion>().ToArray();
            if (minions.Length == 0 || c.BoardZone.IsFull) return;
            Minion thrown;
            if (minions.Length == 1) thrown = minions[0];
            else
            {
                g.OnRandomHappened(true);
                thrown = minions[g.Random.Next(minions.Length)];
            }
            c.HandZone.Remove(thrown);
            Generic.SummonBlock(g, thrown, -1, (IPlayable)s);
            if (thrown.Zone != c.BoardZone || thrown.IsDead || thrown.ToBeDestroyed) return;
            if (enemy.Zone != c.Opponent.BoardZone || enemy.IsDead || enemy.ToBeDestroyed) return;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, thrown, enemy, stack);
        }

        private static void RiotAttacks(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var attacker in c.BoardZone.GetAll().ToArray())
            {
                if (attacker.Zone != c.BoardZone || attacker.IsDead || attacker.ToBeDestroyed) continue;
                var enemies = c.Opponent.BoardZone.GetAll().Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
                if (enemies.Length == 0) break;
                Minion target;
                if (enemies.Length == 1) target = enemies[0];
                else
                {
                    g.OnRandomHappened(true);
                    target = enemies[g.Random.Next(enemies.Length)];
                }
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, attacker, target, stack);
                g.DeathProcessingAndAuraUpdate();
            }
        }

        private static void OrionSecretRevealed(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion orion) || orion.Zone != c.BoardZone || orion.IsDead) return;
            var revealed = t as Spell ?? g.CurrentEventData?.EventSource as Spell;
            if (!c.SecretZone.IsFull)
            {
                var candidates = c.DeckZone.OfType<Spell>()
                    .Where(x => x.Card.Class == CardClass.MAGE && x.Card[GameTag.SECRET] == 1
                        && !c.SecretZone.HasSameCard(x.Card)
                        && (revealed == null || !x.Card.IsSameCardAs(revealed.Card)))
                    .ToArray();
                if (candidates.Length > 0)
                {
                    if (candidates.Length > 1) g.OnRandomHappened(true);
                    ComplexTask.PlaceSecret(candidates[g.Random.Next(candidates.Length)]);
                }
            }
            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_515e"), (IPlayable)s, orion);
        }

        internal static void DenathriusInfuse(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            IPlayable card = null;
            if (g.IdEntityDic.TryGetValue(s.Id, out var entity)) card = entity as IPlayable;
            if (card == null || (card.Zone != c.HandZone && card.Zone != c.DeckZone)) return;
            int remaining = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (remaining <= 1)
            {
                card[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
                card[GameTag.TAG_SCRIPT_DATA_NUM_2] = card[GameTag.TAG_SCRIPT_DATA_NUM_2] + 1;
            }
            else card[GameTag.TAG_SCRIPT_DATA_NUM_1] = remaining - 1;
        }

        private static void DenathriusBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion self) || self.Zone != c.BoardZone) return;
            int damage = self[GameTag.TAG_SCRIPT_DATA_NUM_2];
            for (int i = 0; i < damage && g.State == State.RUNNING; i++)
            {
                var enemies = c.Opponent.BoardZone.GetAll().Where(m => !m.IsDead && !m.ToBeDestroyed)
                    .Cast<ICharacter>().Concat(new ICharacter[] { c.Opponent.Hero })
                    .Where(ch => ch.Health > 0).ToArray();
                if (enemies.Length == 0) break;
                ICharacter target;
                if (enemies.Length == 1) target = enemies[0];
                else
                {
                    g.OnRandomHappened(true);
                    target = enemies[g.Random.Next(enemies.Length)];
                }
                new DamageTask(1, EntityType.TARGET).Process(g, c, s, target, stack);
            }
        }

        private static void ResurrectVolatileSkeletons(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var skeletonCard = Cards.FromId("REV_845");
            var deaths = g.HistoryFacts.Query.FriendlyDeaths(c.Id)
                .Where(d => d.Definition.ReadDefinition().IsSameCardAs(skeletonCard)).ToArray();
            foreach (var death in deaths)
            {
                if (!c.BoardZone.IsFull)
                {
                    var skeleton = (Minion)Entity.FromCard(c, skeletonCard,
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                    Generic.SummonBlock(g, skeleton, -1, (IPlayable)s);
                    continue;
                }
                // No board slot: the Volatile Skeleton instantly explodes, firing its Deathrattle (2 to a random enemy).
                var enemies = c.Opponent.BoardZone.GetAll().Where(m => !m.IsDead && !m.ToBeDestroyed)
                    .Cast<ICharacter>().Concat(new ICharacter[] { c.Opponent.Hero })
                    .Where(ch => ch.Health > 0).ToArray();
                if (enemies.Length == 0) continue;
                ICharacter target;
                if (enemies.Length == 1) target = enemies[0];
                else
                {
                    g.OnRandomHappened(true);
                    target = enemies[g.Random.Next(enemies.Length)];
                }
                new DamageTask(2, EntityType.TARGET).Process(g, c, s, target, stack);
            }
        }

        private static void LadyDarkveinBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion self) || self.Zone != c.BoardZone) return;
            var lastShadow = g.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == c.Id && f.SpellSchool == 6 && f.DefinitionKnown
                    && f.Outcome == HistoryCastOutcome.Completed)
                .OrderBy(f => f.Sequence).LastOrDefault();
            Card shadow = lastShadow?.Definition.Materialize();
            for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
            {
                var shade = (Minion)Entity.FromCard(c, Cards.FromId("REV_373t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.SummonBlock(g, shade, -1, (IPlayable)s);
                if (shadow != null)
                    Generic.AddEnchantmentBlock(g, Cards.FromId("REV_373e"), (IPlayable)s, shade, 0, -1, 0, shadow);
            }
        }

        private static void CastCapturedShadowSpell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var captured = (t as Enchantment ?? s as Enchantment)?.CapturedCard;
            if (captured == null || !(captured.Type == CardType.SPELL)) return;
            var spell = (IPlayable)Entity.FromCard(c, captured,
                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            AutoPlayRules.Play(spell, s);
        }

        private static void KidnapMinion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion victim) || victim.Zone != victim.Controller.BoardZone) return;
            if (!c.BoardZone.IsFull)
            {
                var victimController = victim.Controller;
                var captured = victim.Card;
                victimController.BoardZone.Remove(victim);
                victimController.SetasideZone.Add(victim);
                var sack = (Minion)Entity.FromCard(c, Cards.FromId("REV_828t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.SummonBlock(g, sack, -1, (IPlayable)s);
                Generic.AddEnchantmentBlock(g, Cards.FromId("REV_828e"), (IPlayable)s, sack, 0, -1, 0, captured);
            }
            new SetGameTagTask(GameTag.REVEALED, 1, EntityType.SOURCE).Process(g, c, s, t, stack);
            new MoveToGraveYard(EntityType.SOURCE).Process(g, c, s, t, stack);
        }

        private static void ReturnKidnappedMinion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var captured = (t as Enchantment ?? s as Enchantment)?.CapturedCard;
            if (captured == null) return;
            new AddCardTo(captured.Id, EntityType.OP_HAND).Process(g, c, s, t, stack);
        }

        private static void SummonGargonCompanions(Game g, Controller c, IPlayable source, int count)
        {
            var pool = new List<string> { "REV_353t3", "REV_353t4", "REV_353t5" };
            for (int i = 0; i < count && pool.Count > 0 && !c.BoardZone.IsFull; i++)
            {
                int index = pool.Count == 1 ? 0 : g.Random.Next(pool.Count);
                if (pool.Count > 1) g.OnRandomHappened(true);
                var id = pool[index];
                pool.RemoveAt(index);
                var companion = (Minion)Entity.FromCard(c, Cards.FromId(id),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(g, companion, -1, source);
            }
        }

        internal static void InfuseSinfueledGolem(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion dead) || dead.Controller != c) return;
            IPlayable card = null;
            if (g.IdEntityDic.TryGetValue(s.Id, out var entity)) card = entity as IPlayable;
            if (card == null || (card.Zone != c.HandZone && card.Zone != c.DeckZone) || !card.Card.IsSameCardAs(Cards.FromId("REV_843"))) return;
            int total = card[GameTag.TAG_SCRIPT_DATA_NUM_2] + Math.Max(0, dead.AttackDamage);
            card[GameTag.TAG_SCRIPT_DATA_NUM_2] = total;
            int remaining = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (remaining > 1)
            {
                card[GameTag.TAG_SCRIPT_DATA_NUM_1] = remaining - 1;
                return;
            }
            var result = Generic.ChangeEntityBlock(c, card, Cards.FromId("REV_843t"), false);
            if (result is IPlayable infused && (infused.Zone == c.HandZone || infused.Zone == c.DeckZone))
            {
                infused[GameTag.TAG_SCRIPT_DATA_NUM_2] = total;
                Generic.AddEnchantmentBlock(g, Cards.FromId("REV_843e"), infused, infused, total, total);
            }
        }

        private static void OlgraBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion self) || self.Zone != c.BoardZone) return;
            int damaged = c.BoardZone.GetAll().Concat(c.Opponent.BoardZone.GetAll())
                .Count(m => !m.IsDead && !m.ToBeDestroyed && m.Damage > 0);
            if (damaged > 0)
                Generic.AddEnchantmentBlock(g, Cards.FromId("REV_934e"), (IPlayable)s, self, damaged, damaged);
            var targets = c.Opponent.BoardZone.GetAll().Where(m => !m.IsDead && !m.ToBeDestroyed)
                .Cast<ICharacter>().Concat(new ICharacter[] { c.Opponent.Hero })
                .Where(ch => ch.Health > 0).ToArray();
            for (int i = targets.Length - 1; i > 0; i--)
            {
                int j = g.Random.Next(i + 1);
                (targets[i], targets[j]) = (targets[j], targets[i]);
            }
            if (targets.Length > 1) g.OnRandomHappened(true);
            foreach (var target in targets)
            {
                if (g.State != State.RUNNING) break;
                if (self.Zone != c.BoardZone || self.IsDead || self.ToBeDestroyed) break;
                if (target is Minion minion && (minion.Zone != minion.Controller.BoardZone || minion.IsDead || minion.ToBeDestroyed))
                    continue;
                if (target is Hero hero && hero.Health <= 0) continue;
                self.IsExhausted = false;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, self, target, stack);
                g.DeathProcessingAndAuraUpdate();
            }
        }

        private static void VengefulVisageAttack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion attacker) || attacker.Zone != attacker.Controller.BoardZone) return;
            if (!(g.CurrentEventData?.EventTarget is Hero defender) || defender != c.Hero) return;
            if (c.BoardZone.IsFull) return;
            var copy = Generic.Copy(c, s, attacker, Zone.PLAY) as Minion;
            if (copy == null || copy.Zone != c.BoardZone) return;
            copy.IsExhausted = false;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, copy, c.Opponent.Hero, stack);
            g.DeathProcessingAndAuraUpdate();
        }

        private static void PerjuryOffer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            // Perjury is a Rogue card: "another class" means a class other than Rogue (and not Neutral), independent
            // of which hero happens to control the Secret.
            var filter = new OfflinePoolFilter(scope: PoolScope.Wild, type: CardType.SPELL, keyword: GameTag.SECRET);
            var candidates = OfflineCardPools.Candidates(g, c.HeroClass, filter, 79607, PoolDestination.Hand, controller: c)
                .Where(card => card.Implemented && card.Collectible && card[GameTag.SECRET] == 1
                    && card.Class != CardClass.NEUTRAL && card.Class != CardClass.ROGUE)
                .ToArray();
            if (candidates.Length == 0) return;
            var offers = candidates.Length <= 3 ? candidates : DiscoverTask.GetChoices(new[] { candidates }, 3, g.Random);
            if (offers.Length > 1) g.OnRandomHappened(true);
            Generic.CreateChoiceCards(c, s, null, ChoiceType.GENERAL, ChoiceAction.STACK, offers, new CustomTask(CastPerjurySecret));
        }

        private static void CastPerjurySecret(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Spell spell) || spell.Card[GameTag.SECRET] != 1) return;
            c.SetasideZone.Remove(spell);
            ComplexTask.PlaceSecret(spell);
        }

        [OfflinePool("REV_313", 77654)]
        internal static PoolRequirement[] PlantedEvidencePools() => new[]
        {
            new PoolRequirement("spell", CoreCostPools.Spell(), new[] { "DRUID" })
        };

        [OfflinePool("REV_947", 78080)]
        internal static PoolRequirement[] MuckbornServantPools() => new[]
        {
            new PoolRequirement("paladin-card", OfflinePoolDeclarations.PaladinCard(), new[] { "PALADIN" })
        };

        [OfflinePool("REV_951t", 79922)]
        internal static PoolRequirement[] LegendaryInvitationPools() => new[]
        {
            new PoolRequirement("other-class-legendary-minion", OtherClassLegendaryMinion(), new[] { "PALADIN" })
        };

        [OfflinePool("REV_945", 77714)]
        internal static PoolRequirement[] SketchyStrangerPools() => new[]
        {
            new PoolRequirement("any-class-secret", AnyClassSecret(), new[] { "NEUTRAL" })
        };


        private static bool DeckHasNoNeutral(Controller controller) =>
            controller.DeckZone.All(p => p.Card.Class != CardClass.NEUTRAL);

        private static readonly string[] WildseedIds = { "REV_360t", "REV_360t1", "REV_360t2" };

        private static bool IsWildseed(Minion minion) =>
            minion.Card.Id is "REV_360t" or "REV_360t1" or "REV_360t2";

        private static int DamageDealtToEnemyHero(IPlayable source)
        {
            Controller controller = source.Controller;
            var query = source.Game.HistoryFacts.Query;
            return query.Damage(query.ThisTurn)
                .Where(f => f.SourceControllerId == controller.Id && f.VictimType == CardType.HERO
                    && f.VictimControllerId == controller.Opponent.Id)
                .Sum(f => f.Amount);
        }

        private static ISimpleTask DestroyMinionsAtMost(int attack) => new CustomTask((g, c, s, t, stack) =>
        {
            int limit = attack;
            var targets = c.BoardZone.GetAll().Concat(c.Opponent.BoardZone.GetAll())
                .Where(m => m.AttackDamage <= limit).ToArray();
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            foreach (var minion in targets) ctx.Destroy(minion.Id);
        });

        private static Trigger ImbuedAxeTrigger(string enchantmentId) => new Trigger(TriggerType.AFTER_ATTACK)
        {
            TriggerSource = TriggerSource.HERO,
            SingleTask = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var minion in c.BoardZone.GetAll().Where(m => m.Damage > 0).ToArray())
                    Generic.AddEnchantmentBlock(g, Cards.FromId(enchantmentId), (IPlayable)s, minion);
            })
        };

        // ---------------------------------------------------------------- validation helpers

        private static void Require(Card card, string name, CardType type, int cost, int atk, int health, CardClass cls,
            Rarity rarity, int set)
        {
            if ((card.Name ?? "").Trim() != name.Trim() || card.Type != type || card.Cost != cost || card.Class != cls ||
                card.Rarity != rarity || (int)card.Set != set || !card.Collectible || card.AssetId <= 0)
                throw new InvalidOperationException("Unexpected printed card: " + card.Id);
            if (type == CardType.MINION && (card.ATK != atk || card.Health != health))
                throw new InvalidOperationException("Unexpected printed stats: " + card.Id);
            if (type == CardType.WEAPON && (card.ATK != atk || card.Health != health))
                throw new InvalidOperationException("Unexpected printed weapon stats: " + card.Id);
            if (type == CardType.LOCATION && card.Health != health)
                throw new InvalidOperationException("Unexpected printed durability: " + card.Id);
        }

        private static void RequireToken(Card card, string name, CardType type, int cost, int atk, int health,
            CardClass cls, int set)
        {
            if ((card.Name ?? "").Trim() != name.Trim() || card.Type != type || card.Cost != cost || card.Class != cls ||
                (int)card.Set != set || card.Collectible || card.AssetId <= 0 || card.ATK != atk || card.Health != health)
                throw new InvalidOperationException("Unexpected printed token: " + card.Id);
        }

        private static void RequireEnchantment(Card card, string name, CardClass cls, int set)
        {
            if ((card.Name ?? "").Trim() != name.Trim() || card.Type != CardType.ENCHANTMENT || card.Class != cls ||
                (int)card.Set != set || card.Collectible || card.Rarity != Rarity.INVALID)
                throw new InvalidOperationException("Unexpected printed enchantment: " + card.Id);
        }
    }
}
