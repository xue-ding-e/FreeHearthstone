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
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class WildWhizbangBatch
    {
        private const string Wisdomball = "TOY_373t";

        private static void RegisterWorkshopMagic(Action<int, string, Action<Card>> add)
        {
            add(108515, "TOY_373", card => card.Power = new Power { PowerTask = new WeaponTask(Wisdomball) });
            add(103271, Wisdomball, card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(HelpfulMagic)
                }
            });
            add(103354, "TOY_378", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(ProjectSpells) };
            });
        }

        private static void ProjectSpells(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            // Group committed personal casts by printed mana cost, retaining duplicate cast weight.
            // Choose all spells before the first replay. Targets depend on the board at cast time.
            var spells = g.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == c.Id && f.DefinitionKnown && f.CasterKind == HistoryCastKind.Player
                    && f.Outcome == HistoryCastOutcome.Completed)
                .Select(f => f.Definition.ReadDefinition())
                .Where(card => !card.IsSameCardAs(s.Card))
                .GroupBy(card => card.Cost).OrderBy(group => group.Key)
                .Select(group => WorkshopPick(g, group.ToArray())).ToArray();
            foreach (var spell in spells)
            {
                if (g.State != State.RUNNING) break;
                AutoPlayRules.Play(WorkshopCard(c, s, spell), s, preferEnemies: true);
            }
        }

        // The ten printed spells have independent usefulness tests. Select a spell uniformly,
        // then its legal target, so a crowded board cannot give targeted spells extra weight.
        private static List<(Card Spell, ICharacter[] Targets)> HelpfulOptions(Controller c)
        {
            var choices = new List<(Card, ICharacter[])>();
            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
            var hero = c.Opponent.Hero;
            int life = hero.Health + hero.Armor;
            void Offer(string id, bool useful)
            {
                var card = Cards.FromId(id);
                if (useful && (!card.IsSecret || !c.SecretZone.IsFull && !c.SecretZone.HasSameCard(card)))
                    choices.Add((card, Array.Empty<ICharacter>()));
            }
            void Aim(string id, Func<ICharacter, bool> useful)
            {
                var card = Cards.FromId(id);
                var probe = new Spell(c, card, costProbe: true);
                var legal = probe.ValidPlayTargets.Where(x => x.Controller == c.Opponent &&
                    probe.IsValidPlayTarget(x) && useful(x)).ToArray();
                if (legal.Length > 0) choices.Add((card, legal));
            }
            Offer("CS2_023", !c.DeckZone.IsEmpty && !c.HandZone.IsFull);
            Offer("CS2_027", !c.BoardZone.IsFull);
            Offer("EX1_287", true);
            Offer("EX1_289", true);
            Offer("EX1_277", enemies.Any(m => m.Health == 1) || life <= 3);
            Offer("CS2_028", enemies.Length >= 2);
            Offer("CS2_032", enemies.Length >= 2);
            Aim("CS2_022", x => x is Minion m && (m.AttackDamage > 1 || m.Health > 1 || m.HasDeathrattle));
            Aim("CS2_024", x => x is Minion || life <= 3 || hero.AttackDamage > 0);
            Aim("CS2_029", x => x is Minion || life <= 6);
            return choices;
        }

        private static void HelpfulMagic(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Weapon weapon) || weapon != c.Hero.Weapon || c != g.CurrentPlayer) return;
            var choices = HelpfulOptions(c);
            // With a full board, no draw and both Secrets active, direct damage is still
            // useful even outside lethal range. It must never fall back to a friendly target.
            if (choices.Count == 0)
            {
                var fireball = Cards.FromId("CS2_029");
                var probe = new Spell(c, fireball, costProbe: true);
                if (probe.ValidPlayTargets.Contains(c.Opponent.Hero) && probe.IsValidPlayTarget(c.Opponent.Hero))
                    choices.Add((fireball, new ICharacter[] { c.Opponent.Hero }));
            }
            if (choices.Count > 0)
            {
                var (definition, targets) = WorkshopPick(g, choices);
                var spell = (Spell)WorkshopCard(c, s, definition);
                var target = targets.Length == 0 ? null : WorkshopPick(g, targets);
                if (target != null) spell.CardTarget = target.Id;
                Generic.CastAutomaticSpell(c, g, spell, target, 0);
            }
            if (weapon == c.Hero.Weapon) weapon.Damage++;
        }
    }
}
