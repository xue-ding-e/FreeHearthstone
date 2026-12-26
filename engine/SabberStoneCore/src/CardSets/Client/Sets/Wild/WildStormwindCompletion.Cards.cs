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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class WildStormwindCompletion
    {
        private const GameTag OriginalHero = (GameTag)40385, OriginalPower = (GameTag)40386;

        private static readonly string[] Gizmos = { "SW_052t4", "SW_052t5", "SW_052t6", "SW_052t7", "SW_052t8_t" };

        private static void GrantGizmo(Spell q) =>
            QuestRules.GrantCardReward(q.Controller, Gizmos.Choose(q.Game.Random), q.Id);

        private static void TargetMinion(Card card, bool enemy)
        {
            var requirements = new Dictionary<PlayReq, int>
            {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0
            };
            if (enemy) requirements[PlayReq.REQ_ENEMY_TARGET] = 0;
            card.SetPlayRequirements(requirements);
        }

        private static void RegisterGizmos(Action<int, string, Action<Card>> add)
        {
            add(65436, "SW_052t3", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var id in Gizmos) Give(c, s, Cards.FromId(id));
            }));
            add(66408, "SW_052t4", card =>
            {
                TargetMinion(card, true);
                card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t is Minion m && Generic.ReturnToHandFromEffect(s, m))
                        PlayLockRules.LockHand(m, (IPlayable)s, "SW_052t4e");
                });
            });
            add(67731, "SW_052t4e", card => card.Power.Trigger = PlayLockRules.Expiry());
            add(66411, "SW_052t5", card => card.Power.PowerTask = new DecisionBattlecryTask("wild/SW_052t5/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.EnemyDeckLook, DiscoverEntityAction.PutOnTop)));
            add(66412, "SW_052t6", card =>
            {
                TargetMinion(card, false);
                card.Power.PowerTask = new AddEnchantmentTask("SW_052t6e", EntityType.TARGET);
            });
            add(75157, "SW_052t6e", card => card.Power.Enchant = new Enchant(Effects.Attack_N(2), Effects.StealthEff));
            add(67602, "SW_052t7", card => card.Power.DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
            {
                var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToArray();
                if (enemies.Length > 0 && s is Weapon blade)
                    enemies.Choose(g.Random).TakeDamage(blade, blade.AttackDamage);
            }));
            add(70130, "SW_052t8_t", card => card.Power.Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var options = Cards.All.Where(p => p.Collectible && p.Implemented && !p.IsQuest &&
                        CardClassRules.IsClassCard(p, c.Opponent.HeroClass) && WildCatalog.IsConstructed(p.Id))
                        .GroupBy(p => p.Identity).Select(group => group.First()).ToArray();
                    if (options.Length != 0) Give(c, s, options.Choose(g.Random));
                })
            });
        }

        private static void Give(Controller c, IEntity source, Card card)
        {
            if (c.HandZone.IsFull) return;
            Generic.AddHandPhase(c, Entity.FromCard(c, card, new EntityData
            {
                [GameTag.ZONE] = (int)Zone.HAND, [GameTag.DISPLAYED_CREATOR] = source.Id
            }));
        }

        private static void RegisterOther(Action<int, string, Action<Card>> add)
        {
            add(64487, "SW_045", TradeCardTask.RegisterDiscoverDraw);
            add(65605, "DED_504", card =>
            {
                var imp = Cards.FromId("CORE_GIL_191t");
                if (imp.AssetId != 71812 || !imp.Implemented || imp.ATK != 1 || imp.Health != 1 ||
                    imp[(GameTag)1965] == 0 || !imp.IsRace(Race.DEMON)) throw new InvalidOperationException(imp.Id);
                TradeCardTask.RegisterTradeUpgrade(card, 2);
                card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int count = s[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    for (int i = 0; i < count && !c.BoardZone.IsFull; i++)
                        new SummonTask(imp.Id).Process(g, c, s, t, stack);
                });
            });
            add(65590, "DED_501", card =>
            {
                card.ConsumesHistory = true;
                card.Power.PowerTask = new CustomTask(Squawk);
            });
            add(65044, "SW_460", card =>
            {
                TargetMinion(card, true);
                card.Power.PowerTask = new CustomTask(Swarm);
            });
            add(64970, "SW_323", card => card.Power.DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (s is Minion living && living.Zone == c.BoardZone && !living.ToBeDestroyed)
                {
                    DormantRules.Make(living, null, "SW_323e", s);
                    return;
                }
                if (c.BoardZone.IsFull) return;
                var king = (Minion)Entity.FromCard(c, card);
                int position = s is Minion dead ? dead.LastBoardPosition : -1;
                Generic.SummonBlock(g, king, position, s);
                DormantRules.Make(king, null, "SW_323e", s);
            }));
            add(64982, "SW_323e", Retain);
            add(64439, "SW_447", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
                Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("SW_447e"), 3)));
            add(64440, "SW_447e", Retain);
            WildEffectHooks.ConsumeDrawnSpellCharge = AutoCast;
            add(64673, "SW_050", card => WildEffectHooks.BeforeOpeningHand = owner =>
            {
                var maestra = owner.DeckZone.FirstOrDefault(p => p.Card.IsSameCardAs(card));
                if (maestra == null || owner.HeroClass != CardClass.ROGUE) return;
                var disguise = Cards.HeroClasses.Append(CardClass.DEMONHUNTER).Append(CardClass.DEATHKNIGHT)
                    .Where(hero => hero != owner.HeroClass).ToArray().Choose(owner.Game.Random);
                var actor = Enchantment.GetInstance(owner, maestra, owner, Cards.FromId("SW_050e"));
                actor[OriginalHero] = owner.Hero.Card.AssetId;
                actor[OriginalPower] = owner.Hero.HeroPower.Card.AssetId;
                var heroCard = Cards.HeroCard(disguise);
                ChangeClass(owner, actor, heroCard, Cards.FromAssetId(heroCard[GameTag.HERO_POWER]));
            });
            add(64674, "SW_050e", Retain);
        }

        private static void ChangeClass(Controller owner, Enchantment source, Card hero, Card power)
        {
            // In-place definition change preserves combat state, armor, weapon and the hero entity ID.
            bool exhausted = owner.Hero.HeroPower.IsExhausted;
            Generic.ChangeEntityBlock(owner, owner.Hero, hero, false);
            owner.Hero[GameTag.CLASS] = (int)hero.Class;
            new ReplaceHeroPower(power).Process(owner.Game, owner, source, null);
            owner.Hero.HeroPower.IsExhausted = exhausted;
        }

        private static void Unmask(Controller owner)
        {
            var disguise = Active(owner, "SW_050e");
            if (disguise == null) return;
            ChangeClass(owner, disguise, Cards.FromAssetId(disguise[OriginalHero]),
                Cards.FromAssetId(disguise[OriginalPower]));
            disguise.Remove();
        }

        private static bool AutoCast(Controller c)
        {
            var guidance = Active(c, "SW_447e");
            if (guidance == null) return false;
            if (--guidance[GameTag.TAG_SCRIPT_DATA_NUM_1] <= 0) guidance.Remove();
            return true;
        }

        internal static void FriendlyDeath(Minion dead)
        {
            // untouchable-ok: only dormant Rat Kings listen; ordinary effects cannot interact with them.
            foreach (var m in dead.Controller.BoardZone.Where(m => m.IsDormant).ToArray())
            {
                var actor = m.AppliedEnchantments?.FirstOrDefault(e => e.Card.IsSameCardAs(Cards.FromId("SW_323e")));
                if (actor == null) continue;
                int remaining = --actor[GameTag.TAG_SCRIPT_DATA_NUM_1];
                actor[(GameTag)451] = remaining;
                if (remaining == 0) DormantRules.Awaken(m);
            }
        }

        private static void Swarm(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion prey) return;
            var allies = c.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).OrderBy(m => m.OrderOfPlay).ToArray();
            foreach (var ally in allies)
            {
                if (prey.Zone != c.Opponent.BoardZone || prey.ToBeDestroyed || prey.Untouchable) break;
                if (ally.Zone != c.BoardZone || ally.Untouchable || ally.ToBeDestroyed || ally.AttackDamage <= 0) continue;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, ally, prey, new TaskStack());
                g.DeathProcessingAndAuraUpdate();
            }
            foreach (var ally in allies)
                if (ally.Zone == c.GraveyardZone) Give(c, s, ally.Card);
        }

        private static void Squawk(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion bird || bird.Zone != c.BoardZone) return;
            // PlayHistory remembers the resolved target's controller at cast time, even if the
            // minion has since died or changed sides. Match repeated uses of a returned spell in order.
            var casts = g.HistoryFacts.Query.Casts().Where(f => f.ControllerId == c.Id &&
                f.CasterKind == HistoryCastKind.Player && f.Outcome != HistoryCastOutcome.Started)
                .GroupBy(f => f.EntityId).ToDictionary(group => group.Key, group => new Stack<SpellCastFact>(group));
            var last = c.PlayHistory.LastOrDefault(p => p.SourceCard.Type == CardType.SPELL &&
                casts.TryGetValue(p.SourceId, out var events) && events.Count != 0 &&
                events.Pop().Outcome == HistoryCastOutcome.Completed &&
                p.TargetCard?.Type == CardType.MINION && p.TargetController == c.PlayerId);
            if (last.SourceCard == null) return;
            var spell = RepeatRules.SpellFromPlay(c, last.SourceCard, last.SourceId,
                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            if (spell == null) return;
            Generic.CastAutomaticSpell(c, g, spell, bird, last.SubOption, lockedTarget: true);
        }
    }
}
