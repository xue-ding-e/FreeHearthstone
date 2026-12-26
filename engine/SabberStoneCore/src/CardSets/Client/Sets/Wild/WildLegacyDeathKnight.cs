using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// LEGACY / CORE_HIDDEN Death Knight printings from March of the Lich King that were left without an effect
    /// script: they were part of the Wild pool as CORE_HIDDEN reserve cards and returned as LEGACY reprints
    /// (LEG_RLK_*). Each script is registered for both DBFs and is built on the existing Corpse rules
    /// (<see cref="CorpseRules"/>), the health payment overlay (<see cref="CostRules.AddPaymentOverride"/>) and the
    /// shared combat / trigger hooks. Rune costs stay in the printed card data; every card here has exactly one
    /// rune (or none) so no rune rule is added.
    /// </summary>
    internal static class WildLegacyDeathKnight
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

            // Printings come in CORE_HIDDEN + LEGACY pairs; the LEGACY card keeps the same script.
            void Twin(int dbf, string id, int twinDbf, string twinId, Action<Card> configure = null)
            {
                Add(dbf, id, configure);
                Add(twinDbf, twinId, configure);
            }

            // RLK_079 Noxious Cadaver — 1-mana 1/2 Undead: Battlecry: Deal 2 damage to an enemy and your hero.
            Twin(78641, "RLK_079", 121787, "LEG_RLK_079", ConfigureNoxiousCadaver);

            // RLK_082 Deathbringer Saurfang — 5-mana 4/6 Undead Legendary with Taunt:
            // Deathrattle: Return this to your hand. It costs Health instead of Mana.
            Twin(78644, "RLK_082", 130593, "LEG_RLK_082", ConfigureSaurfang);

            // RLK_085 Lord Marrowgar — 8-mana 9/7 Undead Legendary: Battlecry: Raise ALL of your Corpses as
            // 1/1 Risen Golems with Rush. For each that can't fit, give one +2/+2.
            Twin(79480, "RLK_085", 113201, "LEG_RLK_085", ConfigureMarrowgar);
            Add(86736, "RLK_085t");
            Add(79481, "RLK_085e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // RLK_101 Defrost — 2-mana Frost spell: Draw a card. Spend 2 Corpses to draw another.
            Twin(79569, "RLK_101", 113190, "LEG_RLK_101", ConfigureDefrost);

            // RLK_115 Repulsive Gargantuan — 4-mana 3/6 Undead: Enemy characters can't be healed.
            // The printed aura is enforced by SpellDamageRules.PreventsHealing, which scans the board for this card.
            Twin(80021, "RLK_115", 113197, "LEG_RLK_115", _ => { });

            // RLK_710 Rimefang Sword — 3-mana 2/3 weapon: After your hero attacks, reduce the Cost of a random
            // (the card text says "a"; the reference data tags it Random) spell in your hand by (1).
            Twin(80649, "RLK_710", 113193, "LEG_RLK_710", ConfigureRimefangSword);
            Add(96196, "RLK_710e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            // RLK_715 Runeforging — 1-mana spell: Draw a weapon. Spend a Corpse to reduce its Cost by (1).
            Twin(80736, "RLK_715", 113188, "LEG_RLK_715", ConfigureRuneforging);
            Add(91990, "RLK_715e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            // RLK_744 Stitched Giant — 9-mana 8/8 Undead: Costs (1) less for each Corpse you've spent this game.
            Twin(82072, "RLK_744", 130583, "LEG_RLK_744", ConfigureStitchedGiant);

            // RLK_125 Obliterate — 2-mana spell: Destroy a minion. Deal 3 damage to your hero.
            Twin(82088, "RLK_125", 113196, "LEG_RLK_125", ConfigureObliterate);

            // RLK_753 Bonedigger Geist — 2-mana 2/2 Undead: Battlecry: Spend a Corpse to gain +1/+2.
            Twin(82269, "RLK_753", 113189, "LEG_RLK_753", ConfigureBonediggerGeist);
            Add(91991, "RLK_753e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) });

            // RLK_224 Overseer Frigidara — 6-mana 6/3 Undead Legendary: Battlecry: Draw 2 spells.
            // If they're both Frost spells, deal 2 damage to all enemies.
            Twin(86732, "RLK_224", 113198, "LEG_RLK_224", ConfigureFrigidara);

            // RLK_226 Ymirjar Deathbringer — 3-mana 4/3 Undead with Taunt:
            // Deathrattle: Spend 3 Corpses to summon a 3/3 Risen Ymirjar with Taunt.
            Twin(86735, "RLK_226", 113194, "LEG_RLK_226", ConfigureYmirjarDeathbringer);
            Add(91360, "RLK_226t");
        }

        private static bool CanSpend(IPlayable source, int amount) =>
            source.Game.EnableCorpses && CorpseRules.Available(source.Controller) >= amount;

        private static bool CanSpendOne(IPlayable source) => CanSpend(source, 1);

        // ---------------------------------------------------------------- RLK_079 Noxious Cadaver

        private static void ConfigureNoxiousCadaver(Card card)
        {
            // "an enemy" is any enemy character (hero or minion): Flame Shock / Darkbomb use the same requirement pair.
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (t == null || g.State != State.RUNNING) return;
                new DamageTask(2, EntityType.TARGET).Process(g, c, s, t, stack);
                // The self-damage is part of the same Battlecry and is not Spell Damage (plain "2", not "$2").
                if (g.State == State.RUNNING)
                    new DamageTask(2, EntityType.HERO).Process(g, c, s, t, stack);
            }) };
        }

        // ---------------------------------------------------------------- RLK_082 Deathbringer Saurfang

        private static void ConfigureSaurfang(Card card)
        {
            // Taunt is printed. The returned card is a fresh copy of the same printing, as with other "Return this to
            // your hand" Deathrattles; it carries the health-payment overlay for as long as it stays in hand.
            card.Power = new Power { DeathrattleTask = new CustomTask(ReturnSaurfang) };
        }

        private static void ReturnSaurfang(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State == State.COMPLETE || s is not IPlayable dying) return;
            var returned = (Playable)Entity.FromCard(c, Cards.FromId(dying.Card.Id),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            // "It costs Health instead of Mana": the hand card pays its printed 5 Cost as Health, never Mana.
            CostRules.AddPaymentOverride(returned, CostPaymentKind.Health);
            Generic.AddHandPhase(c, returned);
        }

        // ---------------------------------------------------------------- RLK_085 Lord Marrowgar

        private static void ConfigureMarrowgar(Card card)
        {
            card.Power = new Power { PowerTask = new CustomTask(RaiseCorpses) };
        }

        private static void RaiseCorpses(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int available = CorpseRules.Available(c);
            if (available <= 0) return;
            // "Raise ALL of your Corpses": every available Corpse is spent, even when some (or all) cannot fit.
            int spent = CorpseRules.SpendUpTo(c, available);
            if (spent <= 0) return;

            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var raised = new List<Minion>(spent);
            for (int i = 0; i < spent && !c.BoardZone.IsFull; i++)
            {
                int id = ctx.Summon("RLK_085t");
                if (id == 0 || !g.IdEntityDic.TryGetValue(id, out var entity) || entity is not Minion golem) break;
                raised.Add(golem);
            }
            if (raised.Count == 0) return;
            // "For each that can't fit, give one +2/+2." The card carries no Random tag: the oversized remainder is
            // stacked onto the first Risen Golem raised (the leftmost one). An empty board receives no buff because
            // no Risen Golem was raised to receive it.
            var buff = Cards.FromId("RLK_085e");
            for (int i = raised.Count; i < spent; i++)
                if (raised[0].Zone == c.BoardZone && !raised[0].IsDead)
                    Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, raised[0]);
        }

        // ---------------------------------------------------------------- RLK_101 Defrost

        private static void ConfigureDefrost(Card card)
        {
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                new DrawTask(1).Process(g, c, s, t, stack);
                // The second draw is optional and only happens when 2 Corpses are actually available and spent.
                if (g.State == State.RUNNING && CorpseRules.TrySpend(c, 2, s))
                    new DrawTask(1).Process(g, c, s, t, stack);
            }) };
        }

        // ---------------------------------------------------------------- RLK_710 Rimefang Sword

        private static void ConfigureRimefangSword(Card card)
        {
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var spells = c.HandZone.OfType<Spell>().ToArray();
                        if (spells.Length == 0) return;
                        var chosen = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
                        if (spells.Length > 1) g.OnRandomHappened(true);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_710e"), (IPlayable)s, chosen);
                    })
                }
            };
        }

        // ---------------------------------------------------------------- RLK_715 Runeforging

        private static void ConfigureRuneforging(Card card)
        {
            card.PoweredUpWhen(CanSpendOne);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                var weapons = c.DeckZone.OfType<Weapon>().ToArray();
                if (weapons.Length == 0) return;
                var chosen = weapons.Length == 1 ? weapons[0] : weapons[g.Random.Next(weapons.Length)];
                if (weapons.Length > 1) g.OnRandomHappened(true);
                var drawn = Generic.Draw(c, chosen);
                // Spend only when a weapon was actually drawn into hand and its Cost can be reduced.
                if (drawn != null && drawn.Zone == c.HandZone && CorpseRules.TrySpend(c, 1, s))
                    Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_715e"), (IPlayable)s, drawn);
            }) };
        }

        // ---------------------------------------------------------------- RLK_744 Stitched Giant

        private static void ConfigureStitchedGiant(Card card)
        {
            card.Power = new Power
            {
                // CORPSES_SPENT_THIS_GAME is advanced by CorpseRules.TrySpend for every Corpse spent, including
                // Corpses spent by Runeforging, Defrost and other cards. CostManager floors the discount at zero.
                Aura = new AdaptiveCostEffect(p => p.Controller[GameTag.CORPSES_SPENT_THIS_GAME])
            };
        }

        // ---------------------------------------------------------------- RLK_125 Obliterate

        private static void ConfigureObliterate(Card card)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (t is not Minion minion || minion.Zone != minion.Controller.BoardZone) return;
                new DestroyTask(EntityType.TARGET).Process(g, c, s, t, stack);
                // Plain "3 damage to your hero": not Spell Damage, so spell power / spell damage bonuses do not apply.
                new DamageTask(3, EntityType.HERO).Process(g, c, s, t, stack);
            }) };
        }

        // ---------------------------------------------------------------- RLK_753 Bonedigger Geist

        private static void ConfigureBonediggerGeist(Card card)
        {
            card.PoweredUpWhen(CanSpendOne);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (s is not Minion geist || geist.Zone != c.BoardZone || !CorpseRules.TrySpend(c, 1, s)) return;
                Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_753e"), (IPlayable)s, geist);
            }) };
        }

        // ---------------------------------------------------------------- RLK_224 Overseer Frigidara

        private const int FrostSchool = 3; // SpellSchool value used by the engine's spell-school checks.

        private static void ConfigureFrigidara(Card card)
        {
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                var drawn = new List<Card>(2);
                for (int i = 0; i < 2; i++)
                {
                    var spells = c.DeckZone.OfType<Spell>().ToArray();
                    if (spells.Length == 0) break; // a spell tutor draws nothing (no fatigue) when no spell remains
                    var chosen = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
                    if (spells.Length > 1) g.OnRandomHappened(true);
                    var got = Generic.Draw(c, chosen);
                    if (got != null) drawn.Add(got.Card);
                }
                if (drawn.Count == 2 && drawn.TrueForAll(spell => spell[GameTag.SPELL_SCHOOL] == FrostSchool))
                    new DamageTask(2, EntityType.ENEMIES).Process(g, c, s, t, stack);
            }) };
        }

        // ---------------------------------------------------------------- RLK_226 Ymirjar Deathbringer

        private static void ConfigureYmirjarDeathbringer(Card card)
        {
            // Taunt is printed. The Risen Ymirjar token itself carries the "Doesn't leave a Corpse" tag (2217).
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (g.EnableCorpses && CorpseRules.Available(c) >= 3 && CorpseRules.TrySpend(c, 3, s))
                    new SummonTask("RLK_226t", SummonSide.DEATHRATTLE).Process(g, c, s, t, stack);
            }) };
        }
    }
}
