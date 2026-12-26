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
    /// SHOWDOWN IN THE BADLANDS (WILD_WEST, set 1892) tail batch: the last non-Excavate collectible gaps in this base.
    /// Built on existing shared primitives: MagneticTask's printed tag-2859 extra host race and a Reborn-granting merge
    /// actor (DEEP_015), the timed Paladin Aura facility plus a Restless left-most board Aura (WW_341), the shared
    /// highlander flag with the recurring in-hand transform rule (WW_337 + WW_337t/WW_337e), the official Fractured
    /// split actors WW_422e/WW_422e2 (WW_429), the hand-count trigger family (WW_333), payload-retained weapon removal
    /// (DEEP_012) and a chained Discover with a stat-swap actor (DEEP_001).
    /// Registered by <see cref="WildModules"/> as Wild effect modules and kept out of the frozen legacy random pools.
    /// Runtime proofs: tests/engine-proof/WildWestTailProof.cs.
    ///
    /// Left out of this batch (their new primitives arrived afterwards): WW_348 and WW_401 are now implemented by
    /// <see cref="WildWestLastBatch"/> through the shared sequential-target recipe and a hand-scoped damage pipeline.
    /// </summary>
    internal static class WildWestTailBatch
    {
        private const int WildWest = 1892;

        // Official client tags used by this batch's printed actors.
        private const GameTag MagneticActorTag = (GameTag)2787;   // dbfId of the merge actor
        private const GameTag MagneticSourceTag = (GameTag)853;   // dbfId of the Magnetic minion that merged
        private const GameTag MagnetizeHostRaceTag = (GameTag)2859; // extra host race (11 = Undead)
        private const GameTag ObjectiveTag = (GameTag)2311;
        private const GameTag AuraTag = (GameTag)3429;
        private const GameTag PaladinAuraTag = (GameTag)1724;

        // DEEP_012: private payload key holding the borrowed weapon on the Skulker.
        private const int BorrowedWeaponKey = 1;

        // DEEP_001's two Discover continuations are static definition tasks (not runtime closures) so a pending
        // second Discover survives CloneExact/SaveSnapshot/LoadSnapshot; ContinuationRegistry visits them via
        // WildModules.RegisterContinuations.
        internal static readonly CustomTask BeastDiscoverContinuation = new CustomTask(AfterBeastDiscover);
        internal static readonly CustomTask UndeadDiscoverContinuation = new CustomTask(AfterUndeadDiscover);

        internal static void RegisterContinuations(Action<object, string> visit)
        {
            visit(BeastDiscoverContinuation, "wildwest-tail/DEEP_001/beast-discover/v1");
            visit(UndeadDiscoverContinuation, "wildwest-tail/DEEP_001/undead-discover/v1");
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            // ================================================================ DEEP_015 义肢假手 (Prosthetic Hand)

            // [DEEP_015] Prosthetic Hand — dbf 104524, 3-mana DeathKnight/Paladin Rare 3/1 Mechanical, Magnetic + Reborn.
            // Printed extra host race tag 2859 = 11 (Undead): MagneticTask already reads it, so the hand can be played
            // standalone, magnetized onto Mechs, or magnetized onto Undead; Beast/other hosts are rejected.
            Add(104524, "DEEP_015", card =>
            {
                Require(card, "Prosthetic Hand", CardType.MINION, 3, 3, 1, CardClass.DEATHKNIGHT, Rarity.RARE);
                Require(card.IsRace(Race.MECHANICAL) && card.Modular && card[GameTag.MODULAR] == 1
                    && card[GameTag.REBORN] == 1
                    && card[GameTag.MULTIPLE_CLASSES] == 17 && card[MagneticActorTag] == 104525
                    && card[MagnetizeHostRaceTag] == (int)Race.UNDEAD
                    && card.Text == "<b>Magnetic</b>, <b>Reborn</b>\nCan <b>Magnetize</b> to\nMechs or Undead.",
                    "DEEP_015", "Magnetic Reborn Mech with Undead host race");
                card.Power = new Power { PowerTask = new MagneticTask() };
            });
            // [DEEP_015e] Prosthetic Hand — dbf 104525: official Magnetic merge actor (script stats; grants Reborn).
            // The printed actor is "Increased stats."; Reborn is the magnetic minion's printed keyword, carried onto the
            // host by the merge actor so the combined minion really has Reborn (and dies into a 1-Health host copy).
            Add(104525, "DEEP_015e", card =>
            {
                RequireEnchant(card, "DEEP_015e", CardClass.NEUTRAL, "Prosthetic Hand", "Increased stats.");
                Require(card[GameTag.MODULAR] == 1 && card[MagneticSourceTag] == 104524, "DEEP_015e", "Magnetic merge actor identity");
                card.Power = new Power
                {
                    Enchant = new Enchant(GameTag.REBORN, EffectOperator.SET, 1).WithScriptStats()
                };
            });

            // ================================================================ WW_341 警务光环 (Deputization Aura)

            // [WW_341] Deputization Aura — dbf 100195, 3-mana Paladin Rare Holy spell (timed Aura, lasts 3 turns):
            // Your left-most minion has +2 Attack and Lifesteal. The shared AuraSpellRules owns installation, the
            // three-turn owner-end clock, displayed remaining turns and expiry; the spell's RESTLESS board Aura carries
            // the official WW_341e actor onto the left-most Interactable friendly minion and re-evaluates every update,
            // so it follows the board when the left-most minion dies/leaves or a new minion lands at the left edge.
            Add(100195, "WW_341", card =>
            {
                Require(card, "Deputization Aura", CardType.SPELL, 3, 0, 0, CardClass.PALADIN, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 5 && card[ObjectiveTag] == 1
                    && card[AuraTag] == 1 && card[PaladinAuraTag] == 1
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3
                    && card.Text == "Your left-most minion has +2 Attack and <b>Lifesteal</b>. Lasts @ turns.",
                    "WW_341", "three-turn Holy Paladin Aura");
                AuraSpellRules.Declare(card, 3, AuraSpellClock.OwnerEnd, aura: new Aura(AuraType.BOARD, "WW_341e")
                {
                    Restless = true,
                    Condition = new SelfCondition(p => p is Minion m && m.Controller.BoardZone.FirstInteractable == m)
                });
            });
            // [WW_341e] My Favorite Deputy — dbf 101931: official enchantment actor (+2 Attack and Lifesteal).
            Add(101931, "WW_341e", card =>
            {
                RequireEnchant(card, "WW_341e", CardClass.PALADIN, "My Favorite Deputy", "+2 Attack and <b>Lifesteal</b>.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Lifesteal) };
            });

            // ================================================================ WW_333 交际鱼人 (Howdyfin)

            // [WW_333] Howdyfin — dbf 100113, 2-mana Neutral Epic 2/3 Murloc:
            // Whenever your hand has less than 3 cards in it, get a random Murloc. Per the official ruling it keeps
            // filling the hand to 3 every time the hand size drops below 3 (playing a card, discarding, and after a
            // draw that still leaves fewer than 3). The three event listeners answer the hand-size changes after the
            // event has settled; the task loops until the hand holds 3 cards (or runs out of Murlocs / hand space).
            Add(100113, "WW_333", card =>
            {
                Require(card, "Howdyfin", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.TRIGGER_VISUAL] == 1
                    && card[GameTag.BATTLECRY] == 0 && card[GameTag.DEATHRATTLE] == 0
                    && card.Text == "[x]Whenever your hand has\nless than 3 cards in it,\nget a random Murloc.",
                    "WW_333", "Murloc hand-count trigger");
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        // Entering play itself can lower the hand below three (the play validation snapshot predates
                        // the trigger, so AFTER_PLAY_CARD does not answer its own entry); the friendly ZONE event
                        // fires as the Hand lands on the board, and only that card's own entry is answered here.
                        new Trigger(TriggerType.ZONE)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(HowdyfinOwnEntry)
                        },
                        new Trigger(TriggerType.AFTER_PLAY_CARD)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(HowdyfinFill)
                        },
                        new Trigger(TriggerType.DRAW)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(HowdyfinFill)
                        },
                        new Trigger(TriggerType.DISCARD)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask(HowdyfinFill)
                        })
                };
            });

            // ================================================================ WW_337 荒芜之地的精魂 (Spirit of the Badlands)

            // [WW_337] Spirit of the Badlands — dbf 100100... official dbf 100124, 3-mana Paladin Legendary 3/4 Undead Beast:
            // Battlecry: If your deck started with no duplicates, get a permanent Mirage (WW_337t). The Highlander
            // check is the shared Controller.StartedWithoutDuplicates flag; the token joins the hand as a normal
            // (non-Temporary) card and carries the official WW_337e held-form actor for its recurring transformation.
            Add(100124, "WW_337", card =>
            {
                Require(card, "Spirit of the Badlands", CardType.MINION, 3, 3, 4, CardClass.PALADIN, Rarity.LEGENDARY);
                Require(card.IsRace(Race.UNDEAD) && card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.ELITE] == 1
                    && card.Text == "[x]<b>Battlecry:</b> If your deck started\nwith no duplicates, get\n a <i>permanent</i>  Mirage.",
                    "WW_337", "Highlander Battlecry Undead Beast");
                card.Power = new Power { PowerTask = new CustomTask(SpiritOfTheBadlands) };
            });
            // [WW_337t] Mirage — dbf 101422, 0-mana Paladin Legendary non-collectible spell token:
            // At the start of your turn, transform into a copy of a minion in your deck. (This stays in your hand.)
            // The card's own hand trigger runs the first shift; the WW_337e actor then keeps the recurring shift attached.
            Add(101422, "WW_337t", card =>
            {
                Require(card, "Mirage", CardType.SPELL, 0, 0, 0, CardClass.PALADIN, Rarity.INVALID);
                Require(!card.Collectible && card[GameTag.ELITE] == 1 && card[(GameTag)684] == 1 && card[(GameTag)936] == 1
                    && card.Text == "[x]At the start of your turn,\ntransform into a copy of\na minion in your deck.\n<i>(This stays in your hand.)</i>",
                    "WW_337t", "non-collectible Shifting Spell Mirage token");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask(MirageShift)
                    }
                };
            });
            // [WW_337e] Mirage — dbf 101444: official held-form actor (defining enchantment tag 469 -> WW_337t):
            // "Transforming into minions in your deck." Retained across each transformation and expires when the card
            // finally leaves the hand.
            Add(101444, "WW_337e", card =>
            {
                RequireEnchant(card, "WW_337e", CardClass.PALADIN, "Mirage", "Transforming into minions in your deck.");
                Require(card[(GameTag)469] == 101422, "WW_337e", "held-form actor link to WW_337t");
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
                card.Power = new Power
                {
                    RetainInHeldForm = true,
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        TriggerActivation = TriggerActivation.PLAY,
                        SingleTask = new CustomTask(MirageShift)
                    }
                };
            });

            // ================================================================ WW_429 碎裂巨岩迈沙顿 (Mes'Adune the Fractured)

            // [WW_429] Mes'Adune the Fractured — dbf 101879, 5-mana Mage Legendary 6/5 Elemental:
            // Battlecry: Draw an Elemental. Split it into two halves. Draws a random Elemental minion from the deck,
            // then applies the official Fractured split: the drawn card becomes the first half and a copy the second
            // half, splitting current Cost, Attack and Health (odd values split randomly, Health never below 1) through
            // the registered WW_422e (cost halves) and WW_422e2 (script stat halves) actors, exactly like TIME_030.
            Add(101879, "WW_429", card =>
            {
                Require(card, "Mes'Adune the Fractured", CardType.MINION, 5, 6, 5, CardClass.MAGE, Rarity.LEGENDARY);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1
                    && card.Text == "<b>Battlecry:</b> Draw an Elemental. Split it\ninto two halves.",
                    "WW_429", "Elemental Battlecry Legendary");
                card.Power = new Power { PowerTask = new CustomTask(MesAdune) };
            });

            // ================================================================ DEEP_012 影石潜伏者 (Shadestone Skulker)

            // [DEEP_012] Shadestone Skulker — dbf 102250, 1-mana DemonHunter/Rogue Rare 1/1 Elemental, Rush:
            // Battlecry: Take your weapon and gain its stats. Deathrattle: Give it back.
            // The live weapon is detached from the hero without destroying it (no Deathrattle, no destruction triggers,
            // enchantments and remaining Durability intact), retained as a payload on the Skulker, and its current
            // Attack/Durability are applied as script stats through the official "Borrowed" actor. The Deathrattle
            // re-equips the exact retained weapon once and consumes the payload (the official 28.4.1 loop fix).
            Add(102250, "DEEP_012", card =>
            {
                Require(card, "Shadestone Skulker", CardType.MINION, 1, 1, 1, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.RUSH] == 1 && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.MULTIPLE_CLASSES] == 8256
                    && card.Text == "[x]<b>Rush</b>. <b>Battlecry:</b> Take your\n_weapon and gain its stats._\n<b>Deathrattle:</b> Give it back.",
                    "DEEP_012", "Rush Battlecry Deathrattle dual-class Elemental");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(ShadestoneSkulker),
                    DeathrattleTask = new CustomTask(ShadestoneSkulkerDeathrattle)
                };
            });
            // [DEEP_012e] "Borrowed" — dbf 102251: official holding actor ("Holding {0}."). Script stats carry
            // the borrowed weapon's Attack and Durability onto the Skulker; the retained payload holds the weapon itself.
            Add(102251, "DEEP_012e", card =>
            {
                RequireEnchant(card, "DEEP_012e", CardClass.NEUTRAL, "\"Borrowed\"", "Holding {0}.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)).WithScriptStats() };
            });

            // ================================================================ DEEP_001 错位化石 (Mismatched Fossils)

            // [DEEP_001] Mismatched Fossils — dbf 102151, 3-mana DeathKnight/Hunter Rare spell:
            // Discover a Beast and an Undead. Swap their stats. Two sequential Discover choices (Beast first, then
            // Undead) from the implemented Wild pool of neutral + DeathKnight/Hunter cards of that race; each chosen
            // minion enters hand. The second callback then attaches the official DEEP_001e stat-swap actor (SET Attack
            // / SET Health script values) to both chosen hand cards with each other's current Attack and Health.
            Add(102151, "DEEP_001", card =>
            {
                Require(card, "Mismatched Fossils", CardType.SPELL, 3, 0, 0, CardClass.HUNTER, Rarity.RARE);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.MULTIPLE_CLASSES] == 5
                    && card.Text == "<b>Discover</b> a Beast\nand an Undead.\nSwap their stats.",
                    "DEEP_001", "dual-class Discover spell");
                card.Power = new Power { PowerTask = new CustomTask(MismatchedFossils) };
            });
            // [DEEP_001e] A "New" Species! — dbf 104522: official stat-swap actor ("Stats swapped with another card.").
            // Script values 1/2 set the card's Attack and Health to the other chosen card's current stats.
            Add(104522, "DEEP_001e", card =>
            {
                RequireEnchant(card, "DEEP_001e", CardClass.NEUTRAL, "A \"New\" Species!", "Stats swapped with another card.");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true }
                };
            });
        }

        // ---------------------------------------------------------------- DEEP_015 / WW_341 need no custom task

        // ---------------------------------------------------------------- WW_333 Howdyfin

        // Fill the hand back to three with random Murlocs, one random draw per generated card. The generated cards
        // enter hand through the normal hand phase so other hand-entry rules see them; the loop stops at three.
        private static void HowdyfinOwnEntry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || target != me || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            HowdyfinFill(game, controller, source, target, stack);
        }

        private static void HowdyfinFill(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            for (int guard = 0; guard < 10 && controller.HandZone.Count < 3 && !controller.HandZone.IsFull; guard++)
            {
                var cards = RandomCardTask.GetCardList(source, CardType.MINION, race: Race.MURLOC, controller: controller)
                    .Where(c => c != null && c.Collectible && c.Implemented)
                    .GroupBy(c => c.Id, StringComparer.Ordinal)
                    .Select(g => g.First())
                    .ToArray();
                if (cards.Length == 0) return;
                var chosen = cards.Length == 1 ? cards[0] : cards[game.Random.Next(cards.Length)];
                if (cards.Length > 1) game.OnRandomHappened(true);
                var got = Entity.FromCard(controller, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                if (!Generic.AddHandPhase.Invoke(controller, got)) return;
            }
        }

        // ---------------------------------------------------------------- WW_337 Mirage

        // WW_337: Highlander Battlecry gets one permanent (non-Temporary) Mirage token and enrolls its held-form actor.
        private static void SpiritOfTheBadlands(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!controller.StartedWithoutDuplicates) return;
            var mirage = Entity.FromCard(controller, Cards.FromId("WW_337t"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            if (!Generic.AddHandPhase.Invoke(controller, mirage)) return;
            if (mirage.Zone == controller.HandZone) HandProgressRules.EnrollHeldForm(mirage, "WW_337e");
        }

        // WW_337t / WW_337e: at the start of the controller's turn, transform the held card into a copy of a random
        // minion in the controller's deck. The first shift runs from the token's own hand trigger and enrolls the
        // WW_337e recurrence; later shifts run from the retained actor, which TransformHeld keeps across the change.
        private static void MirageShift(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var recurrence = source as Enchantment;
            var card = (recurrence == null ? source : recurrence.Target) as IPlayable;
            if (card == null || card.Zone != controller.HandZone) return;
            if (recurrence == null && card.AppliedEnchantments?.Any(e => e.Card.Id == "WW_337e") == true) return;
            var deck = controller.DeckZone.GetAll()
                .Where(p => p != null && !p.ToBeDestroyed && p.Card != null && p.Card.Type == CardType.MINION)
                .ToArray();
            if (deck.Length == 0) return;
            var pick = deck.Length == 1 ? deck[0] : deck[game.Random.Next(deck.Length)];
            if (deck.Length > 1) game.OnRandomHappened(true);
            var changed = HandProgressRules.TransformHeld(card, pick.Card, recurrence);
            if (changed == null) return;
            if (recurrence == null) HandProgressRules.EnrollHeldForm(changed, "WW_337e");
        }

        // ---------------------------------------------------------------- WW_429 Mes'Adune the Fractured

        // Draw one random Elemental minion from the deck, then split it into two halves. The drawn card becomes the
        // first half; a copy of its pre-split state becomes the second half. Odd Cost/Attack/Health values are split
        // randomly between the halves (sum preserved), Health never below 1, Cost never below 0.
        private static void MesAdune(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var elementals = controller.DeckZone.GetAll()
                .Where(p => p != null && !p.ToBeDestroyed && p.Card != null && p.Card.Type == CardType.MINION
                    && p.Card.IsRace(Race.ELEMENTAL))
                .ToArray();
            if (elementals.Length == 0) return;
            var pick = elementals.Length == 1 ? elementals[0] : elementals[game.Random.Next(elementals.Length)];
            if (elementals.Length > 1) game.OnRandomHappened(true);
            var drawn = Generic.Draw(controller, pick);
            if (!(drawn is Minion original) || original.Zone != controller.HandZone) return;

            int cost = original.Cost, attack = Math.Max(0, original.AttackDamage), health = Math.Max(1, original.BaseHealth);
            int Split(int value) => value / 2 + (value % 2 != 0 ? game.Random.Next(2) : 0);
            int cost1 = Split(cost), attack1 = Split(attack), health1 = Split(health);
            int cost2 = cost - cost1, attack2 = attack - attack1, health2 = Math.Max(1, health - health1);

            void Realize(IPlayable half, int splitCost, int splitAttack, int splitHealth)
            {
                half[HandProgressRules.PrivateAttachmentTarget] = half.Id;
                Generic.AddEnchantmentBlock(game, Cards.FromId("WW_422e2"), (IPlayable)source, half, splitAttack, Math.Max(1, splitHealth));
                Enchantment.GetInstance(controller, (IPlayable)source, half, Cards.FromId("WW_422e"), cost - splitCost);
                var stats = half.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "WW_422e2");
                if (stats != null)
                {
                    stats[GameTag.TAG_SCRIPT_DATA_NUM_1] = splitAttack;
                    stats[GameTag.TAG_SCRIPT_DATA_NUM_2] = Math.Max(1, splitHealth);
                }
                ((Minion)half).Damage = 0;
                if (game.History)
                    game.PowerHistory.Add(SabberStoneCore.Kettle.PowerHistoryBuilder.TagChange(half.Id, GameTag.COST, half.Cost));
            }

            var snapshot = PayloadRules.Store(source, 1, original, (PayloadPolicy)0);
            Realize(original, cost1, attack1, health1);
            Generic.Copy(controller, source, snapshot, Zone.HAND, preserveCapturedState: true,
                initialize: copy => Realize(copy, cost2, attack2, health2));
            PayloadRules.Clear(source);
        }

        // ---------------------------------------------------------------- DEEP_012 Shadestone Skulker

        // Take the equipped weapon without destroying it: detach from the hero, retain the live entity as a payload on
        // the Skulker and grant its current Attack/Durability as script stats through the official Borrowed actor.
        private static void ShadestoneSkulker(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            var hero = controller.Hero;
            var weapon = hero.Weapon;
            if (weapon == null) return;
            int attack = weapon.AttackDamage;
            int durability = weapon.Durability;
            // Remove the weapon from the hero without firing its Deathrattle or destruction triggers and without
            // stripping its enchantments; it stays the same live entity while "borrowed".
            hero.Weapon = null;
            hero.EquippedWeapon = 0;
            weapon[GameTag.ZONE] = (int)Zone.SETASIDE;
            PayloadRules.Retain(me, BorrowedWeaponKey, weapon);
            Generic.AddEnchantmentBlock(game, Cards.FromId("DEEP_012e"), me, me, attack, durability);
        }

        // Give the retained weapon back exactly as it was: same entity, Attack, remaining Durability, damage and
        // enchantments. The payload is consumed first, so a repeated Deathrattle trigger never returns a second copy.
        private static void ShadestoneSkulkerDeathrattle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var entry = PayloadRules.Entries(source, BorrowedWeaponKey).FirstOrDefault();
            if (entry == null) return;
            if (!(entry is Weapon weapon) || weapon.Zone != null) return;
            PayloadRules.Remove(entry);
            if (weapon.Controller != controller)
            {
                weapon.Controller = controller;
                weapon[GameTag.CONTROLLER] = controller.PlayerId;
            }
            controller.Hero.AddWeapon(weapon);
        }

        // ---------------------------------------------------------------- DEEP_001 Mismatched Fossils

        // Discover a Beast and an Undead from the implemented Wild pool of Neutral + DeathKnight/Hunter minions of
        // that race. Each chosen card enters hand; the first chosen card's entity id is kept in script data 1 on the
        // spell so the second callback can swap the two hand cards' stats without a runtime closure.
        private static void MismatchedFossils(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var spell = (IPlayable)source;
            spell[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
            var beasts = MismatchedOffers(game, controller, source, Race.BEAST);
            if (beasts.Length == 0) return;
            if (!new EffectContext(game, controller.Id, source.Id, stack: stack)
                    .Discover(beasts, ChoiceAction.HAND, BeastDiscoverContinuation))
                return;
        }

        private static void AfterBeastDiscover(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var spell = (IPlayable)source;
            if (target != null && target.Zone == controller.HandZone)
                spell[GameTag.TAG_SCRIPT_DATA_NUM_1] = target.Id;
            if (game.State != State.RUNNING) return;
            var undead = MismatchedOffers(game, controller, source, Race.UNDEAD);
            if (undead.Length == 0) return;
            new EffectContext(game, controller.Id, source.Id, stack: new TaskStack())
                .Discover(undead, ChoiceAction.HAND, UndeadDiscoverContinuation);
        }

        private static void AfterUndeadDiscover(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var spell = (IPlayable)source;
            int beastId = spell[GameTag.TAG_SCRIPT_DATA_NUM_1];
            spell[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
            if (beastId == 0 || target == null || target.Zone != controller.HandZone) return;
            if (!game.IdEntityDic.TryGetValue(beastId, out var first) || first is not Minion beast || beast.Zone != controller.HandZone)
                return;
            if (!(target is Minion undead)) return;
            int beastAttack = beast[GameTag.ATK], beastHealth = beast[GameTag.HEALTH];
            int undeadAttack = undead[GameTag.ATK], undeadHealth = undead[GameTag.HEALTH];
            var swap = Cards.FromId("DEEP_001e");
            Generic.AddEnchantmentBlock(game, swap, spell, beast, undeadAttack, undeadHealth);
            Generic.AddEnchantmentBlock(game, swap, spell, undead, beastAttack, beastHealth);
        }

        private static Card[] MismatchedOffers(Game game, Controller controller, IEntity source, Race race)
        {
            var cards = RandomCardTask.GetCardList(source, CardType.MINION, race: race, controller: controller)
                .Where(c => c != null && c.Collectible && c.Implemented
                    && (c.Class == CardClass.NEUTRAL || CardClassRules.IsClassCard(c, CardClass.DEATHKNIGHT)
                        || CardClassRules.IsClassCard(c, CardClass.HUNTER)))
                .GroupBy(c => c.Id, StringComparer.Ordinal)
                .Select(g => g.First())
                .ToArray();
            if (cards.Length == 0) return Array.Empty<Card>();
            return cards.Length <= 3 ? cards : DiscoverTask.GetChoices(new[] { cards }, 3, game.Random);
        }

        // ---------------------------------------------------------------- printed data assertions

        private static void Require(Card card, string name, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity)
        {
            if (card == null || card.Id == null || card.Name != name || card.Type != type || card.Cost != cost
                || card.Class != cardClass || card.Rarity != rarity || (int)card.Set != WildWest
                || (type == CardType.MINION && (card.ATK != atk || card.Health != health)))
                throw new InvalidOperationException("Unexpected printed card: " + (card?.Id ?? "<null>") + " got "
                    + card?.AssetId + "/" + card?.Name + "/" + card?.Type + "/" + card?.Cost + "/" + card?.ATK + "/"
                    + card?.Health + "/" + card?.Class + "/" + card?.Rarity + "/" + (int?)card?.Set
                    + " expected " + name + "/" + type + "/" + cost + "/" + atk + "/" + health + "/" + cardClass + "/" + rarity);
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name, string text)
        {
            if (card == null || card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass
                || card.Name != name || card.Text != text || (int)card.Set != WildWest || card.Collectible)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id + " got " + card?.Name
                    + "/" + card?.Type + "/" + card?.Class + "/" + card?.Text + "/" + card?.Collectible + "/" + (int?)card?.Set);
        }
    }
}
