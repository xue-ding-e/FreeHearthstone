using System;
using System.Collections.Generic;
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
    /// <summary>
    /// Mixed-feedback sample and mech-paladin tail batch from the pinned 37.2.0.258741 catalog:
    ///   戏水雏龙 (WW_819, Splish-Splash Whelp), 沙漠巢母 (WW_826, Desert Nestmatron) and
    ///   破碎映像 (DEEP_025, Shattered Reflections).
    /// 沉睡者伊瑟拉 (LEG_CS3_033, Ysera the Dreamer) and the five Dream tokens are already
    /// scripted by <see cref="WildLegacyDragons"/> and Shaladrassil; they are verified, not re-registered here.
    /// 恶火 (SC_412, Hellion) and 恶蝠 (SC_412t, Hellbat) are implemented by the shared Starship batch
    /// (Actions.StarshipRules + WildStarshipPaladin); this module keeps only the WW_819/WW_826/DEEP_025 scripts.
    /// Registered by <see cref="WildModules"/> as Wild effect modules; newer cards stay out of the frozen
    /// legacy random pools.
    /// </summary>
    internal static class WildSampleTailC
    {
        private const int WildWest = 1892;

        internal const string WhelpId = "WW_819";
        internal const string NestmatronId = "WW_826";
        internal const string ReflectionsId = "DEEP_025";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    configure?.Invoke(card);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                });
            }

            // [WW_819] 戏水雏龙 (Splish-Splash Whelp) — 2-mana 2/1 DRAGON, Druid Rare minion.
            // Battlecry: If you're holding a Dragon, gain an empty Mana Crystal.
            // "Holding a Dragon" is the shared LegacyPoweredUpRules.HoldingDragon check (any other Dragon
            // minion in hand; dual-type and all-type cards count through Card.IsRace). The played Whelp is
            // already on the battlefield, so it can never satisfy its own condition. An empty crystal raises
            // maximum Mana by one and immediately spends the new crystal (ManaCrystalEmptyTask(1), the
            // Wild Growth/Breath of Dreams rule): available Mana is unchanged, and at 10 crystals nothing
            // is gained (no Excess Mana for a plain empty-crystal gain).
            Add(101051, WhelpId, card =>
            {
                if (card.Name != "Splish-Splash Whelp" || card.AssetId != 101051 || card.Type != CardType.MINION ||
                    card.Class != CardClass.DRUID || card.Cost != 2 || card.ATK != 2 || card.Health != 1 ||
                    card.Rarity != Rarity.RARE || (int)card.Set != WildWest || !card.Collectible ||
                    !card.IsRace(Race.DRAGON) || card[GameTag.BATTLECRY] != 1)
                    throw new InvalidOperationException("Unexpected printed card: WW_819");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is IPlayable holder && LegacyPoweredUpRules.HoldingDragon(holder))
                            new ManaCrystalEmptyTask(1).Process(g, c, s, t, stack);
                    })
                };
            });

            // [WW_826] 沙漠巢母 (Desert Nestmatron) — 4-mana 3/5 DRAGON, Druid Rare minion. Taunt.
            // Battlecry: If you're holding a Dragon, refresh 4 Mana Crystals.
            // Taunt is the printed TAUNT tag. "Refresh 4 Mana Crystals" restores up to four spent crystals
            // through the shared EffectContext.RefreshMana rule (UsedMana reduced by four, floored at zero):
            // it never raises maximum Mana, never refreshes more than was spent, and never unlocks Overloaded
            // crystals. The held-Dragon check is the same shared helper as WW_819.
            Add(101978, NestmatronId, card =>
            {
                if (card.Name != "Desert Nestmatron" || card.AssetId != 101978 || card.Type != CardType.MINION ||
                    card.Class != CardClass.DRUID || card.Cost != 4 || card.ATK != 3 || card.Health != 5 ||
                    card.Rarity != Rarity.RARE || (int)card.Set != WildWest || !card.Collectible ||
                    !card.IsRace(Race.DRAGON) || card[GameTag.BATTLECRY] != 1 || card[GameTag.TAUNT] != 1)
                    throw new InvalidOperationException("Unexpected printed card: WW_826");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is IPlayable holder && LegacyPoweredUpRules.HoldingDragon(holder))
                            new EffectContext(g, c.Id, s.Id, stack: stack).RefreshMana(4);
                    })
                };
            });

            // [DEEP_025] 破碎映像 (Shattered Reflections) — 5-mana Priest Rare spell, dual-class Druid/Priest.
            // Choose a minion. Add a copy to your hand, deck, and battlefield.
            // Any minion (friendly or enemy) that a spell may legally target can be chosen; the copies always
            // belong to this spell's controller, even when the chosen minion is an enemy. Each copy is a new,
            // independent entity and the original is left untouched. Copies follow the pinned Generic.Copy
            // zone rules (Zola/Baleful Banker): going backwards from the battlefield to the hand or deck yields
            // a fresh printed card (printed stats, Deathrattle and other keywords; battlefield buffs, damage,
            // Silence and cost changes are not carried), while the battlefield copy is an exact board-state
            // copy (current Attack/Health, damage, Silence, Freeze and attachments) summoned on this side.
            // A full hand burns the hand copy only, a full deck suppresses only the deck copy, and a full
            // board suppresses only the summon; the other destinations still resolve.
            Add(102423, ReflectionsId, card =>
            {
                if (card.Name != "Shattered Reflections" || card.AssetId != 102423 || card.Type != CardType.SPELL ||
                    card.Cost != 5 || card.Class != CardClass.PRIEST || card.Rarity != Rarity.RARE ||
                    (int)card.Set != WildWest || !card.Collectible ||
                    card[GameTag.MULTIPLE_CLASSES] != 34 || card[GameTag.SPELL_SCHOOL] != 0)
                    throw new InvalidOperationException("Unexpected printed card: DEEP_025");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(ShatteredReflections) };
            });
        }

        // ---------------------------------------------------------------- DEEP_025 破碎映像

        private static void ShatteredReflections(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is not Minion chosen || chosen.IsDead || chosen.Zone?.Type != Zone.PLAY) return;
            if (source is not IPlayable spell) return;

            // Hand: a fresh printed card. Generic.Copy goes through AddHandPhase, so a copy that arrives at a
            // full hand is burned to the graveyard (and reported as burned) like any other added card.
            Generic.Copy(controller, spell, chosen, Zone.HAND);

            // Deck: a fresh printed card shuffled into the controller's own deck. ShuffleIntoDeck refuses a
            // full 99-card deck, so skip it there instead of leaving an unzoned entity behind.
            if (!controller.DeckZone.IsFull)
                Generic.Copy(controller, spell, chosen, Zone.DECK);

            // Battlefield: exact current board state, summoned under this spell's controller even when the
            // chosen minion is an enemy. SummonBlock runs after the copied state and attachments are in place,
            // so summon triggers observe the completed copy. A full board keeps the other two copies.
            if (!controller.BoardZone.IsFull)
                Generic.Copy(controller, spell, chosen, Zone.PLAY, preserveBoardMinionState: true);
        }
    }
}
