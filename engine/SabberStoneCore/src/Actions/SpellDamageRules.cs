using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
namespace SabberStoneCore.Actions
{
    public static class SpellDamageRules
    {
        internal const GameTag DoubleSpellDamageToMinions = (GameTag)31372;
        // BAR_048 Bru'kan: "Nature Spell Damage +3." A controller aura adds +3 to this private controller-aura tag
        // (ControllerAuraEffects._natureSpellPower); Bonus adds it only to spells with the Nature school (4), so
        // Fire/Frost/Holy/Shadow/Fel/Arcane spells are unaffected and CurrentSpellPower stays generic Spell Damage.
        internal const GameTag NatureSpellDamageBonus = (GameTag)31520;

        // Dormant minions retain their printed keyword, but contribute only after waking.
        internal static int MinionSpellPower(Minion minion) => minion.Untouchable ? 0 : minion.SpellPower;

        // Mo'arg Artificer (BT_733): all minions take double damage from spells — one doubling per
        // interactable Mo'arg Artificer on either board, after the Spell Damage bonus and before
        // Lifesteal (Character.TakeDamage calls this before the damage facts are recorded). Heroes are
        // unaffected; dead, dormant and silenced bodies never feed the count.
        internal static int CountMoargArtificers(Game game) =>
            game.Player1.BoardZone.CountInteractable(IsMoargArtificer)
            + game.Player2.BoardZone.CountInteractable(IsMoargArtificer);

        private static bool IsMoargArtificer(Minion minion) =>
            !minion.IsDead && !minion.IsSilenced && minion.Card[DoubleSpellDamageToMinions] != 0;

        // RLK_115 / LEG_RLK_115 Repulsive Gargantuan: "Enemy characters can't be healed." A live, unsilenced,
        // interactable Gargantuan stops every heal on characters controlled by its controller's opponent — heroes
        // and minions alike — before the heal is recorded. Lifesteal is a heal too and obeys the same lock.
        private static bool IsRepulsiveGargantuan(Minion minion) =>
            !minion.IsDead && !minion.IsSilenced && (minion.Card.Id == "RLK_115" || minion.Card.Id == "LEG_RLK_115");

        public static bool PreventsHealing(ICharacter target) =>
            target != null && (target is Hero
                && (target.Controller.Opponent.AppliedEnchantments?.Any(e => e.Card.Id == "TLC_250e") ?? false)
                || target.Controller?.Opponent?.BoardZone.AnyInteractable(IsRepulsiveGargantuan) == true);

        public static int Bonus(IPlayable source)
        {
            if (source is not Spell spell)
            {
                // GDB_854 Uluu, the Everdrifter: the Choose One effects it gained run with Uluu as their source and are
                // not affected by Spell Damage (official patch 31.2 bug fix).
                if (source[SpaceLastRules.UluuChoices] != 0) return 0;
                return source.Controller.CurrentSpellPower;
            }
            int bonus = DamageArithmetic.Double(
                DamageArithmetic.Add(source.Controller.CurrentSpellPower, source[GameTag.SPELLPOWER]),
                (spell.ReceveivesDoubleSpellDamage ? 1 : 0)
                + (CardSets.Client.WildEffectHooks.DoubleSpellDamageBonus?.Invoke(source.Controller) == true ? 1 : 0));
            // BAR_048 Bru'kan adds controller-level Nature Spell Damage after the generic Spell Damage bonus doubling.
            if (spell.Card[GameTag.SPELL_SCHOOL] == 4)
                bonus = DamageArithmetic.Add(bonus, source.Controller[NatureSpellDamageBonus]);
            // SPACE GDB_304 Saruun: "Fire Spell Damage +1" on friendly minions in play adds only to Fire spells (school 2).
            // The Wild batch scans the board for the printed GDB_304e "Heat of Saruun" attachments; generic Spell Damage
            // and its doublings above stay untouched, and non-Fire spells never see the bonus.
            if (spell.Card[GameTag.SPELL_SCHOOL] == 2)
                bonus = DamageArithmetic.Add(bonus,
                    CardSets.Client.WildEffectHooks.FireSpellDamageBonus?.Invoke(source.Controller) ?? 0);
            return bonus;
        }
        public static int Amount(IPlayable source, int amount) => DamageArithmetic.Double(DamageArithmetic.Add(amount, Bonus(source)),
            source.Controller.ControllerAuraEffects[GameTag.SPELLPOWER_DOUBLE]);
    }
}
