using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Events;

namespace SabberStoneCore.Actions
{
    public static class HealingRules
    {
        private const GameTag LifestealDepth = (GameTag)31280;
        private const GameTag LifestealTotal = (GameTag)31281;
        private const GameTag ConvertedHeal = (GameTag)31282;
        private const GameTag MinionHealingTurn = (GameTag)31283, MinionHealingAmount = (GameTag)31284, RestorationTurn = (GameTag)31285, RestorationAmount = (GameTag)31286;
        // Marks a minion whose pending death comes from damage alone; the death check spares it when Health is above 0 again.
        internal const GameTag DamageWound = (GameTag)31420;
        public static bool IsInternalTag(GameTag tag) => (int)tag >= 31280 && (int)tag <= 31289 || tag == DamageWound;
        public static int MinionHealingThisTurn(Controller owner) => owner[MinionHealingTurn]==owner.Game.Turn+1 ? owner[MinionHealingAmount] : 0;
        internal static void RecordMinionHealing(Controller owner,int amount)
        {
            int previous=MinionHealingThisTurn(owner);
            owner[MinionHealingTurn]=owner.Game.Turn+1;
            owner[MinionHealingAmount]=DamageArithmetic.Add(previous,amount);
        }
        /// <summary>Total Health restored by <paramref name="owner"/>'s effects this turn (all targets, all sources).</summary>
        public static int RestoredHealthAmountThisTurn(Controller owner) => owner[RestorationTurn]==owner.Game.Turn+1 ? owner[RestorationAmount] : 0;
        public static bool RestoredHealthThisTurn(Controller owner) => RestoredHealthAmountThisTurn(owner) > 0;
        private static void RecordHealing(IPlayable source,ICharacter target,int amount)
        {
            if(amount<=0) return;
            var owner=source.Controller;
            if(target is Minion) RecordMinionHealing(owner,amount);
            int previous=RestoredHealthAmountThisTurn(owner);
            owner[RestorationTurn]=owner.Game.Turn+1;
            owner[RestorationAmount]=DamageArithmetic.Add(previous,amount);
        }
        public static bool ReplacesHealthLoss(Controller owner) => owner.Game.CurrentPlayer == owner
            && owner.BoardZone.Any(m => m.Card.Id == "CATA_155" && !m.IsSilenced && !m.Untouchable && !m.ToBeDestroyed);

        internal static bool ReplaceHealthLoss(Hero hero, int amount)
        {
            if (hero == null || amount <= 0 || !ReplacesHealthLoss(hero.Controller)) return false;
            var source = hero.Controller.BoardZone.First(m => m.Card.Id == "CATA_155" && !m.IsSilenced && !m.Untouchable && !m.ToBeDestroyed);
            Generic.AddEnchantmentBlock(hero.Game, Cards.FromId("CATA_155e"), source, hero, amount);
            return true;
        }

        public static int Bonus(Controller owner) => owner[GameTag.OUTGOING_HEALING_ADJUSTMENT]
            + 2 * (owner.AppliedEnchantments?.Count(e => e.Card.Id == "CATA_216e") ?? 0);

        public static void Heal(IPlayable source, IEnumerable<ICharacter> targets, int amount, bool full = false,
            Controller modifiers = null, bool alreadyScaled = false)
        {
            var recipients = targets.Where(t => t != null).ToArray();
            if (recipients.Length == 0) return;
            var owner = modifiers ?? source.Controller;
            var grants = owner.AppliedEnchantments?.Where(e => e.Card.IsSameCardAs(Cards.FromId("CATA_301e"))
                || e.Card.IsSameCardAs(Cards.FromId(WildCardIds.ShadowtouchedKvaldirEnchant))).ToArray()
                ?? Array.Empty<Enchantment>();
            bool converted = owner.RestoreToDamage || grants.Length > 0;
            // Snapshot and consume before any recipient reactions; prevented/full-health attempts still consume.
            foreach (var grant in grants) grant.Remove();
            foreach (var target in recipients)
            {
                int heal = alreadyScaled ? amount : Amount(source, full ? target.Damage : amount, owner);
                if (converted)
                {
                    if (source[ConvertedHeal] != 0) continue;
                    source[ConvertedHeal] = 1;
                    try { target.TakeDamage(source, heal); }
                    finally { source.NativeTags.Remove(ConvertedHeal); }
                    continue;
                }
                var game = source.Game;
                if (game.TriggerManager.Events.HasSubscribers<HealIntentEvent>())
                {
                    // #470: snapshot full Health before the intent event. Wilted Shadow's attack resolves inside
                    // the event; a target that started undamaged must still restore 0, not the fresh wound.
                    bool wasFullHealth = target.Damage == 0;
                    game.TaskQueue.StartEvent();
                    var previous = game.CurrentEventData;
                    try
                    {
                        game.CurrentEventData = new EventMetaData(source, target, heal);
                        game.TriggerManager.Events.Raise(new HealIntentEvent(target));
                        game.ProcessTasks();
                    }
                    finally { game.CurrentEventData = previous; game.TaskQueue.EndEvent(); }
                    if (game.State == State.COMPLETE || target is Hero h && h.ToBeDestroyed
                        || target is Minion m && m.Zone.Type != Zone.PLAY) continue;
                    if (wasFullHealth) continue;
                }
                if (SpellDamageRules.PreventsHealing(target)) continue;
                // Overheal (CS3_014): a heal that exceeds the Health the target was missing, including any heal on
                // an undamaged character. Snapshot the missing Health before ApplyHeal mutates it.
                int missing = target.Damage;
                RecordHealing(source,target,Math.Min(missing,heal));
                ((Character)target).ApplyHeal(source, heal);
                if (heal > missing)
                    CardSets.Client.WildEffectHooks.Overheal?.Invoke(source, target, heal, missing);
                // YOP_008 Lightsteed: your healing effects also give affected minions +2 Health.
                CardSets.Client.WildEffectHooks.Healed?.Invoke(source, target);
            }
        }

        public static int Amount(IPlayable source, int amount, Controller modifiers = null)
        {
            var owner = modifiers ?? source.Controller;
            int doubles = owner.ControllerAuraEffects[GameTag.SPELL_HEALING_DOUBLE];
            if (source is HeroPower && owner.Hero.Weapon?.Card.Id == "TIME_890t") doubles--;
            int value = DamageArithmetic.Add(amount, Bonus(owner));
            if ((source is Spell || source is HeroPower) && doubles > 0) value = DamageArithmetic.Double(value, doubles);
            if (owner.ControllerAuraEffects[GameTag.ALL_HEALING_DOUBLE] > 0)
                value = DamageArithmetic.Double(value, owner.ControllerAuraEffects[GameTag.ALL_HEALING_DOUBLE]);
            return Math.Max(0, value);
        }

        public static void Split(IPlayable source, int amount)
        {
            int budget = Amount(source, amount);
            source.Game.TaskQueue.StartEvent();
            try
            {
                for (int i = 0; i < budget && source.Game.State != State.COMPLETE; i++)
                {
                    var owner = source.Controller;
                    var targets = new ICharacter[] { owner.Hero }.Concat(owner.BoardZone.GetAll())
                        .Where(c => !c.IsDead && c.Damage > 0).ToArray();
                    if (targets.Length == 0) break;
                    var target = targets[targets.Length == 1 ? 0 : source.Game.Random.Next(targets.Length)];
                    if (targets.Length > 1) source.Game.OnRandomHappened(true);
                    Heal(source, new[] { target }, 1, alreadyScaled: true);
                    source.Game.ProcessTasks();
                }
            }
            finally { source.Game.TaskQueue.EndEvent(); }
        }

        internal static bool IsConvertedHeal(IPlayable source) => source[ConvertedHeal] != 0;
        internal static bool BeginDamage(IPlayable source)
        {
            bool granted = source is Spell && CardSets.Client.WildEffectHooks.GrantedSpellLifesteal?.Invoke(source) == true;
            if ((source?.HasLifeSteal != true && !granted) || IsConvertedHeal(source)) return false;
            source[LifestealDepth]++; return true;
        }
        internal static void EndDamage(IPlayable source)
        {
            if (source == null || source[LifestealDepth] == 0 || --source[LifestealDepth] != 0) return;
            int amount = source[LifestealTotal];
            source.NativeTags.Remove(LifestealDepth); source.NativeTags.Remove(LifestealTotal);
            if (amount > 0) Lifesteal(source, amount);
        }
        internal static void Lifesteal(IPlayable source, int amount, bool both = false)
        {
            if (amount <= 0 || IsConvertedHeal(source)) return;
            if (source[LifestealDepth] > 0) { source[LifestealTotal] = DamageArithmetic.Add(source[LifestealTotal], amount); return; }
            var game = source.Game;
            // Retail: EffectIndex -1 and no effect card. Left unset, EffectIndex went out as 0, so the client played the card's
            // first trigger effect: Obsidian Statue shot its Deathrattle Shadow Bolt at its own hero on every Lifesteal heal.
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER,
                source.Id, "", -1, 0, effectIndex: -1, triggerKeyword: (int)GameTag.LIFESTEAL));
            try
            {
                var controller = source.Controller;
                // DMF_230 Il'gynoth: while an active Il'gynoth is on the Lifesteal source's board, the Lifesteal
                // amount is dealt to the enemy hero instead of healing the source's controller. ConvertedHeal marks
                // the hit so that damage pass does not re-enter Lifesteal for the same source.
                if (controller.BoardZone.Any(m => m.Card.Id == "DMF_230" && !m.IsSilenced && !m.IsDormant
                        && !m.ToBeDestroyed && m.Health > 0))
                {
                    var enemyHero = controller.Opponent.Hero;
                    if (enemyHero != null && !enemyHero.IsDead)
                    {
                        source[ConvertedHeal] = 1;
                        try { enemyHero.TakeDamage(source, amount); }
                        finally { source.NativeTags.Remove(ConvertedHeal); }
                    }
                }
                else
                {
                    Heal(source, new[] { controller.Hero }, amount);
                    if (both) Heal(source, new[] { controller.Opponent.Hero }, amount,
                        modifiers: controller.Opponent);
                    foreach (var hero in both ? new[] { controller.Hero, controller.Opponent.Hero }
                        : new[] { controller.Hero })
                        if (hero.ToBeDestroyed && hero.Health > 0) hero.ToBeDestroyed = false;
                }
            }
            finally { if (game.History) game.PowerHistory.Add(new PowerHistoryBlockEnd()); }
        }
    }
}
