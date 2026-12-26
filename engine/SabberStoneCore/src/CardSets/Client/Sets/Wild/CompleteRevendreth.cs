using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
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

namespace SabberStoneCore.CardSets.Client
{
    internal static partial class CompleteRevendreth
    {
        private const GameTag DeckProgress = (GameTag)40400;

        private static bool Is(IEntity entity, string id) => entity?.Card?.IsSameCardAs(Cards.FromId(id)) == true;
        private static bool Active(Minion m, string id) => !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed && Is(m, id);

        internal static void Apply(Action<int, string, Action<Card>> add)
        {
            RegisterChoices(add);
            RegisterCopies(add);

            add(76985, "REV_925", card =>
            {
                TransformRules.Register(card.Id, (self, intended) =>
                {
                    if (!self.Controller.BoardZone.IsFull)
                        Generic.SummonBlock(self.Game, (Minion)Entity.FromCard(self.Controller, intended),
                            self.ZonePosition + 1, self);
                    return null;
                });
            });

            add(78509, "REV_365", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var cast = new CastRandomSpellTask(x => CardClassRules.IsClassCard(x, CardClass.DRUID)
                        && !x.IsQuest && !x.IsSameCardAs(s.Card));
                    for (int i = 0; i < 8 && g.State == State.RUNNING; i++)
                        cast.Process(g, c, s, null, new TaskStack());
                })
            });

            add(79782, "MAW_034", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(new MoveToGraveYard(EntityType.DECK, destroy: true),
                    new AddEnchantmentTask("MAW_034e", EntityType.SOURCE))
            });
            add(79993, "MAW_034e", card => card.Power = new Power { Enchant = new Enchant(Effects.Immune) });

            // These replacements run before the ordinary summon and hand-progress pipelines respectively.
            add(79548, "MAW_006", card => card.Power = new Power { PowerTask = ComplexTask.Secret() });
            add(79778, "MAW_031", card => card.Power = new Power { PowerTask = new CustomTask(InfuseAll) });

            add(77152, "REV_829", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var secrets = c.SecretZone.Where(x => x.Card.IsSecret).ToArray();
                    if (secrets.Length == 0) return;
                    if (secrets.Length > 1) g.OnRandomHappened(true);
                    var secret = secrets.Length == 1 ? secrets[0] : secrets[g.Random.Next(secrets.Length)];
                    Generic.AddEnchantmentBlock(g, Cards.FromId("REV_829e"), (IPlayable)s, secret);
                })
            });
            add(79614, "REV_829e", card => card.Power = new Power
            {
                RetainEnchantmentActor = true, PowerTask = new SummonTask("REV_829", SummonSide.SPELL)
            });

            add(77704, "REV_316", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF, SingleTask = new CustomTask(EquipBlade)
                }
            });
            add(77705, "REV_316t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO, SingleTask = new CustomTask(ReturnBlade)
                }
            });
            add(77707, "REV_316e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true }
            });
        }

        private static void EquipBlade(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion m) || m.Zone != c.BoardZone || !Active(m, "REV_316") || m.Health <= 0) return;
            var blade = (Weapon)Entity.FromCard(c, Cards.FromId("REV_316t"));
            blade.AttackDamage = m.AttackDamage;
            blade.Durability = m.Health;
            c.SetasideZone.Add(c.BoardZone.Remove(m));
            new WeaponTask().Process(g, c, s, null, new TaskStack { Playables = new IPlayable[] { blade } });
        }

        private static void ReturnBlade(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Weapon blade) || c.Hero.Weapon != blade || blade.Durability <= 0 || c.BoardZone.IsFull) return;
            var body = (Minion)Entity.FromCard(c, Cards.FromId("REV_316"));
            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_316e"), blade, body, blade.AttackDamage, blade.Durability);
            // A form change neither breaks the weapon nor kills a minion.
            c.Hero.ClearWeapon();
            c.SetasideZone.Add(blade);
            Generic.SummonBlock(g, body, -1, blade);
        }

        internal static Spell MinionCounter(Minion attempted)
        {
            var g = attempted.Game;
            var c = attempted.Controller.Opponent;
            if (g.CurrentPlayer == c || c.SecretZone.Count == 0 || WildEffectHooks.SecretsLocked?.Invoke(c) == true)
                return null;
            return c.SecretZone.FirstOrDefault(x => !x.IsExhausted && Is(x, "MAW_006"));
        }

        // The graveyard detaches enchantments on entry. Capture before removal and resolve after reveal.
        internal static Enchantment[] CaptureSouls(IPlayable secret) =>
            secret.AppliedEnchantments?.Where(e => Is(e, "REV_829e")).ToArray();

        internal static void ReleaseSouls(IPlayable secret, Enchantment[] souls)
        {
            if (souls == null) return;
            foreach (var soul in souls)
            {
                if (!secret.Controller.BoardZone.IsFull)
                    soul.Power.PowerTask.Process(secret.Game, secret.Controller, secret, null, new TaskStack());
            }
        }

        internal static bool ResumeInfuse(IPlayable card) => card.NativeTags.Remove(DeckProgress);

        internal static void InfuseDeck(Controller c, Minion dead)
        {
            if (dead == null || c.DeckZone.IsEmpty) return;
            var attendant = c.BoardZone.Interactable.FirstOrDefault(m => Active(m, "MAW_031"));
            attendant?.Power.PowerTask.Process(c.Game, c, attendant, dead);
        }

        private static void InfuseAll(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion dead) || dead.Controller != c || !dead.IsDead) return;
            foreach (var card in c.DeckZone.ToArray())
            {
                if (Is(card, "REV_906")) Sets.Wild.WildRevendrethBatch.DenathriusInfuse(c.Game, c, card, dead, null);
                else if (Is(card, "REV_843")) Sets.Wild.WildRevendrethBatch.InfuseSinfueledGolem(c.Game, c, card, dead, null);
                else if (card.Card.HandProgress != null)
                    AdvanceDeckCard(card, dead);
            }
        }

        private static void AdvanceDeckCard(IPlayable card, Minion dead)
        {
            bool matches = card.Card.HandProgress?.Mode switch
            {
                HandProgressMode.FriendlyMinionDeaths => true,
                HandProgressMode.FriendlyDemonDeaths => dead.IsRace(Race.DEMON),
                HandProgressMode.FriendlyBeastDeaths => dead.IsRace(Race.BEAST),
                HandProgressMode.FriendlyTotemDeaths => dead.IsRace(Race.TOTEM),
                _ => false
            };
            if (!matches) return;
            HandProgressRules.Advance(card);
            if (card.Card.HandProgress != null) card.NativeTags[DeckProgress] = 1;
        }
    }
}
