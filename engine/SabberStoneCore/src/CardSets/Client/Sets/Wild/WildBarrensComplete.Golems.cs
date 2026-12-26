using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class WildBarrensComplete
    {
        private static readonly string[] Bodies = { "BAR_079_m1", "BAR_079_m2", "BAR_079_m3" };
        private static readonly string[] Herbs = { "BAR_079t4", "BAR_079t5", "BAR_079t6", "BAR_079t7", "BAR_079t8", "BAR_079t9" };
        private static readonly GameTag[] Keywords = { GameTag.RUSH, GameTag.TAUNT, GameTag.DIVINE_SHIELD,
            GameTag.LIFESTEAL, GameTag.STEALTH, GameTag.POISONOUS };
        // Each column is a distinct effect. Gromsblood uses one printing at every size.
        private static readonly string[][] Finishes =
        {
            new[] { "BAR_079t10", "BAR_079t11", "BAR_079t12", "BAR_079t13", "BAR_079t14", "BAR_079t15" },
            new[] { "BAR_079t10b", "BAR_079t11", "BAR_079t12b", "BAR_079t13b", "BAR_079t14b", "BAR_079t15b" },
            new[] { "bar_079t10c", "BAR_079t11", "BAR_079t12c", "BAR_079t13c", "BAR_079t14c", "BAR_079t15c" }
        };
        private static readonly string[] Wildpower = { "BAR_079t10e", "BAR_079t10be", "BAR_079t10ce" };

        private static void ConfigureGolems(Action<int, string, Action<Card>> add)
        {
            for (int i = 0; i < Herbs.Length; i++) add(63644 + i, Herbs[i], null);
            add(63651, "BAR_079t11", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (s is Minion m && m.Zone == c.BoardZone && !m.IsDead && !c.BoardZone.IsFull)
                        Generic.Copy(c, s, m, Zone.PLAY, zonePosition: m.ZonePosition + 1, preserveBoardMinionState: true);
                })
            });
            void Tier(int tier, int buff, int ice, int fire, int spell, int draw)
            {
                int amount = 1 << tier;
                string[] row = Finishes[tier];
                add(63666 + tier, Bodies[tier], null);
                add(68236 + tier, Wildpower[tier], card => card.Power = new Power
                    { Enchant = new Enchant(Effects.AttackHealth_N(amount)) });
                add(buff, row[0], card => card.Power = new Power
                    { PowerTask = new AddEnchantmentTask(Wildpower[tier], EntityType.MINIONS_NOSOURCE) });
                add(ice, row[2], card => card.Power = new Power { PowerTask = HitEnemies(tier, freeze: true) });
                add(fire, row[3], card => card.Power = new Power { PowerTask = HitEnemies(tier, freeze: false) });
                add(spell, row[4], null);
                add(draw, row[5], card => card.Power = new Power { PowerTask = new DrawTask(amount) });
            }
            Tier(0, 63650, 63652, 63653, 63657, 63660);
            Tier(1, 68234, 71655, 63654, 63658, 63661);
            Tier(2, 68235, 71659, 63656, 63659, 63662);
            add(62588, "BAR_079", card =>
            {
                card.PoweredUpWhen(GolemReady);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/62588/v1",
                        new DiscoverThenContinueTask((g, c, s, k) => CanBuild(c)
                            ? Bodies.Select(Cards.FromId).ToArray() : Array.Empty<Card>()),
                        new DiscoverThenContinueTask((g, c, s, k) =>
                        {
                            var body = k.Playables.LastOrDefault()?.Card;
                            k.Number = Array.FindIndex(Bodies, id => Cards.FromId(id).IsSameCardAs(body));
                            return k.Number < 0 ? Array.Empty<Card>() : SampleThree(g, Herbs);
                        }),
                        new DiscoverThenContinueTask((g, c, s, k) =>
                        {
                            k.Number1 = k.Playables.LastOrDefault()?.Card.AssetId ?? 0;
                            return k.Number1 == 0 ? Array.Empty<Card>() : SampleThree(g, Finishes[k.Number]);
                        }),
                        new CustomTask(AssembleGolem))
                };
            });
        }

        private static bool GolemReady(IPlayable p) => CanBuild(p.Controller);
        private static bool CanBuild(Controller c) => !c.DeckZone.Any(p => p.Cost == 4);

        private static Card[] SampleThree(Game g, string[] ids)
        {
            g.OnRandomHappened(true);
            return ids.Select(Cards.FromId).ToArray().ChooseNElements(3, g.Random);
        }

        private static CustomTask HitEnemies(int tier, bool freeze) => new CustomTask((g, c, s, t, stack) =>
        {
            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
            if (tier < 2 && enemies.Length > tier + 1)
            {
                g.OnRandomHappened(true);
                enemies = enemies.ChooseNElements(tier + 1, g.Random);
            }
            if (enemies.Length == 0) return;
            var victims = new TaskStack { Playables = enemies.Cast<IPlayable>().ToArray() };
            if (freeze) new SetGameTagTask(GameTag.FROZEN, 1, EntityType.STACK).Process(g, c, s, null, victims);
            else new DamageTask(3, EntityType.STACK).Process(g, c, s, null, victims);
        });

        private static void AssembleGolem(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var finish = stack.Playables.LastOrDefault()?.Card;
            if (finish == null) return;
            int tier = stack.Number;
            var body = Cards.FromId(Bodies[tier]);
            var herb = Cards.FromAssetId(stack.Number1);
            var tags = new Dictionary<GameTag, int>(body.Tags)
            {
                [GameTag.MODULAR_ENTITY_PART_1] = herb.AssetId,
                [GameTag.MODULAR_ENTITY_PART_2] = finish.AssetId,
                [GeneratedDefinitionRules.TextBuilder] = GeneratedDefinitionRules.ComposedMinionText,
                [Keywords.Single(tag => herb[tag] > 0)] = 1
            };
            // The ingredient's SPELLPOWER tag is a flag, including on the +2 and +4 printings.
            if (finish[GameTag.SPELLPOWER] > 0) tags[GameTag.SPELLPOWER] = 1 << tier;
            else tags[GameTag.BATTLECRY] = 1;
            var raw = tags.Select(p => new Tag(p.Key, p.Value)).Concat(new[]
            {
                new Tag(GameTag.CARDNAME, body.Name), new Tag(GameTag.CARDTEXT, herb.Text + "\n" + finish.Text)
            }).ToArray();
            // Reference the installed ingredient task so saved definitions and copies share its recipe.
            var golem = new Card(body.Id, body.AssetId, raw, new Dictionary<PlayReq, int>(), body.Entourage,
                body.RefTags.Select(p => new Tag(p.Key, p.Value)).ToArray(), preserveText: true)
            {
                Implemented = true, ExcludeFromLegacyRandomPools = true, Power = finish.Power
            };
            Generic.AddHandPhase(c, Entity.FromCard(c, golem, creator: s));
        }
    }
}
