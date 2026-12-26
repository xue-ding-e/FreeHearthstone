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
        private const GameTag Original = (GameTag)40405, Accused = (GameTag)40406,
            CourierCopy = (GameTag)40407, PrintedCopy = (GameTag)40408;

        // Keep the physical source, not just its print. Two identical cards in a hand
        // are independently stealable and moving the original must not change that.
        internal static void MarkOpponentCopy(Controller from, IPlayable copy, int original)
        {
            if (from != copy.Controller.Opponent || copy.Game.LegacyPoolReplay
                || copy.Game.PoolFormat != Config.GenerationFormat.Wild) return;
            copy.NativeTags[PayloadRules.CopySourceController] = from.PlayerId;
            copy.NativeTags[Original] = original;
            copy.NativeTags[PrintedCopy] = copy.Card.AssetId;
        }

        // Identity Theft creates display entities directly, bypassing Generic.Copy.
        // Bind once, in the same hand-then-deck order as its existing distinct offer set.
        internal static void BindIdentityTheft(IEntity source, IPlayable offer)
        {
            var enemy = source.Controller.Opponent;
            var original = enemy.HandZone.Concat(enemy.DeckZone).FirstOrDefault(x => x.Card.IsSameCardAs(offer.Card));
            if (original != null) MarkOpponentCopy(enemy, offer, original.Id);
        }

        private static bool IsCopy(IPlayable card) => PayloadRules.CopiedFromOpponent(card)
            && (card[PrintedCopy] == 0 || card.Card.IsSameCardAs(Cards.FromAssetId(card[PrintedCopy])));

        private static void RegisterCopies(Action<int, string, Action<Card>> add)
        {
            add(79535, "REV_377", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ZONE)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Zone == p.Controller.HandZone && p[CourierCopy] == 0
                        && CardClassRules.IsFromAnotherClass(p.Card, p.Controller.HeroClass)),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t?.Zone != c.HandZone || c.HandZone.IsFull) return;
                        var copy = Generic.Copy(c, s, t, Zone.HAND, initialize: x => x.NativeTags[CourierCopy] = 1);
                        copy.NativeTags.Remove(CourierCopy);
                    })
                }
            });
            add(77298, "REV_246", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var copy in c.HandZone.Concat(c.DeckZone).Where(IsCopy).ToArray())
                        Generic.AddEnchantmentBlock(g, g.MatchCard(Cards.FromId("REV_246e2")), (IPlayable)s, copy);
                })
            });
            add(78404, "REV_246e2", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            add(78405, "REV_011", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(IsCopy),
                    SingleTask = new CustomTask(StealOriginal)
                }
            });

            add(79745, "MAW_023", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Minion victim) || victim.Zone != victim.Controller.BoardZone) return;
                    var marker = Enchantment.GetInstance(c, (IPlayable)s, victim, Cards.FromId("MAW_023e2"));
                    var trial = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("MAW_023e"));
                    trial.NativeTags[Accused] = marker.Id;
                    trial.Power.Trigger.Activate(trial);
                }) };
            });
            add(79747, "MAW_023e2", card => card.Power = new Power { RetainEnchantmentActor = true });
            add(79746, "MAW_023e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(IsCopy),
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.IdEntityDic.TryGetValue(s[Accused], out var e) && e is Enchantment marker
                            && marker.Target is Minion m && m.Zone == m.Controller.BoardZone
                            && m.AppliedEnchantments?.Contains(marker) == true && !m.Untouchable)
                            m.Destroy();
                        ((Enchantment)s).Remove();
                    })
                }
            });
        }

        private static void StealOriginal(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var enemy = c.Opponent;
            if (t == null || !g.IdEntityDic.TryGetValue(t[Original], out var original)
                || original.Controller != enemy || !original.Card.IsSameCardAs(t.Card)) return;
            if (original.Zone == enemy.HandZone)
                SwapRules.TransferHandCard(original, c, s);
            else if (original.Zone == enemy.DeckZone)
            {
                enemy.DeckZone.Remove(original);
                SwapRules.TransferController(original, c);
                Generic.AddHandPhase(c, original);
            }
            else if (original is Minion m && m.Zone == enemy.BoardZone && !m.Untouchable)
                new ControlTask(EntityType.TARGET).Process(g, c, s, m, stack);
            else if (original is BoardObject location && location.Zone == enemy.BoardZone && !c.BoardZone.IsFull)
            {
                enemy.BoardZone.Remove(location);
                SwapRules.TransferController(location, c);
                c.BoardZone.Add(location);
                location.Power?.Trigger?.Activate(location);
                location.Power?.Aura?.Activate(location);
            }
            else if (original is Weapon weapon && enemy.Hero.Weapon == weapon)
            {
                enemy.Hero.Weapon = null;
                enemy.Hero.EquippedWeapon = 0;
                SwapRules.TransferController(weapon, c);
                c.Hero.AddWeapon(weapon);
            }
            else if (original is Spell spell && spell.Zone == enemy.SecretZone && c.SecretZone.CanPlay(spell))
            {
                if (enemy.SecretZone.Quest == spell)
                {
                    enemy.SecretZone.Quest = null;
                    spell.ActivatedTrigger?.Remove();
                    spell.Zone = null;
                }
                else enemy.SecretZone.Remove(spell);
                SwapRules.TransferController(spell, c);
                c.SecretZone.Add(spell);
                spell.IsExhausted = spell.IsSecret && g.CurrentPlayer == c;
                spell.Power?.Trigger?.Activate(spell);
                spell.Power?.Aura?.Activate(spell);
            }
        }
    }
}
