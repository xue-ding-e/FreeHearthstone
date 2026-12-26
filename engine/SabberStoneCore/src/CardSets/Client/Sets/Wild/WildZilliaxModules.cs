using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Enums;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// 奇利亚斯豪华版3000型 (TOY_330, Zilliax Deluxe 3000) and its eight build-a-deck Modules plus eight Art Pieces,
    /// from the pinned 37.2.0.258741 catalog (set 1897 Whizbang's Workshop, dbf 102983).
    ///
    /// Deckbuilding: the main deck holds the collectible 0-cost 0/0 Legendary Mechanical TOY_330 and the sideboard holds
    /// exactly three picks: two distinct Modules (tag 3377) and one cosmetic Art Piece (tag 3376, t5..t12). At game
    /// setup <see cref="ZilliaxRules.ComposeDeckCard"/> replaces each main-deck TOY_330 with a combined card definition
    /// whose Cost, Attack and Health are the sums of the two Modules and whose Power layers both Modules' effects:
    ///   递归模块  (TOY_330t92, 1 mana 1/1): Deathrattle: Shuffle this into your deck.
    ///   失控模块  (TOY_330t93, 2 mana 4/4): At the end of your turn, deal 3 damage to your hero.
    ///   能量模块  (TOY_330t94, 2 mana 1/3): At the start of your turn, double this minion's Attack.
    ///   输能模块  (TOY_330t95, 3 mana 2/2): Your other minions have +1 Attack.
    ///   病毒模块  (TOY_330t96, 4 mana 2/5): Elusive, Poisonous.
    ///   复制模块  (TOY_330t97, 4 mana 3/3): Battlecry: Summon a copy of this.
    ///   计数模块  (TOY_330t98, 4 mana 1/3): Costs (1) less for each friendly minion.
    ///   完美模块  (TOY_330t99, 5 mana 3/2): Divine Shield, Taunt, Lifesteal, Rush.
    /// The Art Piece is purely cosmetic and has no gameplay effect. Each Module is implemented as a real standalone
    /// effect too (its Power), and the assembled card reuses those shared task/trigger/aura objects so snapshots and
    /// clones keep resolving them through the installed definition recipes. Registered by <see cref="WildModules"/>.
    /// </summary>
    internal static class WildZilliaxModules
    {
        internal const int MainDbfId = 102983;
        internal const string MainId = "TOY_330";

        internal const string RecursiveModule = "TOY_330t92", HaywireModule = "TOY_330t93", PowerModule = "TOY_330t94",
            PylonModule = "TOY_330t95", VirusModule = "TOY_330t96", TwinModule = "TOY_330t97",
            TickingModule = "TOY_330t98", PerfectModule = "TOY_330t99";
        internal const string PowerEnchantment = "TOY_330t94e", PylonEnchantment = "TOY_330t95e1";

        internal static readonly string[] ArtPieces =
            { "TOY_330t5", "TOY_330t6", "TOY_330t7", "TOY_330t8", "TOY_330t9", "TOY_330t10", "TOY_330t11", "TOY_330t12" };
        internal static readonly string[] Modules =
            { RecursiveModule, HaywireModule, PowerModule, PylonModule, VirusModule, TwinModule, TickingModule, PerfectModule };

        // Shared effect recipes. The assembled card reuses these exact instances and delegates, so the snapshot codec
        // resolves every callback against the canonical Module definitions in Cards.All.
        internal static readonly ISimpleTask RecursiveDeathrattle = new CustomTask(ShuffleSelfIntoDeck);
        internal static readonly ISimpleTask TwinBattlecry = new SummonCopyTask(EntityType.SOURCE);
        internal static readonly Trigger HaywireTrigger = new Trigger(TriggerType.TURN_END)
        {
            SingleTask = new DamageTask(3, EntityType.HERO)
        };
        internal static readonly Trigger PowerTrigger = new Trigger(TriggerType.TURN_START)
        {
            SingleTask = new AddEnchantmentTask(PowerEnchantment, EntityType.SOURCE)
        };
        internal static readonly Aura PylonAura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, PylonEnchantment);
        // "Costs (1) less for each friendly minion": counts live friendly minions while the card sits in the hand.
        // AdaptiveCostEffect is activated by HandZone.Add (single aura) or, combined with Pylon's aura, by
        // GeneratedDefinitionRules.ActivateHandAuras (MultiAura).
        internal static readonly AdaptiveCostEffect TickingAura =
            new AdaptiveCostEffect(p => p.Controller.BoardZone.CountInteractable());

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(MainDbfId, MainId, ConfigureMain);

            // [TOY_330t92] 递归模块 (Recursive Module) — 1-mana 1/1 Legendary Mechanical minion.
            // Deathrattle: Shuffle this into your deck. For the combined Zilliax this is a fresh copy of the assembled
            // card (same two Modules, printed combined stats, no buffs/enchantments), so a redraw is still assembled.
            Add(register, 104944, RecursiveModule, "Recursive Module", 1, 1, 1, card =>
                card.Power = new Power { DeathrattleTask = RecursiveDeathrattle });
            // [TOY_330t93] 失控模块 (Haywire Module) — 2-mana 4/4. At the end of your turn, deal 3 damage to your hero.
            Add(register, 104945, HaywireModule, "Haywire Module", 2, 4, 4, card =>
                card.Power = new Power { Trigger = HaywireTrigger });
            // [TOY_330t94] 能量模块 (Power Module) — 2-mana 1/3. At the start of your turn, double this minion's Attack.
            // The official token TOY_330t94e "Doubled Attack." is a permanent ATK x2 enchantment (Linecracker's TRL_528e
            // precedent); each start-of-turn trigger stacks another doubling and Silence strips all of them.
            Add(register, 104946, PowerModule, "Power Module", 2, 1, 3, card =>
                card.Power = new Power { Trigger = PowerTrigger });
            // [TOY_330t95] 输能模块 (Pylon Module) — 3-mana 2/2. Your other minions have +1 Attack.
            // A BOARD_EXCEPT_SOURCE aura granting +1 Attack through the official Pylon's Unity enchantment token.
            Add(register, 104947, PylonModule, "Pylon Module", 3, 2, 2, card =>
                card.Power = new Power { Aura = PylonAura });
            // [TOY_330t96] 病毒模块 (Virus Module) — 4-mana 2/5. Elusive, Poisonous (printed keywords only).
            Add(register, 104948, VirusModule, "Virus Module", 4, 2, 5, card =>
            {
                if (!card.Poisonous || card[GameTag.POISONOUS] != 1 || !card.CantBeTargetedBySpells || card[(GameTag)1211] != 1)
                    throw new InvalidOperationException("Unexpected printed keywords: " + card.Id);
                card.Power = null;
            });
            // [TOY_330t97] 复制模块 (Twin Module) — 4-mana 3/3. Battlecry: Summon a copy of this.
            // SummonCopyTask copies the assembled minion's current definition, stats, enchantments and ongoing aura, so
            // the copy keeps both Modules (its own future triggers, Deathrattle and Battlecry included).
            Add(register, 104949, TwinModule, "Twin Module", 4, 3, 3, card =>
                card.Power = new Power { PowerTask = TwinBattlecry });
            // [TOY_330t98] 计数模块 (Ticking Module) — 4-mana 1/3. Costs (1) less for each friendly minion.
            // The combined card's printed Cost is the sum of both Modules; this adaptive aura reduces it in hand by
            // the number of friendly minions (the cost manager floors the final cost at zero).
            Add(register, 104950, TickingModule, "Ticking Module", 4, 1, 3, card =>
                card.Power = new Power { Aura = TickingAura });
            // [TOY_330t99] 完美模块 (Perfect Module) — 5-mana 3/2. Divine Shield, Taunt, Lifesteal, Rush (printed keywords).
            Add(register, 104951, PerfectModule, "Perfect Module", 5, 3, 2, card =>
            {
                if (!card.DivineShield || !card.Taunt || !card.LifeSteal || !card.Rush)
                    throw new InvalidOperationException("Unexpected printed keywords: " + card.Id);
                card.Power = null;
            });

            // Official enchantment tokens used by the Module scripts above.
            AddToken(register, 104952, PowerEnchantment, "Power Module", card =>
                card.Power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.MUL, 2)) });
            AddToken(register, 108850, PylonEnchantment, "Pylon's Unity", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            // [TOY_330t5..t12] 奇利亚斯豪华版3000型 art pieces: 0-mana 0/0 Legendary Mechanical tokens, purely cosmetic.
            // Deckbuilding admits any of these eight; none has a gameplay effect or a Power.
            int[] artDbfs = { 110440, 110441, 110442, 110443, 110444, 110445, 110446, 112530 };
            for (int i = 0; i < ArtPieces.Length; i++)
            {
                string art = ArtPieces[i];
                int dbf = artDbfs[i];
                register(dbf, art, card =>
                {
                    if (card.AssetId != dbf || card.Type != CardType.MINION || card.Cost != 0 || card.ATK != 0
                        || card.Health != 0 || card.Collectible || card[(GameTag)3376] != 1 || card[(GameTag)3377] != 0)
                        throw new InvalidOperationException("Unexpected printed Art Piece: " + card.Id);
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                });
            }
        }

        private static void ConfigureMain(Card card)
        {
            // The collectible main-deck entry stays 0 mana 0/0. Its sideboard configuration is baked into a fresh
            // combined definition per game by ZilliaxRules at setup; the base definition has no standalone Power so a
            // bare, unconfigured TOY_330 is never silently treated as a working Zilliax.
            if (card.Type != CardType.MINION || card.Cost != 0 || card.ATK != 0 || card.Health != 0
                || !card.Collectible || card[GameTag.ELITE] != 1 || card[(GameTag)2931] != 3
                || card[(GameTag)3376] != 0 || card[(GameTag)3377] != 0)
                throw new InvalidOperationException("Unexpected printed card: " + card.Id);
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        private static void Add(Action<int, string, Action<Card>> register, int dbf, string id, string name,
            int cost, int attack, int health, Action<Card> configure)
        {
            register(dbf, id, card =>
            {
                if (card.AssetId != dbf || card.Name != name || card.Type != CardType.MINION
                    || card.Cost != cost || card.ATK != attack || card.Health != health
                    || card.Collectible || card[(GameTag)3377] != 1 || card[(GameTag)3376] != 0)
                    throw new InvalidOperationException("Unexpected printed Module: " + id);
                configure(card);
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            });
        }

        private static void AddToken(Action<int, string, Action<Card>> register, int dbf, string id, string name, Action<Card> configure)
        {
            register(dbf, id, card =>
            {
                if (card.AssetId != dbf || card.Name != name || card.Type != CardType.ENCHANTMENT || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed Enchantment: " + id);
                configure(card);
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            });
        }

        // Recursive Module: shuffle a fresh copy of this minion's current card definition (for the assembled Zilliax,
        // the combined card with the same two Modules) into the controller's deck. Buffs, damage and Silence do not
        // travel; the card is printed again from its definition. A full deck sends the copy to the graveyard.
        private static void ShuffleSelfIntoDeck(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable played) || played.Card == null) return;
            IPlayable copy = Entity.FromCard(controller, played.Card);
            if (!Generic.ShuffleIntoDeck(controller, source, copy))
                controller.GraveyardZone.Add(copy);
        }
    }
}
