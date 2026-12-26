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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Forged in the Barrens (set 1525) batch. The first slice implements the Frenzy keyword as a one-shot
    /// <see cref="TriggerType.TAKE_DAMAGE"/> listener gated on the minion surviving the resolved damage, plus a
    /// group of straightforward Battlecry / Deathrattle / spell / aura / Watch Post / Sigil cards.
    ///
    /// Frenzy ("After this minion survives damage, trigger once") follows the trial's official wording: the trigger
    /// only validates when the minion is still alive after damage was applied (lethal hits, Divine Shield absorption
    /// and zero-damage events never fire it) and is removed when it fires, so healing and taking damage again never
    /// triggers it a second time. The minion has to be on the battlefield when damage resolves; Frenzy is text and
    /// is therefore removable by Silence along with the rest of the minion's activated trigger.
    /// </summary>
    internal static class WildBarrensBatch
    {
        private const int Barrens = 1525;
        private const int MiniSet = 1824;

        // Official rule: "Frenzy: After this minion survives damage, trigger once." The TakeDamageEvent is raised
        // after damage has been applied and after lethal damage has flagged the minion, so !IsDead (Health > 0 and
        // !ToBeDestroyed) is exactly "survived". CurrentEventData.EventNumber is the damage that was just taken;
        // a zero-damage event is not "damage" and must not arm Frenzy. RemoveAfterTriggered makes it one-shot.
        // Shared with later cards that carry the keyword outside the Barrens set (WON_143 Infinite Amalgam).
        internal static Trigger Frenzy(ISimpleTask task) => new Trigger(TriggerType.TAKE_DAMAGE)
        {
            TriggerSource = TriggerSource.SELF,
            Condition = new SelfCondition(p => p is Minion m && m.Zone == m.Controller.BoardZone
                && !m.IsDead && m.Health > 0 && !m.ToBeDestroyed
                && m.Game.CurrentEventData != null && m.Game.CurrentEventData.EventNumber > 0),
            RemoveAfterTriggered = true,
            SingleTask = task
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            WildBarrensComplete.Apply(Add);

            // ============================================================ NEUTRAL

            // BAR_020 Razormane Raider — 5-mana 5/6 Quilboar: Frenzy: Attack a random enemy.
            // The random enemy is any enemy character (hero or minion), matching the shared forced-attack shape of
            // Terror of the Wastes / Gnome Muncher: the attack runs through the ordinary combat pipeline so damage,
            // Taunt-independent target choice, retaliation and death processing are the normal ones.
            Add(62701, "BAR_020", card => card.Power = new Power
            {
                Trigger = Frenzy(new CustomTask(AttackRandomEnemy))
            });

            // BAR_021 Gold Road Grunt — 5-mana 3/7 with Taunt: Frenzy: Gain Armor equal to the damage taken.
            // The damage event's resolved amount is still on CurrentEventData while the trigger task runs.
            Add(62702, "BAR_021", card => card.Power = new Power
            {
                Trigger = Frenzy(ComplexTask.Create(new GetEventNumberTask(), new ArmorTask()))
            });

            // BAR_022 Peon — 2-mana 2/3: Frenzy: Add a random spell from your class to your hand.
            Add(62703, "BAR_022", card => card.Power = new Power
            {
                Trigger = Frenzy(ComplexTask.Create(new RandomCardTask(EntityType.HERO, CardType.SPELL), new AddStackTo(EntityType.HAND)))
            });

            // BAR_024 Oasis Thrasher — 2-mana 2/3 Quilboar: Frenzy: Deal 3 damage to the enemy hero.
            Add(62705, "BAR_024", card => card.Power = new Power
            {
                Trigger = Frenzy(new DamageTask(3, EntityType.OP_HERO))
            });

            // BAR_025 Sunwell Initiate — 3-mana 3/4: Frenzy: Gain Divine Shield.
            Add(62706, "BAR_025", card => card.Power = new Power
            {
                Trigger = Frenzy(ComplexTask.DivineShield(EntityType.SOURCE))
            });

            // BAR_026 Death's Head Cultist — 3-mana 2/4 with Taunt: Deathrattle: Restore 4 Health to your hero.
            Add(62744, "BAR_026", card => card.Power = new Power
            {
                DeathrattleTask = new HealTask(4, EntityType.HERO)
            });

            // BAR_027 Darkspear Berserker — 4-mana 5/7: Deathrattle: Deal 5 damage to your hero.
            Add(62745, "BAR_027", card => card.Power = new Power
            {
                DeathrattleTask = new DamageTask(5, EntityType.HERO)
            });

            // BAR_060 Hog Rancher — 3-mana 3/2: Battlecry: Summon a 2/1 Hog with Rush.
            Add(62481, "BAR_060", card => card.Power = new Power
            {
                PowerTask = new SummonTask("BAR_060t", SummonSide.RIGHT)
            });
            Add(63189, "BAR_060t"); // Hog 2/1 Rush, printed

            // BAR_061 Ratchet Privateer — 3-mana 4/3 Pirate: Battlecry: Give your weapon +1 Attack.
            // No weapon equipped means no effect (the printed enchantment is only attached to an equipped weapon).
            Add(62482, "BAR_061", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.Hero.Weapon is Weapon weapon)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_061e"), (IPlayable)s, weapon);
                })
            });
            Add(63379, "BAR_061e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            // BAR_062 Lushwater Murcenary — 2-mana 3/2 Murloc: Battlecry: If you control a Murloc, gain +1/+1.
            // It is itself a Murloc and is on the board when the Battlecry resolves, so the condition is met by itself.
            Add(62483, "BAR_062", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller.BoardZone.AnyInteractable(m => m.Card.IsRace(Race.MURLOC))),
                    new AddEnchantmentTask("BAR_062e", EntityType.SOURCE))
            });
            Add(62579, "BAR_062e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // BAR_063 Lushwater Scout — 2-mana 1/3 Murloc: After you summon a Murloc, give it +1 Attack and Rush.
            // "it" is the summoned Murloc; the Scout itself is excluded (the official increment is "others").
            Add(62484, "BAR_063", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    Condition = new SelfCondition(p => p is Minion m && m.Card.IsRace(Race.MURLOC)),
                    SingleTask = new AddEnchantmentTask("BAR_063e", EntityType.TARGET)
                }
            });
            Add(62492, "BAR_063e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1), Effects.Rush)
            });

            // BAR_065 Venomous Scorpid — 3-mana 1/3 Beast with Poisonous: Battlecry: Discover a spell.
            Add(62486, "BAR_065", card => card.Power = new Power
            {
                PowerTask = new DiscoverTask(CardType.SPELL)
            });

            // BAR_069 Injured Marauder — 4-mana 5/10 with Taunt: Battlecry: Deal 6 damage to this minion.
            Add(62548, "BAR_069", card => card.Power = new Power
            {
                PowerTask = new DamageTask(6, EntityType.SOURCE)
            });

            // BAR_070 Gruntled Patron — 4-mana 3/3: Frenzy: Summon another Gruntled Patron.
            Add(62549, "BAR_070", card => card.Power = new Power
            {
                Trigger = Frenzy(new SummonTask("BAR_070", SummonSide.RIGHT))
            });

            // BAR_071 Taurajo Brave — 6-mana 4/8: Frenzy: Destroy a random enemy minion.
            Add(62550, "BAR_071", card => card.Power = new Power
            {
                Trigger = Frenzy(ComplexTask.DestroyRandomTargets(1, EntityType.OP_MINIONS))
            });

            // BAR_072 Burning Blade Acolyte — 5-mana 1/1: Deathrattle: Summon a 5/8 Demonspawn with Taunt.
            Add(62581, "BAR_072", card => card.Power = new Power
            {
                DeathrattleTask = new SummonTask("BAR_072t", SummonSide.DEATHRATTLE)
            });
            Add(62589, "BAR_072t"); // Demonspawn 5/8 Taunt, printed

            // BAR_073 Barrens Blacksmith — 5-mana 3/5: Frenzy: Give your other minions +2/+2.
            Add(62582, "BAR_073", card => card.Power = new Power
            {
                Trigger = Frenzy(new AddEnchantmentTask("BAR_073e", EntityType.MINIONS_NOSOURCE))
            });
            Add(63241, "BAR_073e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // BAR_074 Far Watch Post — 2-mana 2/3 with Can't attack (printed):
            // After your opponent draws a card, it costs (1) more (up to 10).
            // Each draw attaches one official Spotted! cost enchantment to the drawn card; the count is capped at ten.
            Add(62583, "BAR_074", card =>
            {
                card.SetPrintedCantAttack(); // printed "Can't attack."; the pinned tag row carries no CANT_ATTACK entry
                card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Playable drawn) return;
                        int stacks = drawn.AppliedEnchantments?.Count(e => e.Card.Id == "BAR_074e") ?? 0;
                        if (stacks >= 10) return;
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_074e"), (IPlayable)s, drawn);
                    })
                }
            };
            });
            Add(65555, "BAR_074e", card => card.Power = new Power { Enchant = new Enchant(Effects.AddCost(1)) });

            // BAR_075 Crossroads Watch Post — 4-mana 4/6 with Can't attack (printed):
            // Whenever your opponent casts a spell, give your minions +1/+1.
            Add(62584, "BAR_075", card =>
            {
                card.SetPrintedCantAttack(); // printed "Can't attack."
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new AddEnchantmentTask("BAR_075e", EntityType.MINIONS)
                    }
                };
            });
            Add(63255, "BAR_075e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // BAR_076 Mor'shan Watch Post — 3-mana 3/5 with Can't attack (printed):
            // After your opponent plays a minion, summon a 2/2 Grunt.
            Add(62585, "BAR_076", card =>
            {
                card.SetPrintedCantAttack(); // printed "Can't attack."
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new SummonTask("BAR_076t", SummonSide.RIGHT)
                    }
                };
            });
            Add(63256, "BAR_076t"); // Watchful Grunt 2/2, printed

            // BAR_078 Blademaster Samuro — 4-mana 1/6 with Rush (printed):
            // Frenzy: Deal damage equal to this minion's Attack to all enemy minions.
            Add(62587, "BAR_078", card => card.Power = new Power
            {
                Trigger = Frenzy(new CustomTask((g, c, s, t, stack) =>
                {
                    if (s is not ICharacter samuro) return;
                    int damage = samuro.AttackDamage;
                    if (damage > 0)
                        new DamageTask(damage, EntityType.OP_MINIONS).Process(g, c, s, t, stack);
                }))
            });

            // BAR_881 Invigorating Sermon — 4-mana Paladin Holy spell:
            // Give +1/+1 to all minions in your hand, deck, and battlefield.
            // Only friendly minions are touched; spells, weapons and the opponent's zones are not.
            Add(63079, "BAR_881", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var targets = c.BoardZone.Interactable.Where(m => !m.IsDead)
                        .Concat(c.HandZone.OfType<Minion>())
                        .Concat(c.DeckZone.OfType<Minion>())
                        .ToArray();
                    foreach (var minion in targets)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_881e"), (IPlayable)s, minion);
                })
            });
            Add(65589, "BAR_881e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // BAR_309 Desperate Prayer — 0-mana Priest Holy spell: Restore 5 Health to each hero.
            Add(62873, "BAR_309", card => card.Power = new Power
            {
                PowerTask = new HealTask(5, EntityType.HEROES)
            });

            // BAR_533 Thorngrowth Sentries — 2-mana Druid Nature spell: Summon two 1/2 Turtles with Taunt.
            Add(63021, "BAR_533", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
                card.Power = new Power { PowerTask = new SummonTask("BAR_533t", 2) };
            });
            Add(63026, "BAR_533t"); // Thornguard Turtle 1/2 Taunt, printed

            // BAR_534 Pride's Fury — 4-mana Druid spell: Give your minions +1/+3.
            Add(63027, "BAR_534", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("BAR_534e", EntityType.MINIONS)
            });
            Add(63028, "BAR_534e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(3))
            });

            // BAR_535 Thickhide Kodo — 4-mana 3/5 Beast with Taunt: Deathrattle: Gain 5 Armor.
            Add(63029, "BAR_535", card => card.Power = new Power
            {
                DeathrattleTask = new ArmorTask(5)
            });

            // BAR_541 Runed Orb — 2-mana Mage Fire spell: Deal $2 damage. Discover a spell.
            // Target any character; the damage resolves before the Discover choice is offered, like Arcane Breath.
            Add(63056, "BAR_541", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t != null)
                            new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        new DiscoverTask(CardType.SPELL).Process(g, c, s, t, stack);
                    })
                };
            });

            // BAR_743 Toad of the Wilds — 2-mana 2/2 Beast with Taunt:
            // Battlecry: If you're holding a Nature spell, gain +2 Health.
            Add(63250, "BAR_743", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller.HandZone.Any(card => card is Spell
                        && card.Card[GameTag.SPELL_SCHOOL] == 4)),
                    new AddEnchantmentTask("BAR_743e", EntityType.SOURCE))
            });
            Add(63258, "BAR_743e", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2)) });

            // BAR_745 Hecklefang Hyena — 2-mana 2/4 Beast: Battlecry: Deal 3 damage to your hero.
            Add(63252, "BAR_745", card => card.Power = new Power
            {
                PowerTask = new DamageTask(3, EntityType.HERO)
            });

            // BAR_750 Earth Revenant — 4-mana 2/6 Elemental with Taunt:
            // Battlecry: Deal 1 damage to all enemy minions.
            Add(63508, "BAR_750", card => card.Power = new Power
            {
                PowerTask = new DamageTask(1, EntityType.OP_MINIONS)
            });

            // BAR_751 Spawnpool Forager — 1-mana 1/2 Murloc: Deathrattle: Summon a 1/1 Tinyfin.
            Add(63509, "BAR_751", card => card.Power = new Power
            {
                DeathrattleTask = new SummonTask("BAR_751t", SummonSide.DEATHRATTLE)
            });
            Add(63527, "BAR_751t"); // Diremuck Tinyfin 1/1, printed

            // BAR_840 Whirling Combatant — 4-mana 3/6 Warrior: Battlecry and Frenzy: Deal 1 damage to all other minions.
            Add(63126, "BAR_840", card => card.Power = new Power
            {
                PowerTask = new DamageTask(1, EntityType.ALLMINIONS_NOSOURCE),
                Trigger = Frenzy(new DamageTask(1, EntityType.ALLMINIONS_NOSOURCE))
            });

            // BAR_843 Warsong Envoy — 1-mana 1/3 Warrior: Frenzy: Gain +1 Attack for each damaged character.
            // Damaged characters are all heroes and minions (both sides) with Damage > 0; the Envoy itself has just
            // taken damage and is therefore counted. ApplyEffectTask adds permanent Attack until Silence resets it.
            Add(63117, "BAR_843", card => card.Power = new Power
            {
                Trigger = Frenzy(new CustomTask((g, c, s, t, stack) =>
                {
                    int count = g.Characters.Count(ch => ch.Damage > 0);
                    if (count > 0)
                        new ApplyEffectTask(EntityType.SOURCE, Effects.Attack_N(count)).Process(g, c, s, t, stack);
                }))
            });

            // BAR_844 Outrider's Axe — 4-mana 3/3 Warrior weapon:
            // After your hero attacks and kills a minion, draw a card.
            Add(63118, "BAR_844", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.CurrentEventData?.EventTarget is Minion { IsDead: true })
                            new DrawTask(1).Process(g, c, s, t, stack);
                    })
                }
            });

            // BAR_846 Mor'shan Elite — 5-mana 4/4 Warrior with Taunt:
            // Battlecry: If your hero attacked this turn, summon a copy of this.
            Add(63124, "BAR_846", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Conditional(SelfCondition.HasMyHeroAttackedThisTurn, new SummonCopyTask(EntityType.SOURCE))
            });

            // BAR_854 Kindling Elemental — 1-mana 1/2 Elemental:
            // Battlecry: The next Elemental you play costs (1) less.
            // The controller-scoped one-use rule matches Elemental cards played from hand (any card type) and survives
            // until that Elemental is played; non-Elemental cards never consume it.
            Add(63277, "BAR_854", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => CostRules.AddNextCardRule(c, race: Race.ELEMENTAL, reduction: 1))
            });

            // BAR_860 Firemancer Flurgl — 4-mana 2/3 Murloc Legendary:
            // After you play a Murloc, deal 1 damage to all enemies.
            // Flurgl is itself a Murloc, so playing it pings immediately: the play-time PowerTask covers that first
            // Murloc (the After Play Minion listener is only validated before a minion enters play, so a minion's own
            // AFTER_PLAY_MINION trigger cannot see its own play). The trigger covers every later friendly Murloc.
            Add(63272, "BAR_860", card => card.Power = new Power
            {
                PowerTask = new DamageTask(1, EntityType.ENEMIES),
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion m && m.Card.IsRace(Race.MURLOC)),
                    SingleTask = new DamageTask(1, EntityType.ENEMIES)
                }
            });

            // BAR_890 Crossroads Gossiper — 3-mana 4/3: After a friendly Secret is revealed, gain +2/+2.
            Add(63019, "BAR_890", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.SECRET_REVEALED)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("BAR_890e", EntityType.SOURCE)
                }
            });
            Add(63427, "BAR_890e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // BAR_896 Stonemaul Anchorman — 5-mana 4/6 Warrior with Rush (printed): Frenzy: Draw a card.
            Add(63701, "BAR_896", card => card.Power = new Power
            {
                Trigger = Frenzy(new DrawTask(1))
            });

            // BAR_915 Kabal Outfitter — 3-mana 3/3 Warlock: Battlecry and Deathrattle:
            // Give another random friendly minion +1/+1.
            Add(63215, "BAR_915", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => BuffRandomOtherFriendly(g, c, s, "BAR_915e")),
                DeathrattleTask = new CustomTask((g, c, s, t, stack) => BuffRandomOtherFriendly(g, c, s, "BAR_915e"))
            });
            Add(63223, "BAR_915e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // BAR_917 Barrens Scavenger — 6-mana 6/6 with Taunt: Costs (1) while your deck has 10 or fewer cards.
            Add(63217, "BAR_917", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET,
                    new SelfCondition(p => p.Controller.DeckZone.Count <= 10))
            });

            // ============================================================ DRUID

            // WC_006? Lady Anacondra handled below if added.

            // BAR_720 Guff Runetotem — 3-mana 2/4 Druid Legendary:
            // After you cast a Nature spell, give another friendly minion +2/+2.
            Add(63227, "BAR_720", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 4),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var others = c.BoardZone.Interactable.Where(m => m.Id != ((IPlayable)s).Id && !m.IsDead).ToArray();
                        if (others.Length == 0) return;
                        var pick = others.Length == 1 ? others[0] : others[g.Random.Next(others.Length)];
                        if (others.Length > 1) g.OnRandomHappened(true);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_720e"), (IPlayable)s, pick);
                    })
                }
            });
            Add(63228, "BAR_720e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // ============================================================ HUNTER

            // WC_008 Sin'dorei Scentfinder — 4-mana 1/6: Frenzy: Summon four 1/1 Hyenas with Rush.
            // BAR_035t Swift Hyena (1/1 Rush) is already registered by the CORE Hunter/Rogue module (CORE_BAR_035).
            Add(63335, "WC_008", card => card.Power = new Power
            {
                Trigger = Frenzy(new SummonTask("BAR_035t", 4, SummonSide.RIGHT))
            });

            // ============================================================ PALADIN

            // BAR_534 etc. above.

            // ============================================================ PRIEST

            // BAR_308 Power Word: Fortitude — 8-mana Priest Holy spell:
            // Give a minion +3/+5. Costs (1) less for each spell in your hand (itself included while in hand).
            Add(62872, "BAR_308", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller.HandZone.Count(card2 => card2 is Spell), EffectOperator.SUB),
                    PowerTask = new AddEnchantmentTask("BAR_308e", EntityType.TARGET)
                };
            });
            Add(62880, "BAR_308e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(5))
            });

            // BAR_744 Spirit Healer — 4-mana 3/6: After you cast a Holy spell, give a random friendly minion +2 Health.
            Add(63251, "BAR_744", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 5),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var candidates = c.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                        if (candidates.Length == 0) return;
                        var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                        if (candidates.Length > 1) g.OnRandomHappened(true);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_744e"), (IPlayable)s, pick);
                    })
                }
            });
            Add(63529, "BAR_744e", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2)) });

            // ============================================================ ROGUE

            // BAR_320 Efficient Octo-bot — 2-mana 2/3: Frenzy: Reduce the Cost of cards in your hand by (1).
            Add(62891, "BAR_320", card => card.Power = new Power
            {
                Trigger = Frenzy(new AddEnchantmentTask("BAR_320e", EntityType.HAND))
            });
            Add(62899, "BAR_320e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            // BAR_538 Druid of the Plains — 7-mana 7/6 with Rush (printed):
            // Frenzy: Transform into a 6/7 Kodo with Taunt.
            Add(63038, "BAR_538", card => card.Power = new Power
            {
                Trigger = Frenzy(new TransformTask("BAR_538t", EntityType.SOURCE))
            });
            Add(63039, "BAR_538t"); // 6/7 Kodo with Taunt, printed

            // ============================================================ SHAMAN

            // BAR_041 Nofin Can Stop Us — 3-mana Shaman spell:
            // Give your minions +1/+1. Give your Murlocs an extra +1/+1.
            // Non-Murlocs receive Mrrgrrrrgle (+1/+1); Murlocs receive MrrGRRRRgle (+2/+2), the official combined token.
            Add(63069, "BAR_041", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var minion in c.BoardZone.Interactable.Where(m => !m.IsDead).ToArray())
                    {
                        string enchant = minion.Card.IsRace(Race.MURLOC) ? "BAR_041e2" : "BAR_041e";
                        Generic.AddEnchantmentBlock(g, Cards.FromId(enchant), (IPlayable)s, minion);
                    }
                })
            });
            Add(63075, "BAR_041e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            Add(65327, "BAR_041e2", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // BAR_045 Arid Stormer — 3-mana 2/5 Elemental Shaman:
            // Battlecry: If you played an Elemental last turn, gain Rush and Windfury.
            Add(63072, "BAR_045", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Conditional(SelfCondition.ElementalPlayedLastTurn,
                    new AddEnchantmentTask("BAR_045e", EntityType.SOURCE))
            });
            Add(63513, "BAR_045e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Rush, Effects.Windfury)
            });

            // WC_003 Sigil of Summoning — 2-mana Demon Hunter Shadow spell with Sigil:
            // At the start of your next turn, summon two 2/2 Demons with Taunt.
            Add(63264, "WC_003", card =>
            {
                Sigil(card, new SummonTask("WC_003t", 2));
            });
            Add(63500, "WC_003t"); // Wailing Demon 2/2 Taunt, printed

            // ============================================================ WARLOCK

            // BAR_915 etc. above.

            // ============================================================ WARRIOR

            // BAR_535 etc. above.

            // ============================================================ DEMON HUNTER

            // BAR_306 Sigil of Flame — 2-mana Demon Hunter Fire spell with Sigil:
            // At the start of your next turn, deal $3 damage to all minions.
            Add(62845, "BAR_306", card =>
            {
                Sigil(card, new DamageTask(3, EntityType.ALLMINIONS, spellDmg: true));
            });

            // BAR_705 Sigil of Silence — Demon Hunter Shadow spell with Sigil:
            // At the start of your next turn, Silence all enemy minions.
            Add(63467, "BAR_705", card =>
            {
                Sigil(card, new SilenceTask(EntityType.OP_MINIONS));
            });

            // ============================================================ WAILING CAVERNS (WC_*)

            // WC_007 Serpentbloom — 0-mana Druid/Hunter Nature spell: Give a friendly Beast Poisonous.
            Add(63334, "WC_007", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.BEAST }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("WC_007e", EntityType.TARGET) };
            });
            Add(63692, "WC_007e", card => card.Power = new Power
            {
                Enchant = new Enchant(GameTag.POISONOUS, EffectOperator.SET, 1)
            });

            // WC_014 Against All Odds — 5-mana Priest Holy spell: Destroy ALL odd-Attack minions.
            Add(63347, "WC_014", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new IncludeTask(EntityType.ALLMINIONS),
                    new FilterStackTask(new SelfCondition(p => p is ICharacter ch && ch.AttackDamage % 2 == 1)),
                    new DestroyTask(EntityType.STACK))
            });

            // WC_024 Man-at-Arms — 2-mana 2/3 Warrior: Battlecry: If you have a weapon equipped, gain +1/+1.
            Add(63373, "WC_024", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Conditional(new SelfCondition(p => p.Controller.Hero.Weapon != null),
                    new AddEnchantmentTask("WC_024e", EntityType.SOURCE))
            });
            Add(63377, "WC_024e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // WC_026 Kresh, Lord of Turtling — 6-mana 3/9 Warrior with Frenzy and Deathrattle:
            // Frenzy: Gain 8 Armor. Deathrattle: Equip a 2/5 Turtle Spike.
            Add(63375, "WC_026", card => card.Power = new Power
            {
                Trigger = Frenzy(new ArmorTask(8)),
                DeathrattleTask = new WeaponTask("WC_026t")
            });
            Add(63376, "WC_026t"); // Turtle Spike 2/5 weapon, printed

            // WC_032 Seedcloud Buckler — 3-mana 2/3 Paladin weapon:
            // Deathrattle: Give your minions Divine Shield.
            Add(63099, "WC_032", card => card.Power = new Power
            {
                DeathrattleTask = new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.MINIONS)
            });

            // WC_041 Shattering Blast — 3-mana Mage Frost spell: Destroy all Frozen minions.
            Add(63515, "WC_041", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new IncludeTask(EntityType.ALLMINIONS),
                    new FilterStackTask(SelfCondition.IsFrozen),
                    new DestroyTask(EntityType.STACK))
            });

            // ============================================================ SECOND WAVE

            // BAR_040 South Coast Chieftain — 2-mana 3/2 Murloc Shaman:
            // Battlecry: If you control another Murloc, deal 2 damage (to any character).
            // Like Fogsail Freebooter, the arrow only appears while the condition holds; without another Murloc the
            // minion is played untargeted and no damage is dealt.
            Add(62515, "BAR_040", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.TargetingAvailabilityPredicate = (c, _) => HasAnotherMurloc(c);
                card.SourceTargetingPredicate = (source, _) => HasAnotherMurloc(source);
                card.PoweredUpWhen(HasAnotherMurloc);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t != null && HasAnotherMurloc((IPlayable)s))
                        new DamageTask(2, EntityType.TARGET).Process(g, c, s, t, stack);
                }) };
            });

            // BAR_064 Talented Arcanist — 2-mana 1/3: Battlecry: Your next spell this turn has Spell Damage +2.
            // Official BAR_064e Touch of Arcane ("You have Spell Damage +2 for your next spell this turn.") is
            // attached to the controller as an aura; the first friendly spell cast consumes it AFTER that spell has
            // resolved, so the spell itself gets the +2 and later spells do not. TAG_ONE_TURN_EFFECT removes it at
            // the end of the turn if no spell was cast. An opponent's spell never validates the friendly listener.
            Add(62485, "BAR_064", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("BAR_064e", EntityType.CONTROLLER)
            });
            Add(63707, "BAR_064e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)),
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });

            // BAR_033 Prospector's Caravan — 2-mana 1/3 Hunter: At the start of your turn, give all minions in your
            // hand +1/+1. Prospector's Findings is only attached to minions; spells and weapons in hand are untouched.
            Add(62813, "BAR_033", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var minion in c.HandZone.OfType<Minion>().ToArray())
                            Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_033e"), (IPlayable)s, minion);
                    })
                }
            });
            Add(65147, "BAR_033e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // BAR_035 Kolkar Pack Runner — 2-mana 2/3 Hunter: After you cast a spell, summon a 1/1 Hyena with Rush.
            // BAR_035t Swift Hyena is the official token already registered by the CORE Hunter/Rogue module.
            Add(63007, "BAR_035", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new SummonTask("BAR_035t", SummonSide.RIGHT)
                }
            });

            // BAR_043 Tinyfin's Caravan — 2-mana 1/3 Shaman: At the start of your turn, draw a Murloc.
            // Draws a random Murloc from the deck (the normal draw pipeline); if the deck holds no Murloc, nothing is drawn.
            Add(63071, "BAR_043", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.MURLOC))
                }
            });

            // BAR_064 done above.

            // BAR_317 Field Contact — 3-mana 3/2 Rogue: After you play a Battlecry or Combo card, draw a card.
            Add(62888, "BAR_317", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card[GameTag.BATTLECRY] != 0 || p.Card[GameTag.COMBO] != 0),
                    SingleTask = new DrawTask(1)
                }
            });

            // BAR_542 Refreshing Spring Water — 5-mana Mage spell:
            // Draw 2 cards. Refresh 2 Mana Crystals for each spell drawn.
            Add(63057, "BAR_542", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int refresh = 0;
                    for (int i = 0; i < 2; i++)
                    {
                        var drawn = Generic.Draw(c);
                        if (drawn == null && g.State != State.RUNNING) break;
                        if (drawn is Spell) refresh += 2;
                    }
                    if (refresh > 0)
                        new EffectContext(g, c.Id, s.Id, t?.Id, stack: stack).RefreshMana(refresh);
                })
            });

            // BAR_546 Wildfire — 1-mana Mage Fire spell: Your Hero Power deals 1 more damage this game.
            // The official BAR_546e Flame On! enchant sits on the hero and adds +1 HEROPOWER_DAMAGE; later casts stack.
            Add(63062, "BAR_546", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("BAR_546e", EntityType.HERO)
            });
            Add(63063, "BAR_546e", card => card.Power = new Power
            {
                Enchant = new Enchant(GameTag.HEROPOWER_DAMAGE, EffectOperator.ADD, 1)
            });

            // BAR_547 Mordresh Fire Eye — 8-mana Mage Legendary:
            // Battlecry: If you've dealt 10 damage with your Hero Power this game, deal 10 damage to all enemies.
            // NumHeroPowerDamageThisGame is the engine's accumulator of resolved Hero Power damage (both heroes).
            Add(63064, "BAR_547", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller.NumHeroPowerDamageThisGame >= 10),
                    new DamageTask(10, EntityType.ENEMIES))
            });

            // BAR_549 Mark of the Spikeshell — 2-mana Druid Nature spell:
            // Give a minion +2/+2. If it has Taunt, add a copy of it to your hand.
            Add(63114, "BAR_549", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion minion) return;
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_549e"), (IPlayable)s, minion);
                        if (minion.HasTaunt)
                        {
                            // "add a copy of it to your hand": a hand copy of a battlefield minion keeps its buffs
                            // and keywords (including the Everbark just applied), unlike a bounce which strips them.
                            // Capture the live board state as a private payload and release it into the hand.
                            var stored = PayloadRules.Store((IPlayable)s, 1, minion, PayloadPolicy.Copy);
                            Generic.Copy(c, (IPlayable)s, stored, Zone.HAND, preserveCapturedState: true);
                            PayloadRules.Clear((IPlayable)s, PayloadPolicy.Copy);
                        }
                    })
                };
            });
            Add(63115, "BAR_549e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // BAR_551 Barak Kodobane — 5-mana 3/5 Hunter Legendary:
            // Battlecry: Draw a 1, 2, and 3-Cost spell. The shared one-from-each-category draw picks independently
            // from the actual deck: a missing cost is skipped and nothing else is drawn for that slot.
            Add(63461, "BAR_551", card => card.Power = new Power
            {
                PowerTask = ComplexTask.DrawOneFromEachCategory(
                    new SelfCondition(p => p is Spell && p.Cost == 1),
                    new SelfCondition(p => p is Spell && p.Cost == 2),
                    new SelfCondition(p => p is Spell && p.Cost == 3))
            });

            // BAR_735 Xyrella — 4-mana 4/4 Priest Legendary:
            // Battlecry: If you've restored Health this turn, deal that much damage to all enemy minions.
            Add(63188, "BAR_735", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int restored = HealingRules.RestoredHealthAmountThisTurn(c);
                    if (restored > 0)
                        new DamageTask(restored, EntityType.OP_MINIONS).Process(g, c, s, t, stack);
                })
            });

            // BAR_841 Bulk Up — 2-mana Warrior spell:
            // Give a random Taunt minion in your hand +1/+1 and copy it.
            Add(63130, "BAR_841", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var candidates = c.HandZone.OfType<Minion>().Where(m => m.HasTaunt).ToArray();
                    if (candidates.Length == 0) return;
                    var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                    if (candidates.Length > 1) g.OnRandomHappened(true);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_841e"), (IPlayable)s, pick);
                    new CopyTask(EntityType.TARGET, Zone.HAND).Process(g, c, s, pick, stack);
                })
            });
            Add(63131, "BAR_841e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // BAR_845 Rancor — 4-mana Warrior spell: Deal $2 damage to all minions. Gain 2 Armor for each destroyed.
            // Damage resolves through the ordinary spell-damage-aware AoE wave; minions flagged dead by that wave
            // (including 0-Health and pending-death bodies) pay 2 Armor each before the deaths are processed.
            Add(63119, "BAR_845", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var victims = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                        .Where(m => !m.IsDead && !m.Untouchable).ToArray();
                    new DamageTask(2, EntityType.ALLMINIONS, spellDmg: true).Process(g, c, s, t, stack);
                    int destroyed = victims.Count(m => m.IsDead || m.ToBeDestroyed || m.Zone != m.Controller.BoardZone);
                    if (destroyed > 0)
                        c.Hero.GainArmor((IPlayable)s, 2 * destroyed);
                })
            });

            // BAR_847 Rokara — 3-mana 2/3 Warrior Legendary with Rush (printed):
            // After a friendly minion attacks and survives, give it +1/+1.
            // The AFTER_ATTACK sender is the attacking minion; a lethal defender marks the attacker dead before death
            // processing, so the survival test excludes it. Hero attacks never match TriggerSource.MINIONS.
            Add(63125, "BAR_847", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && m.Zone == m.Controller.BoardZone
                        && !m.IsDead && m.Health > 0 && !m.ToBeDestroyed),
                    SingleTask = new AddEnchantmentTask("BAR_847e", EntityType.TARGET)
                }
            });
            Add(63132, "BAR_847e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // BAR_876 Northwatch Commander — 3-mana 3/4 Paladin:
            // Battlecry: If you control a Secret, draw a minion.
            Add(62927, "BAR_876", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller.SecretZone.Count > 0),
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsMinion))
            });

            // BAR_913 Altar of Fire — 1-mana Warlock Fire spell: Destroy the top 3 cards of each deck.
            // Top-card moves to the graveyard are marked as destruction; each side stops when its deck runs out.
            Add(63211, "BAR_913", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new MoveToGraveYard(EntityType.TOPCARDFROMDECK, destroy: true),
                    new MoveToGraveYard(EntityType.TOPCARDFROMDECK, destroy: true),
                    new MoveToGraveYard(EntityType.TOPCARDFROMDECK, destroy: true),
                    new MoveToGraveYard(EntityType.OP_TOPDECK, destroy: true),
                    new MoveToGraveYard(EntityType.OP_TOPDECK, destroy: true),
                    new MoveToGraveYard(EntityType.OP_TOPDECK, destroy: true))
            });

            // BAR_918 Tamsin Roame — 3-mana 1/3 Warlock Legendary:
            // Whenever you cast a Shadow spell that costs (1) or more, add a copy to your hand that costs (0).
            // The trigger's school test is evaluated when the spell is cast; whether it cost (1) or more is read from
            // the committed play's PaidCost (the spell entity's Cost has already been reset to its printed value when
            // it left the hand). A 0-cost copy therefore does not create another copy. The copied card is a fresh
            // hand entity with a permanent SET (0) cost modifier.
            Add(63218, "BAR_918", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Spell spell && spell.Card[GameTag.SPELL_SCHOOL] == 6),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is not Spell cast) return;
                            var history = g.HistoryFacts.Query;
                            var play = history.Plays(history.ThisTurn).LastOrDefault(f => f.EntityId == cast.Id);
                            if (play == null || play.PaidCost < 1) return;
                            var copy = Generic.Copy(c, (IPlayable)s, cast, Zone.HAND);
                            if (copy is Playable playable)
                                CostRules.AddModifier(playable, EffectOperator.SET, 0);
                        })
                    }
                };
            });

            // WC_006 Lady Anacondra — 6-mana 3/7 Druid Legendary: Your Nature spells cost (2) less.
            // A persistent hand aura that only touches spells with the Nature school.
            Add(63332, "WC_006", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 4)
                }
            });

            // WC_040 Taintheart Tormenter — 8-mana 8/8 Demon Hunter with Taunt:
            // Your opponent's spells cost (2) more. A persistent aura on the opponent's hand limited to spells.
            Add(63230, "WC_040", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(2)) { Condition = SelfCondition.IsSpell }
            });

            // ============================================================ THIRD WAVE

            // BAR_032 Piercing Shot — 4-mana Hunter spell: Deal $6 damage to a minion. Excess damage hits the enemy hero.
            // Excess is the damage that reached the minion's Health beyond its current Health; absorbed (Divine Shield /
            // immunity / prevention) damage is not excess, and a surviving target has none.
            Add(62812, "BAR_032", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = ExcessDamage(6, EntityType.OP_HERO) };
            });

            // WC_021 Unstable Shadow Blast — 2-mana Warlock Shadow spell:
            // Deal $6 damage to a minion. Excess damage hits your hero.
            Add(63368, "WC_021", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = ExcessDamage(6, EntityType.HERO) };
            });

            // BAR_307 Void Flayer — 4-mana 3/4 Priest: Battlecry: For each spell in your hand, deal 1 damage to a
            // random enemy minion. One independent random hit per spell currently in hand; each hit picks among
            // all living enemy minions (repeats allowed) and stops early when the enemy board is empty.
            Add(62871, "BAR_307", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int spells = c.HandZone.Count(card => card is Spell);
                    for (int i = 0; i < spells; i++)
                    {
                        var candidates = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                        if (candidates.Length == 0) break;
                        var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                        if (candidates.Length > 1) g.OnRandomHappened(true);
                        new DamageTask(1, EntityType.TARGET).Process(g, c, s, pick, stack);
                    }
                })
            });

            // BAR_312 Soothsayer's Caravan — 2-mana 1/3 Priest:
            // At the start of your turn, copy a spell from your opponent's deck to your hand.
            // A random spell card in the opponent's deck is copied; the original stays in their deck.
            Add(62876, "BAR_312", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var spells = c.Opponent.DeckZone.OfType<Spell>().ToArray();
                        if (spells.Length == 0) return;
                        var pick = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
                        if (spells.Length > 1) g.OnRandomHappened(true);
                        Generic.Copy(c, (IPlayable)s, pick, Zone.HAND);
                    })
                }
            });

            // BAR_902 Cariel Roame — 4-mana 4/3 Paladin Legendary with Rush and Divine Shield (printed):
            // Whenever this attacks, reduce the Cost of Holy spells in your hand by (1).
            Add(62993, "BAR_902", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var spell in c.HandZone.OfType<Spell>().ToArray())
                            if (spell.Card[GameTag.SPELL_SCHOOL] == 5)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_902e"), (IPlayable)s, spell);
                    })
                }
            });
            Add(62996, "BAR_902e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            // BAR_545 Arcane Luminary — 3-mana 4/3 Mage: Cards that didn't start in your deck cost (2) less
            // (but not less than 1). The shared IsNotStartInDeck origin test picks generated/copied hand cards;
            // Cost.Effect(SUB_TO_ONE, 2) floors the reduction at 1 Mana.
            Add(63060, "BAR_545", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Cost.Effect(EffectOperator.SUB_TO_ONE, 2))
                {
                    Condition = SelfCondition.IsNotStartInDeck
                }
            });

            // BAR_537 Razormane Battleguard — 2-mana 2/3 Druid:
            // The first Taunt minion you play each turn costs (2) less. While no Taunt minion has been played this
            // turn, Taunt minions in hand are reduced by 2. Each Battleguard stamps itself (BattleguardTurnTag =
            // turn + 1) when a friendly Taunt minion is played: through its After Play Minion listener for Taunts
            // played while it is on the board, and through its own play-time PowerTask (history lookup) when it
            // arrives after an earlier Taunt this turn. The hand aura only discounts while no friendly Battleguard
            // carries the current turn's stamp, so the discount returns on the next turn.
            Add(63033, "BAR_537", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask(StampBattleguardIfTauntPlayedEarlier),
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Minion m && m.Card.Taunt),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is IPlayable guard) guard[BattleguardTurnTag] = g.Turn + 1;
                        })
                    },
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    {
                        // The first-Taunt condition changes mid-turn and on the turn boundary; a restless aura
                        // re-evaluates it on every AuraUpdate and applies/de-applies the discount as it flips.
                        Restless = true,
                        Condition = new SelfCondition(p => p is Minion m && m.HasTaunt
                            && !p.Controller.BoardZone.AnyInteractable(bg => bg.Card.Id == "BAR_537"
                                && bg[BattleguardTurnTag] == p.Game.Turn + 1))
                    }
                };
            });

            // BAR_748 Varden Dawngrasp — 4-mana 3/3 Mage Legendary:
            // Battlecry: Freeze all enemy minions. If any are already Frozen, deal 4 damage to them instead.
            Add(63261, "BAR_748", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                    foreach (var enemy in enemies)
                    {
                        if (enemy.IsFrozen)
                            new DamageTask(4, EntityType.TARGET).Process(g, c, s, enemy, stack);
                        else
                            new SetGameTagTask(GameTag.FROZEN, 1, EntityType.TARGET).Process(g, c, s, enemy, stack);
                    }
                })
            });

            // BAR_916 Blood Shard Bristleback — 3-mana 3/3 Warlock with Lifesteal (printed):
            // Battlecry: If your deck contains 10 or fewer cards, deal 6 damage to a minion.
            // Like South Coast Chieftain the arrow only appears while the condition holds; the 6 damage is a minion
            // Battlecry (no spell damage) and Lifesteal heals your hero for the damage dealt.
            Add(63216, "BAR_916", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.TargetingAvailabilityPredicate = (c, _) => c.DeckZone.Count <= 10;
                card.SourceTargetingPredicate = (source, _) => source.Controller.DeckZone.Count <= 10;
                card.PoweredUpWhen(DeckHasAtMostTenCards);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion && c.DeckZone.Count <= 10)
                            new DamageTask(6, EntityType.TARGET).Process(g, c, s, t, stack);
                    })
                };
            });

            // BAR_324 Apothecary Helbrim — 4-mana 3/2 Rogue Legendary:
            // Battlecry and Deathrattle: Add a random Poison to your hand.
            // A Poison is an implemented collectible Spell carrying the official Poison spell tag (1623).
            Add(62895, "BAR_324", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => AddRandomPoison(g, c, s)),
                DeathrattleTask = new CustomTask((g, c, s, t, stack) => AddRandomPoison(g, c, s))
            });

            // BAR_322 Swinetusk Shank — 3-mana 2/2 Rogue weapon:
            // After you play a Poison, gain +1 Durability. The official Improvised Edge enchant adds +1 DURABILITY.
            Add(62893, "BAR_322", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card[PoisonSpellTag] != 0),
                    SingleTask = new AddEnchantmentTask("BAR_322e", EntityType.SOURCE)
                }
            });
            Add(62901, "BAR_322e", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1))
            });

            // WC_004 Fangbound Druid — 3-mana 4/3 Druid with Taunt (printed):
            // Deathrattle: Reduce the Cost of a Beast in your hand by (2). Nightmare Trapped is the official -2 cost
            // enchant; one random Beast minion in hand is chosen when several are held.
            Add(63329, "WC_004", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var beasts = c.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.BEAST)).ToArray();
                    if (beasts.Length == 0) return;
                    var pick = beasts.Length == 1 ? beasts[0] : beasts[g.Random.Next(beasts.Length)];
                    if (beasts.Length > 1) g.OnRandomHappened(true);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("WC_004t"), (IPlayable)s, pick);
                })
            });
            Add(63330, "WC_004t", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });

            // WC_005 Primal Dungeoneer — 3-mana 2/3 Shaman:
            // Battlecry: Draw a spell. If it's a Nature spell, also draw an Elemental.
            Add(63331, "WC_005", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var spells = c.DeckZone.OfType<Spell>().ToArray();
                    if (spells.Length == 0) return;
                    var spell = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
                    if (spells.Length > 1) g.OnRandomHappened(true);
                    Generic.Draw(c, spell);
                    if (spell.Card[GameTag.SPELL_SCHOOL] != 4) return;
                    var elementals = c.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.ELEMENTAL)).ToArray();
                    if (elementals.Length == 0) return;
                    var elemental = elementals.Length == 1 ? elementals[0] : elementals[g.Random.Next(elementals.Length)];
                    if (elementals.Length > 1) g.OnRandomHappened(true);
                    Generic.Draw(c, elemental);
                })
            });

            // WC_013 Devout Dungeoneer — 3-mana 2/3 Priest:
            // Battlecry: Draw a spell. If it's a Holy spell, reduce its Cost by (2).
            Add(63346, "WC_013", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var spells = c.DeckZone.OfType<Spell>().ToArray();
                    if (spells.Length == 0) return;
                    var spell = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
                    if (spells.Length > 1) g.OnRandomHappened(true);
                    Generic.Draw(c, spell);
                    if (spell.Card[GameTag.SPELL_SCHOOL] == 5 && spell.Zone == c.HandZone)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("WC_013e"), (IPlayable)s, spell);
                })
            });
            Add(65611, "WC_013e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });

            // WC_015 Water Moccasin — 3-mana 2/5 Rogue with Stealth (printed):
            // Has Poisonous while you have no other minions. An adaptive switching aura sets POISONOUS only while
            // the Moccasin is the controller's sole interactable minion; it turns on and off as others arrive/leave.
            Add(63357, "WC_015", card => card.Power = new Power
            {
                Aura = new AdaptiveEffect(new SelfCondition(p => p.Controller.BoardZone.CountInteractable() <= 1),
                    GameTag.POISONOUS)
            });

            // ============================================================ RANK (BAR_305/314/319/880/034/536/044/842/914/891)

            // Rank: a Rank 1 spell upgrades in hand to its Rank 2 print at 5 Mana Crystals and to Rank 3 at 10.
            // The upgrade is permanent (an upgraded entity is never downgraded, even if Mana Crystals drop). The
            // hand-entry hook upgrades a card that arrives with enough Mana; the Mana-Crystal hook covers reaching
            // 5/10 while cards are already held. Rank 2/3 printings are official non-collectible tokens.

            // BAR_305 Flurry (Rank 1/2/3) — 0-mana Mage Frost spell: Freeze one/two/three random enemy minions.
            Add(62804, "BAR_305", card => card.Power = new Power { PowerTask = FreezeRandomEnemies(1) });
            Add(62805, "BAR_305t", card => card.Power = new Power { PowerTask = FreezeRandomEnemies(2) });
            Add(62806, "BAR_305t2", card => card.Power = new Power { PowerTask = FreezeRandomEnemies(3) });

            // BAR_314 Condemn (Rank 1/2/3) — 2-mana Priest Holy spell: Deal $1/$2/$3 damage to all enemy minions.
            Add(62878, "BAR_314", card => card.Power = new Power { PowerTask = new DamageTask(1, EntityType.OP_MINIONS, spellDmg: true) });
            Add(62883, "BAR_314t", card => card.Power = new Power { PowerTask = new DamageTask(2, EntityType.OP_MINIONS, spellDmg: true) });
            Add(62884, "BAR_314t2", card => card.Power = new Power { PowerTask = new DamageTask(3, EntityType.OP_MINIONS, spellDmg: true) });

            // BAR_319 Wicked Stab (Rank 1/2/3) — 2-mana Rogue spell: Deal $2/$4/$6 damage (any character).
            void Stab(int dbf, string id, int damage) => Add(dbf, id, card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new DamageTask(damage, EntityType.TARGET, spellDmg: true) };
            });
            Stab(62890, "BAR_319", 2);
            Stab(62897, "BAR_319t", 4);
            Stab(62898, "BAR_319t2", 6);

            // BAR_880 Conviction (Rank 1/2/3) — 1-mana Paladin Holy spell:
            // Give one/two/three random friendly minions +3 Attack (BAR_880e Blessed).
            void Conviction(int dbf, string id, int targets) => Add(dbf, id, card =>
                card.Power = new Power { PowerTask = BuffRandomFriendlyMinions(targets, "BAR_880e") });
            Conviction(62947, "BAR_880", 1);
            Conviction(62948, "BAR_880t", 2);
            Conviction(62949, "BAR_880t2", 3);
            Add(63299, "BAR_880e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) });

            // BAR_034 Tame Beast (Rank 1/2/3) — 2-mana Hunter spell: Summon a 2/2, 4/4 or 6/6 Beast with Rush.
            void TameBeast(int dbf, string id, string token) => Add(dbf, id, card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
                card.Power = new Power { PowerTask = new SummonTask(token) };
            });
            TameBeast(63002, "BAR_034", "BAR_034t3");
            TameBeast(63003, "BAR_034t", "BAR_034t4");
            TameBeast(63004, "BAR_034t2", "BAR_034t5");
            Add(65328, "BAR_034t3"); // Tamed Crab 2/2 Rush, printed
            Add(65329, "BAR_034t4"); // Tamed Scorpid 4/4 Rush, printed
            Add(65330, "BAR_034t5"); // Tamed Thunder Lizard 6/6 Rush, printed

            // BAR_536 Living Seed (Rank 1/2/3) — 2-mana Druid Nature spell:
            // Draw a Beast. Reduce its Cost by (1)/(2)/(3). The reductions are the official Living Seed enchants.
            void LivingSeed(int dbf, string id, string enchant) => Add(dbf, id, card =>
                card.Power = new Power { PowerTask = DrawBeastWithDiscount(enchant) });
            LivingSeed(63030, "BAR_536", "BAR_536e");
            LivingSeed(63031, "BAR_536t", "BAR_536te");
            LivingSeed(63032, "BAR_536t2", "BAR_536t2e");
            Add(63636, "BAR_536e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            Add(63637, "BAR_536te", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            Add(63638, "BAR_536t2e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(3)) });

            // BAR_044 Chain Lightning (Rank 1/2/3) — 2-mana Shaman Nature spell:
            // Deal $2/$3/$4 damage to a minion and a random adjacent one. Spell Damage scales both hits once.
            void ChainLightning(int dbf, string id, int damage) => Add(dbf, id, card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = ChainLightningDamage(damage) };
            });
            ChainLightning(63065, "BAR_044", 2);
            ChainLightning(63066, "BAR_044t", 3);
            ChainLightning(63067, "BAR_044t2", 4);

            // BAR_842 Conditioning (Rank 1/2/3) — 2-mana Warrior spell:
            // Give minions in your hand +1/+1, +2/+2 or +3/+3.
            void Conditioning(int dbf, string id, string enchant) => Add(dbf, id, card =>
                card.Power = new Power { PowerTask = BuffHandMinions(enchant) });
            Conditioning(63128, "BAR_842", "BAR_842e");
            Conditioning(63608, "BAR_842t", "BAR_842e2");
            Conditioning(63609, "BAR_842t2", "BAR_842e3");
            Add(63610, "BAR_842e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            Add(63611, "BAR_842e2", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            Add(63612, "BAR_842e3", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });

            // BAR_914 Imp Swarm (Rank 1/2/3) — 2-mana Warlock Fel spell: Summon one/two/three 3/2 Imps.
            void ImpSwarm(int dbf, string id, int count) => Add(dbf, id, card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
                card.Power = new Power { PowerTask = new SummonTask("BAR_914t3", count) };
            });
            ImpSwarm(63220, "BAR_914", 1);
            ImpSwarm(63221, "BAR_914t", 2);
            ImpSwarm(63222, "BAR_914t2", 3);
            Add(63194, "BAR_914t3"); // Imp Familiar 3/2, printed

            // BAR_891 Fury (Rank 1/2/3) — 1-mana Demon Hunter Fel spell:
            // Give your hero +2/+3/+4 Attack this turn. The Fury enchants are one-turn Attack enchantments.
            void Fury(int dbf, string id, string enchant) => Add(dbf, id, card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask(enchant, EntityType.HERO) });
            Fury(63682, "BAR_891", "BAR_891e");
            Fury(63683, "BAR_891t", "BAR_891e2");
            Fury(63684, "BAR_891t2", "BAR_891e3");
            Add(63685, "BAR_891e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } });
            Add(63686, "BAR_891e2", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true } });
            Add(63687, "BAR_891e3", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4)) { IsOneTurnEffect = true } });

            // ============================================================ WAVE 5 / ROUND 12

            // BAR_316 Oil Rig Ambusher — 4-mana 4/4 Rogue:
            // Battlecry: Deal 2 damage. If this entered your hand this turn, deal 4 instead.
            // Hand entry is recorded in QuickdrawRules.EnteredHandTurn (engine-private, excluded from canonical state)
            // by OnHandEntered using the same opening-hand/mulligan phase rule as Quickdraw.
            Add(62887, "BAR_316", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t == null) return;
                        int damage = QuickdrawRules.EnteredHandOn((IPlayable)s) == g.Turn ? 4 : 2;
                        new DamageTask(damage, EntityType.TARGET).Process(g, c, s, t, stack);
                    })
                };
            });

            // BAR_048 Bru'kan — 4-mana 5/4 Shaman Legendary: Nature Spell Damage +3.
            // A controller aura adds 3 of the private SpellDamageRules.NatureSpellDamageBonus tag to the controller's
            // aura effects; SpellDamageRules.Bonus applies it only to Nature spells (school 4).
            Add(63074, "BAR_048", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(SpellDamageRules.NatureSpellDamageBonus, EffectOperator.ADD, 3))
            });

            // BAR_544 Reckless Apprentice — 4-mana 3/5 Mage:
            // Battlecry: Fire your Hero Power at all enemies. For a single-target damage Hero Power (Fireblast and its
            // upgrades: DamageTask TARGET) every enemy character — the enemy hero and each living enemy minion — is hit
            // through Generic.DamageCharacter with the Hero Power itself as source, so HeroPowerDamage (Wildfire),
            // HERO_POWER_DOUBLE and hero-power damage tracking for Mordresh all apply exactly as on a normal activation.
            Add(63059, "BAR_544", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var power = c.Hero?.HeroPower;
                    if (power?.Power?.PowerTask is not DamageTask shot || shot.Type != EntityType.TARGET || shot.RandAmount != 0)
                        return;
                    var targets = new List<ICharacter> { c.Opponent.Hero };
                    targets.AddRange(c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead));
                    foreach (var victim in targets)
                    {
                        if (victim == null || victim.IsDead) continue;
                        Generic.DamageCharacter(power, victim, shot.Amount, false, null);
                    }
                })
            });

            // WC_034 Party Up! — 7-mana Paladin spell: Summon five 2/2 Adventurers with random bonus effects.
            // There are eight official 2/2 Adventurer tokens, each with one printed bonus keyword; every summon rolls
            // independently among the eight and stops when the board is full.
            Add(63102, "WC_034", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 5; i++)
                    {
                        if (c.BoardZone.IsFull) break;
                        var pick = AdventurerTokens[g.Random.Next(AdventurerTokens.Length)];
                        g.OnRandomHappened(true);
                        new SummonTask(pick).Process(g, c, s, t, stack);
                    }
                })
            });
            Add(63103, "WC_034t");  // Deadly Adventurer 2/2 Poisonous
            Add(63104, "WC_034t2"); // Burly Adventurer 2/2 Taunt
            Add(63105, "WC_034t3"); // Devout Adventurer 2/2 Divine Shield
            Add(63106, "WC_034t4"); // Relentless Adventurer 2/2 Windfury
            Add(63107, "WC_034t5"); // Arcane Adventurer 2/2 Spell Damage +1
            Add(63108, "WC_034t6"); // Sneaky Adventurer 2/2 Stealth
            Add(63109, "WC_034t7"); // Vital Adventurer 2/2 Lifesteal
            Add(63110, "WC_034t8"); // Swift Adventurer 2/2 Rush

            // BAR_875 Sword of the Fallen — 2-mana 1/2 Paladin weapon:
            // After your hero attacks, cast a Secret from your deck. A random Secret in the deck that is not already
            // active is placed into the Secret zone; the same helper the engine uses for "cast a Secret from your deck"
            // (DRG_252) applies, so duplicate active Secrets are skipped and an exhausted Secret still triggers.
            Add(62926, "BAR_875", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                    SingleTask = new CustomTask(CastSecretFromDeckForSword)
                }
            });

            // BAR_848 Lilypad Lurker — 5-mana 5/6 Shaman Epic:
            // Battlecry: If you played an Elemental last turn, transform an enemy minion into a 0/1 Frog with Taunt.
            // The shared ElementalPlayedLastTurn condition gates the target arrow; the target is transformed into the
            // official hexfrog token (0/1 with printed Taunt) with native keywords and enchantments cleared.
            Add(63279, "BAR_848", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.TargetingAvailabilityPredicate = (c, _) => PlayedElementalLastTurn(c.Hero);
                card.SourceTargetingPredicate = (source, _) => PlayedElementalLastTurn(source);
                card.PoweredUpWhen(PlayedElementalLastTurn);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion && PlayedElementalLastTurn((IPlayable)s))
                            new TransformTask("hexfrog", EntityType.TARGET, clearNativeKeywords: true).Process(g, c, s, t, stack);
                    })
                };
            });

            // BAR_077 Kargal Battlescar — 7-mana 5/5 Neutral Legendary:
            // Battlecry: Summon a 5/5 Lookout for each Watch Post you've summoned this game. The history ledger counts
            // every friendly summon event whose definition is one of the three Barrens Watch Posts (Far / Crossroads /
            // Mor'shan); re-summoned copies count again and enemy Watch Posts do not count. Lookout is the official
            // BAR_077t 5/5 token.
            Add(62586, "BAR_077", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(SummonLookoutsForWatchPosts) };
            });
            Add(63534, "BAR_077t"); // Lookout 5/5

            // BAR_030 Pack Kodo — 3-mana 3/3 Hunter:
            // Battlecry: Discover a Beast, Secret, or weapon. The three Discover offers are one random legal Beast
            // minion, one random legal Secret and one random legal weapon (Hunter + neutral cards, implemented and in
            // the match pool). The pick is a normal Discover choice delivered to hand.
            Add(62750, "BAR_030", card => card.Power = new Power
            {
                PowerTask = new CustomTask(DiscoverBeastSecretOrWeapon)
            });

            // ============================================================ WAVE 6 / ROUND 14

            // WC_022 Final Gasp — 1-mana Warlock Shadow spell:
            // Deal $1 damage to a minion. If it dies, summon a 2/2 Adventurer with a random bonus effect.
            // Spell Damage scales the $1; a target that survives (including one whose Divine Shield absorbed the hit)
            // summons nothing. The Adventurer is one of the eight official WC_034t..t8 tokens.
            Add(63369, "WC_022", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion target) return;
                        new DamageTask(1, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        if (target.IsDead || target.ToBeDestroyed || target.Zone != target.Controller.BoardZone)
                            SummonRandomAdventurer(g, c, s, t, stack);
                    })
                };
            });

            // WC_027 Devouring Ectoplasm — 3-mana 3/2 Neutral minion:
            // Deathrattle: Summon a 2/2 Adventurer with a random bonus effect.
            Add(63400, "WC_027", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) => SummonRandomAdventurer(g, c, s, t, stack))
            });

            // WC_028 Meeting Stone — 1-mana 0/2 Neutral minion:
            // At the end of your turn, add a 2/2 Adventurer with a random bonus effect to your hand.
            // TURN_END fires at the owner's own end of turn; AddHandPhase burns the card when the hand is full.
            Add(63396, "WC_028", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var token = AdventurerTokens[g.Random.Next(AdventurerTokens.Length)];
                        g.OnRandomHappened(true);
                        var entity = Entity.FromCard(c, Cards.FromId(token), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.AddHandPhase(c, entity);
                    })
                }
            });

            // WC_805 Frostweave Dungeoneer — 3-mana 2/3 Mage:
            // Battlecry: Draw a spell. If it's a Frost spell, summon two 1/1 Elementals that Freeze.
            // The 1/1 Elementals are the official BAR_888t Frosted Elemental (printed FREEZE, so they Freeze characters
            // they damage in combat).
            Add(63058, "WC_805", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var spells = c.DeckZone.OfType<Spell>().ToArray();
                    if (spells.Length == 0) return;
                    var spell = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
                    if (spells.Length > 1) g.OnRandomHappened(true);
                    Generic.Draw(c, spell);
                    if (spell.Card[GameTag.SPELL_SCHOOL] != 3) return;
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                        new SummonTask("BAR_888t").Process(g, c, s, t, stack);
                })
            });

            // BAR_888 Rimetongue — 3-mana 3/4 Mage:
            // After you cast a Frost spell, summon a 1/1 Elemental that Freezes (official BAR_888t Frosted Elemental).
            Add(63112, "BAR_888", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Spell spell && spell.Card[GameTag.SPELL_SCHOOL] == 3),
                    SingleTask = new SummonTask("BAR_888t")
                }
            });
            Add(63631, "BAR_888t"); // Frosted Elemental 1/1 with printed FREEZE

            // BAR_539 Celestial Alignment — 8-mana Druid Arcane spell:
            // Set your Mana Crystals to 0. Set the Cost of cards in your hand and deck to (1).
            // Mana Crystals are removed through the shared ChangeManaCrystal path (facts and Rank hooks fire; nothing
            // downgrades); spent/temporary Mana is cleared with them. Every card currently in hand and deck receives
            // the official BAR_539e "Vortexed" enchant (Costs (1)), which travels with a deck card when it is drawn.
            Add(63040, "BAR_539", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var hand = c.HandZone.ToArray();
                    var deck = c.DeckZone.ToArray();
                    int crystals = c.BaseMana;
                    if (crystals > 0) Generic.ChangeManaCrystal(c, -crystals, true);
                    c.UsedMana = 0;
                    c.TemporaryMana = 0;
                    var vortexed = Cards.FromId("BAR_539e");
                    foreach (var card in hand)
                        if (card.Zone == c.HandZone)
                            Generic.AddEnchantmentBlock(g, vortexed, (IPlayable)s, card);
                    foreach (var card in deck)
                        if (card.Zone == c.DeckZone)
                            Generic.AddEnchantmentBlock(g, vortexed, (IPlayable)s, card);
                })
            });
            Add(63041, "BAR_539e", card => card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) });

            // BAR_911 Soul Rend — 4-mana Warlock Shadow spell:
            // Deal $5 damage to all minions. Destroy a card in your deck for each killed.
            // Spell Damage is snapshotted once for the AoE. A minion counts as killed when the wave left it dead or
            // pending destruction (Divine Shield absorption and surviving bodies do not count). Each killed minion
            // destroys one random card from the caster's deck (moved to the graveyard with destroy semantics), stopping
            // when the deck runs out.
            Add(63192, "BAR_911", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var victims = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                        .Where(m => !m.IsDead && !m.Untouchable).ToArray();
                    int damage = SpellDamageRules.Amount((IPlayable)s, 5);
                    if (damage > 0)
                        new DamageTask(damage, EntityType.ALLMINIONS).Process(g, c, s, t, stack);
                    int killed = victims.Count(m => m.IsDead || m.ToBeDestroyed || m.Zone != m.Controller.BoardZone);
                    for (int i = 0; i < killed && c.DeckZone.Count > 0; i++)
                    {
                        var cards = c.DeckZone.ToArray();
                        var pick = cards.Length == 1 ? cards[0] : cards[g.Random.Next(cards.Length)];
                        if (cards.Length > 1) g.OnRandomHappened(true);
                        new MoveToGraveYard(EntityType.TARGET, destroy: true).Process(g, c, s, pick, stack);
                    }
                })
            });

            // WC_803 Cleric of An'she — 1-mana 1/2 Priest:
            // Battlecry: If you've restored Health this turn, Discover a spell from your deck.
            // HealingRules.RestoredHealthAmountThisTurn reads the recorded restoration total for the current turn;
            // DiscoverType.OWN_SPELL offers three distinct spells from the controller's deck and adds the pick to hand.
            Add(63464, "WC_803", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (HealingRules.RestoredHealthAmountThisTurn(c) <= 0) return;
                    new DiscoverTask(DiscoverType.OWN_SPELL).Process(g, c, s, t, stack);
                })
            });

            // ============================================================ WAVE 7 / ROUND 16

            // BAR_430 Horde Operative — 3-mana 3/4 Neutral:
            // Battlecry: Copy your opponent's Secrets and put them into play. Each active opponent Secret becomes a
            // fresh Spell entity controlled by you, placed into your Secret zone through the shared PlaceSecret path
            // (trigger activated, exhausted for this turn). Secrets already active for you are not duplicated, and an
            // opponent's Secret is a copy — their original stays in play.
            Add(63726, "BAR_430", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var secret in c.Opponent.SecretZone.ToArray())
                    {
                        if (c.SecretZone.IsFull) break;
                        if (c.SecretZone.HasSameCard(secret.Card)) continue;
                        var copy = (Spell)Entity.FromCard(c, secret.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        ComplexTask.PlaceSecret(copy);
                    }
                })
            });

            // WC_023 Stealer of Souls — 4-mana 2/6 Warlock:
            // The first card you draw each turn costs Health instead of Mana. Its DRAW listener fires for friendly
            // draws with the drawn card as target after CompleteDraw has incremented NumCardsDrawnThisTurn and placed
            // the card in hand. Only a successful first draw of the turn gets CostRules.AddPaymentOverride(Health);
            // later draws that turn, burned cards, draws without a live Stealer (its trigger is removed with it or by
            // Silence) and the opponent's draws are unaffected.
            Add(63370, "WC_023", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Playable drawn || drawn.Zone != c.HandZone) return;
                        if (c.NumCardsDrawnThisTurn != 1) return;
                        CostRules.AddPaymentOverride(drawn, SabberStoneCore.Model.Costs.CostPaymentKind.Health);
                    })
                }
            });

            // ============================================================ WAVE 8 / ROUND 18

            // BAR_812 Oasis Ally — 3-mana Mage Secret: When a friendly minion is attacked, summon a 3/6 Water Elemental.
            // Same pattern as Pack Tactics: the ATTACK listener fires for an enemy attacker (TriggerSource.ENEMY), and
            // the owner condition requires an on-board friendly minion as defender plus room for the 3/6 CS2_033.
            Add(63553, "BAR_812", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(p => !p.Controller.BoardZone.IsFull
                        && p.Game.CurrentEventData?.EventTarget is Minion defender
                        && defender.Controller == p.Controller && defender.Zone == p.Controller.BoardZone),
                    SingleTask = ComplexTask.Secret(new SummonTask("CS2_033"))
                }
            });

            // WC_033 Judgment of Justice — 1-mana Paladin Secret:
            // When an enemy minion attacks, set its Attack and Health to 1. FastExecution resolves the Secret before
            // combat damage: the attacking enemy minion is reset to 1/1 (damage cleared, official WC_033e "Judged"
            // enchant sets Attack and maximum Health to 1), so it deals only 1 damage and retaliates with 1 Health.
            Add(62921, "WC_033", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    FastExecution = true,
                    OwnerCondition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is Minion attacker
                        && attacker.Controller == p.Controller.Opponent && attacker.Zone == attacker.Controller.BoardZone),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.CurrentEventData?.EventSource is not Minion attacker || attacker.Controller != c.Opponent) return;
                        if (attacker.IsDead || attacker.Zone != attacker.Controller.BoardZone) return;
                        attacker.Damage = 0;
                        Generic.AddEnchantmentBlock(g, Cards.FromId("WC_033e"), (IPlayable)s, attacker);
                    }))
                }
            });
            Add(63326, "WC_033e", card => card.Power = new Power { Enchant = new Enchant(Effects.SetAttackHealth(1)) });

            // BAR_550 Galloping Savior — 1-mana Paladin Secret:
            // After your opponent plays three cards in a turn, summon a 3/4 Steed with Taunt (official BAR_550t).
            // The AFTER_PLAY_CARD listener fires for the opponent's plays; NumCardsPlayedThisTurn is reset for both
            // players each turn, so reaching exactly 3 identifies the third card of the opponent's turn. The Secret is
            // revealed manually (REVEALED + move to graveyard, as ComplexTask.Secret does) only when it can summon.
            Add(63323, "BAR_550", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(p => !p.Controller.BoardZone.IsFull),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.Opponent.NumCardsPlayedThisTurn != 3 || c.BoardZone.IsFull) return;
                        new SetGameTagTask(GameTag.REVEALED, 1, EntityType.SOURCE).Process(g, c, s, t, stack);
                        new SummonTask("BAR_550t").Process(g, c, s, t, stack);
                        new MoveToGraveYard(EntityType.SOURCE).Process(g, c, s, t, stack);
                    })
                }
            });
            Add(63324, "BAR_550t"); // Holy Steed 3/4 with printed Taunt

            // BAR_540 Plaguemaw the Rotting — 4-mana 3/4 Druid Legendary:
            // After a friendly minion with Taunt dies, summon a new copy of it without Taunt. The DEATH listener uses
            // the same friendly-minion sender as Redemption; the dying minion is the target. A new copy is summoned
            // from the official card definition (a fresh base-stat body), then its effective Taunt is cleared so printed
            // Taunt and Taunt granted by an enchant/override no longer apply. Silenced or non-Taunt deaths do nothing.
            Add(63042, "BAR_540", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is not Minion dead || dead.IsSilenced || !dead.HasTaunt) return;
                        if (c.BoardZone.IsFull) return;
                        var before = new HashSet<int>(c.BoardZone.Interactable.Select(m => m.Id));
                        new CopyTask(EntityType.TARGET, Zone.PLAY).Process(g, c, s, t, stack);
                        foreach (var copy in c.BoardZone.Interactable)
                            if (!before.Contains(copy.Id))
                                copy.HasTaunt = false;
                    })
                }
            });

            // ============================================================ WAVE 9 / ROUND 19

            // BAR_038 Tavish Stormpike — 3-mana 2/5 Hunter Legendary:
            // After a friendly Beast attacks, summon a Beast from your deck that costs (1) less.
            // The AFTER_ATTACK listener sees friendly minion attackers; the Beast attacker's current Cost is the
            // reference, so a Beast costing exactly (attacker Cost - 1) is pulled from the deck (random among several
            // eligible Beasts) and summoned by the shared SummonFromDeck helper (it leaves the deck; no Battlecry).
            Add(63010, "BAR_038", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && m.Card.IsRace(Race.BEAST)),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.CurrentEventData?.EventSource is not Minion attacker) return;
                        if (attacker.Controller != c || !attacker.Card.IsRace(Race.BEAST)) return;
                        int wanted = attacker.Cost - 1;
                        if (wanted < 0) return;
                        SabberStoneCore.CardSets.Client.Adventures.SharedAdventure.AdventureEffects.SummonFromDeck(
                            g, c, s, p => p is Minion m && m.Card.IsRace(Race.BEAST) && m.Cost == wanted);
                    })
                }
            });

            // WC_020 Perpetual Flame — 2-mana Shaman Nature spell:
            // Deal $3 damage to a random enemy minion. If it dies, recast this. Overload: (1).
            // Spell Damage is snapshotted once for the casts; each cast hits one random living enemy minion. A cast
            // that kills its target (dead, pending destruction, or already left the board) recasts: another random
            // living enemy minion is chosen and damaged, and the recast adds its own Overload (1) through the shared
            // OverloadBlock path. The loop ends when a target survives, the enemy board is empty, or damage is 0.
            // The initial Overload is charged by the normal play/cast pipeline from the printed OVERLOAD tag.
            Add(63098, "WC_020", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int damage = SpellDamageRules.Amount((IPlayable)s, 3);
                    while (true)
                    {
                        var targets = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                        if (targets.Length == 0 || damage <= 0) break;
                        var pick = targets.Length == 1 ? targets[0] : targets[g.Random.Next(targets.Length)];
                        if (targets.Length > 1) g.OnRandomHappened(true);
                        new DamageTask(damage, EntityType.TARGET).Process(g, c, s, pick, stack);
                        if (!(pick.IsDead || pick.ToBeDestroyed || pick.Zone != pick.Controller.BoardZone)) break;
                        // Nothing left to recast onto: the spell ends (a fizzled recast is not charged here).
                        if (!c.Opponent.BoardZone.AnyInteractable(m => !m.IsDead)) break;
                        // The target died: recast this, which is another cast for Overload purposes.
                        Generic.OverloadBlock(c, (IPlayable)s, g.History);
                    }
                })
            });

            // BAR_037 Warsong Wrangler — 4-mana 3/4 Hunter Epic:
            // Battlecry: Discover a Beast from your deck. Give all copies of it +2/+1 (wherever they are).
            // Up to three distinct Beast cards in the controller's deck are offered (shuffled when more than three);
            // the chosen card is added to hand as a normal Discover pick, then every copy of that card in the
            // controller's hand, deck and battlefield (including the freshly added copy) receives the official
            // BAR_037e "Centaur Call" +2/+1 enchant.
            Add(63088, "BAR_037", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var beasts = c.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.BEAST))
                        .GroupBy(m => m.Card.Identity).Select(group => group.First().Card).ToList();
                    if (beasts.Count == 0) return;
                    if (beasts.Count > 3)
                    {
                        g.OnRandomHappened(true);
                        for (int i = beasts.Count - 1; i > 0; i--)
                        {
                            int j = g.Random.Next(i + 1);
                            (beasts[i], beasts[j]) = (beasts[j], beasts[i]);
                        }
                    }
                    var offers = beasts.Take(3).ToArray();
                    Generic.CreateChoiceCards.Invoke(c, (IPlayable)s, null, ChoiceType.GENERAL, ChoiceAction.HAND,
                        offers, new WarsongWranglerBuffAllCopiesTask());
                })
            });
            Add(63460, "BAR_037e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) });
        }

        /// <summary>BAR_037: after the Discover pick (now the target, a fresh hand copy), give every copy of that card
        /// in the controller's hand, deck and battlefield +2/+1 through the official BAR_037e enchant.</summary>
        private sealed class WarsongWranglerBuffAllCopiesTask : SimpleTask
        {
            public override TaskState Process(in Game g, in Controller c, in IEntity source, in IPlayable target, in TaskStack stack)
            {
                if (target == null) return TaskState.COMPLETE;
                Card chosenCard = target.Card;
                var enchant = Cards.FromId("BAR_037e");
                var creator = source as IPlayable ?? target;
                var copies = new List<IPlayable>();
                copies.AddRange(c.BoardZone.Interactable.Where(m => m.Card.IsSameCardAs(chosenCard)));
                copies.AddRange(c.HandZone.Where(m => m.Card.IsSameCardAs(chosenCard)));
                copies.AddRange(c.DeckZone.Where(m => m.Card.IsSameCardAs(chosenCard)));
                foreach (var copy in copies)
                    Generic.AddEnchantmentBlock(g, enchant, creator, copy);
                return TaskState.COMPLETE;
            }
        }

        private const GameTag PoisonSpellTag = (GameTag)1623;
        private static readonly string[] AdventurerTokens =
            { "WC_034t", "WC_034t2", "WC_034t3", "WC_034t4", "WC_034t5", "WC_034t6", "WC_034t7", "WC_034t8" };

        private static void SummonRandomAdventurer(Game g, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var token = AdventurerTokens[g.Random.Next(AdventurerTokens.Length)];
            g.OnRandomHappened(true);
            new SummonTask(token).Process(g, c, source, target, stack);
        }

        private static void AddRandomPoison(Game g, Controller c, IEntity source)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, source, c);
            var poisons = pool.All.Where(card => card.Type == CardType.SPELL && card[PoisonSpellTag] > 0).ToArray();
            if (poisons.Length == 0) return;
            var chosen = poisons.Length == 1 ? poisons[0] : poisons[g.Random.Next(poisons.Length)];
            if (poisons.Length > 1) g.OnRandomHappened(true);
            var playable = Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(c, playable);
        }

        private const GameTag BattleguardTurnTag = (GameTag)31510;

        // BAR_537: a Razormane Battleguard that enters after a friendly Taunt minion was already played this turn
        // must not grant the discount again. Its own play fact is already in the ledger when PowerTask runs, so the
        // lookup skips the Battleguard itself and looks for an earlier friendly Taunt minion play this turn.
        private static void StampBattleguardIfTauntPlayedEarlier(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not IPlayable guard) return;
            var history = g.HistoryFacts.Query;
            foreach (var play in history.Plays(history.ThisTurn))
            {
                if (play.ControllerId != c.Id || play.CardType != CardType.MINION || play.EntityId == guard.Id) continue;
                if (g.IdEntityDic.TryGetValue(play.EntityId, out IPlayable played) && played is Minion m && m.Card.Taunt)
                {
                    guard[BattleguardTurnTag] = g.Turn + 1;
                    return;
                }
            }
        }

        /// <summary>
        /// Spell damage with excess: deal <paramref name="amount"/> ($-scaled) to the target minion, then send only
        /// the damage that actually reached its Health beyond its current Health to <paramref name="destination"/>.
        /// Absorbed or prevented damage is not excess, and a surviving minion has none.
        /// </summary>
        private static CustomTask ExcessDamage(int amount, EntityType destination) =>
            new CustomTask((g, c, s, t, stack) =>
            {
                if (t is not Minion minion) return;
                int before = minion.Health;
                new DamageTask(amount, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                int lost = before - minion.Health;
                int excess = Math.Max(0, lost - before);
                if (excess > 0)
                    new DamageTask(excess, destination).Process(g, c, s, t, stack);
            });

        private static bool HasAnotherMurloc(Controller c) =>
            c.BoardZone.AnyInteractable(m => m.Card.IsRace(Race.MURLOC));

        private static bool HasAnotherMurloc(IPlayable source) =>
            source.Controller.BoardZone.AnyInteractable(m => m.Id != source.Id && m.Card.IsRace(Race.MURLOC));

        private static bool DeckHasAtMostTenCards(IPlayable source) => source.Controller.DeckZone.Count <= 10;


        // ================================================================ RANK RULE

        // Rank 1 -> Rank 2 at 5 Mana Crystals; Rank 2 -> Rank 3 at 10 Mana Crystals. Absent = final rank.
        private static readonly Dictionary<string, (int Mana, string Next)> RankUpgrades =
            new Dictionary<string, (int Mana, string Next)>(StringComparer.Ordinal)
            {
                { "BAR_305", (5, "BAR_305t") }, { "BAR_305t", (10, "BAR_305t2") },
                { "BAR_314", (5, "BAR_314t") }, { "BAR_314t", (10, "BAR_314t2") },
                { "BAR_319", (5, "BAR_319t") }, { "BAR_319t", (10, "BAR_319t2") },
                { "BAR_880", (5, "BAR_880t") }, { "BAR_880t", (10, "BAR_880t2") },
                { "BAR_034", (5, "BAR_034t") }, { "BAR_034t", (10, "BAR_034t2") },
                { "BAR_536", (5, "BAR_536t") }, { "BAR_536t", (10, "BAR_536t2") },
                { "BAR_044", (5, "BAR_044t") }, { "BAR_044t", (10, "BAR_044t2") },
                { "BAR_842", (5, "BAR_842t") }, { "BAR_842t", (10, "BAR_842t2") },
                { "BAR_914", (5, "BAR_914t") }, { "BAR_914t", (10, "BAR_914t2") },
                { "BAR_891", (5, "BAR_891t") }, { "BAR_891t", (10, "BAR_891t2") },
                // ONY_016 Wings of Hate (Alterac batch 4) shares the same Rank rule and Barrens' hand/Mana hooks.
                { "ONY_016", (5, "ONY_016t") }, { "ONY_016t", (10, "ONY_016t2") }
            };

        /// <summary>WildEffectHooks.HandEntered: a card arrived in its controller's hand (draw, generate, Discover,
        /// bounce, opening hand). Rank cards upgrade immediately when the controller already has 5/10 Mana Crystals.
        /// BAR_316 records the turn it entered hand for its "if this entered your hand this turn" Battlecry.</summary>
        internal static void OnHandEntered(IPlayable playable)
        {
            if (playable == null || playable.Game == null) return;
            if (playable.Card?.Id == "BAR_316")
            {
                Step step = playable.Game.Step;
                if (step == Step.BEGIN_MULLIGAN || step >= Step.MAIN_READY)
                    playable.NativeTags[QuickdrawRules.EnteredHandTurn] = playable.Game.Turn;
                else
                    playable.NativeTags.Remove(QuickdrawRules.EnteredHandTurn);
            }
            UpgradeRank(playable);
        }

        /// <summary>WildEffectHooks.ManaCrystalsChanged: turn-start growth, ramp or destruction changed the
        /// controller's Mana Crystals. Rank cards already held in hand re-check their threshold; never downgrade.</summary>
        internal static void OnManaCrystalsChanged(Controller controller)
        {
            if (controller?.HandZone == null) return;
            foreach (var card in controller.HandZone.ToArray())
                UpgradeRank(card);
        }

        private static void UpgradeRank(IPlayable card)
        {
            if (card is not Playable playable || playable.Controller == null || playable.Zone != playable.Controller.HandZone)
                return;
            for (int step = 0; step < 2; step++)
            {
                if (!RankUpgrades.TryGetValue(playable.Card.Id, out var upgrade)
                    || playable.Controller.BaseMana < upgrade.Mana) return;
                var next = Cards.FromId(upgrade.Next);
                if (next == null) return;
                Generic.ChangeEntityBlock(playable.Controller, playable, next, false);
                if (playable.Card.Id != upgrade.Next) return;
            }
        }

        // ================================================================ RANK TASK HELPERS

        private static CustomTask FreezeRandomEnemies(int count) => new CustomTask((g, c, s, t, stack) =>
        {
            var pool = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToList();
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int index = pool.Count == 1 ? 0 : g.Random.Next(pool.Count);
                if (pool.Count > 1) g.OnRandomHappened(true);
                var pick = pool[index];
                pool.RemoveAt(index);
                new SetGameTagTask(GameTag.FROZEN, 1, EntityType.TARGET).Process(g, c, s, pick, stack);
            }
        });

        private static CustomTask BuffRandomFriendlyMinions(int count, string enchantId) => new CustomTask((g, c, s, t, stack) =>
        {
            var pool = c.BoardZone.Interactable.Where(m => !m.IsDead && !m.Untouchable).ToList();
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int index = pool.Count == 1 ? 0 : g.Random.Next(pool.Count);
                if (pool.Count > 1) g.OnRandomHappened(true);
                var pick = pool[index];
                pool.RemoveAt(index);
                Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), (IPlayable)s, pick);
            }
        });

        private static CustomTask DrawBeastWithDiscount(string enchantId) => new CustomTask((g, c, s, t, stack) =>
        {
            var beasts = c.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.BEAST)).ToArray();
            if (beasts.Length == 0) return;
            var pick = beasts.Length == 1 ? beasts[0] : beasts[g.Random.Next(beasts.Length)];
            if (beasts.Length > 1) g.OnRandomHappened(true);
            Generic.Draw(c, pick);
            if (pick.Zone == c.HandZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), (IPlayable)s, pick);
        });

        private static CustomTask ChainLightningDamage(int baseDamage) => new CustomTask((g, c, s, t, stack) =>
        {
            if (t is not Minion target || target.Zone != target.Controller.BoardZone) return;
            int position = target.ZonePosition;
            var neighbours = target.Controller.BoardZone.Interactable
                .Where(m => !m.IsDead && m.Id != target.Id && Math.Abs(m.ZonePosition - position) == 1).ToArray();
            Minion adjacent = null;
            if (neighbours.Length == 1) adjacent = neighbours[0];
            else if (neighbours.Length > 1)
            {
                adjacent = neighbours[g.Random.Next(neighbours.Length)];
                g.OnRandomHappened(true);
            }
            // Spell Damage is snapshot once at cast: both hits use the same scaled amount (as with any AoE spell).
            int damage = SpellDamageRules.Amount((IPlayable)s, baseDamage);
            if (damage > 0)
            {
                new DamageTask(damage, EntityType.TARGET).Process(g, c, s, target, stack);
                if (adjacent != null)
                    new DamageTask(damage, EntityType.TARGET).Process(g, c, s, adjacent, stack);
            }
        });

        private static CustomTask BuffHandMinions(string enchantId) => new CustomTask((g, c, s, t, stack) =>
        {
            foreach (var minion in c.HandZone.OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), (IPlayable)s, minion);
        });

        // ================================================================ WAVE 5 TASK HELPERS

        private static bool PlayedElementalLastTurn(IPlayable source) =>
            source != null && SelfCondition.ElementalPlayedLastTurn.Eval(source);

        private static void CastSecretFromDeckForSword(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.SecretZone.IsFull) return;
            var secrets = c.DeckZone.OfType<Spell>()
                .Where(spell => spell.IsSecret && !c.SecretZone.HasSameCard(spell.Card)).ToArray();
            if (secrets.Length == 0) return;
            var secret = secrets.Length == 1 ? secrets[0] : secrets[g.Random.Next(secrets.Length)];
            if (secrets.Length > 1) g.OnRandomHappened(true);
            ComplexTask.PlaceSecretFromDeck(secret);
        }

        private static readonly HashSet<string> WatchPostIds =
            new HashSet<string>(StringComparer.Ordinal) { "BAR_074", "BAR_075", "BAR_076" };

        private static void SummonLookoutsForWatchPosts(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int count = 0;
            foreach (var summon in g.HistoryFacts.Query.Summons())
            {
                if (summon.ControllerId != c.Id || !summon.DefinitionKnown) continue;
                if (WatchPostIds.Contains(summon.Definition.ReadDefinition().Id)) count++;
            }
            for (int i = 0; i < count && !c.BoardZone.IsFull; i++)
                new SummonTask("BAR_077t").Process(g, c, s, t, stack);
        }

        private static void DiscoverBeastSecretOrWeapon(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c);
            var allowed = pool.All.Where(card => card != null && card.Collectible && card.Implemented
                && CardClassRules.IsAllowedInDeck(card, c.HeroClass)).ToArray();
            var choices = new List<Card>(3);
            void Offer(Card[] candidates)
            {
                if (candidates.Length == 0) return;
                var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
                if (candidates.Length > 1) g.OnRandomHappened(true);
                choices.Add(pick);
            }
            Offer(allowed.Where(card => card.Type == CardType.MINION && card.IsRace(Race.BEAST)).ToArray());
            Offer(allowed.Where(card => card.Type == CardType.SPELL && card.IsSecret).ToArray());
            Offer(allowed.Where(card => card.Type == CardType.WEAPON).ToArray());
            if (choices.Count == 0) return;
            Generic.CreateChoiceCards.Invoke(c, (IPlayable)s, null, ChoiceType.GENERAL, ChoiceAction.HAND, choices.ToArray(), null);
        }

        // ================================================================ HOOKS

        /// <summary>
        /// A card was actually drawn for <paramref name="controller"/>. The self-cost auras of BAR_917 Barrens
        /// Scavenger ("Costs (1) while your deck has 10 or fewer cards") and BAR_308 Power Word: Fortitude
        /// ("Costs (1) less for each spell in your hand") read the live deck and hand; their AdaptiveCostEffect
        /// caches its last result, so a successful draw refreshes the pending hand costs immediately (the same
        /// mechanism Irebound Brute uses in WildWarriorMidBatch.OnCardDrawn).
        /// </summary>
        internal static void OnCardDrawn(Controller controller)
        {
            if (controller?.HandZone == null) return;
            foreach (var card in controller.HandZone)
                if (card is Playable playable && (card.Card.Id == "BAR_917" || card.Card.Id == "BAR_308"))
                    playable._costManager?.UpdateAdaptiveEffect();
        }

        // ================================================================ HELPERS

        // A Sigil waits in its controller's SECRET zone (Actions.SigilRules.Install) and fires at the start of its
        // controller's next turn. Its one-shot TURN_START trigger is retired from the zone by SigilRules.FireThenRetire.
        private static void Sigil(Card card, ISimpleTask task)
        {
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    RemoveAfterTriggered = true,
                    SingleTask = task
                }
            };
        }

        // BAR_020 Razormane Raider: "Attack a random enemy." Any enemy character (hero or minion) is a candidate.
        // The swing runs through the ordinary AttackBlock pipeline (retaliation, deaths, events). AttackTask's
        // AttackBlock uses noExhaustion=true so a Raider that already attacked can still make the Frenzy swing; after
        // the swing we restore the normal once-per-turn exhaustion rule, so a Raider damaged before it attacked
        // cannot also take its regular attack afterwards.
        private static void AttackRandomEnemy(Game g, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is not Minion attacker || attacker.Zone != c.BoardZone || attacker.IsDead || attacker.Untouchable) return;
            var victims = new TaskStack();
            new IncludeTask(EntityType.ENEMIES).Process(g, c, source, null, victims);
            new FilterStackTask(SelfCondition.IsNotDead).Process(g, c, source, null, victims);
            if (victims.Playables.Count == 0) return;
            new RandomTask(1, EntityType.STACK).Process(g, c, source, null, victims);
            new AttackTask(EntityType.SOURCE, EntityType.STACK).Process(g, c, source, null, victims);
            if (attacker.Zone == c.BoardZone && attacker.NumAttacksThisTurn >= CombatRules.AttackLimit(attacker))
                attacker.IsExhausted = true;
        }

        private static void BuffRandomOtherFriendly(Game g, Controller c, IEntity source, string enchantId)
        {
            var candidates = c.BoardZone.Interactable
                .Where(m => m.Id != source.Id && !m.IsDead && !m.Untouchable).ToArray();
            if (candidates.Length == 0) return;
            var pick = candidates.Length == 1 ? candidates[0] : candidates[g.Random.Next(candidates.Length)];
            if (candidates.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), (IPlayable)source, pick);
        }
    }
}
