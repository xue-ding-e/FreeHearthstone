using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Model;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.PlayerTasks
{
	public sealed class TradeCardTask : PlayerTask
	{
        private static readonly HashSet<int> UpgradeCounters = new HashSet<int>();
        internal static void RegisterTradeUpgrade(Card card, int amount)
        {
            UpgradeCounters.Add(card.Identity);
            RegisterTradeEffect(card, (_, p) => p[GameTag.TAG_SCRIPT_DATA_NUM_1] += amount);
        }

        internal static void CopyUpgrade(IPlayable source, IPlayable copy)
        {
            if (UpgradeCounters.Contains(source.Card.Identity) && source.Card.IsSameCardAs(copy.Card))
                copy[GameTag.TAG_SCRIPT_DATA_NUM_1] = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
        }

        private static readonly HashSet<int> DiscoverDraws = new HashSet<int>();
        internal static void RegisterDiscoverDraw(Card card) => DiscoverDraws.Add(card.Identity);
        private static readonly SuspendableTask TradeDraw = StateTaskList.Suspendable("trade/discover-draw/v1",
            new SimpleTasks.DiscoverThenContinueTask(DiscoverEntitySource.TradeDeck, DiscoverEntityAction.Draw),
            new SimpleTasks.CustomTask((g, c, source, target, stack) => FinishTrade(c, (IPlayable)source)));

        private static readonly Dictionary<int,string> SpellDiscounts = new Dictionary<int,string>();
        private static readonly Dictionary<int,string> SelfBuffs = new Dictionary<int,string>();
        private static readonly Dictionary<int,Action<Controller,IPlayable>> TradeEffects = new Dictionary<int,Action<Controller,IPlayable>>();
        internal static void RegisterSpellDiscount(Card card,string attachment) => SpellDiscounts.Add(card.AssetId,attachment);
        // "After you Trade this, gain ..." (DED_527 Blacksmithing Hammer): the attachment lands on the traded card.
        internal static void RegisterTradeBuff(Card card,string attachment) => SelfBuffs.Add(card.AssetId,attachment);
        // "After you Trade this, ..." effects that do more than attach an enchantment to the traded card
        // (DED_009 Doggie Biscuit gives a friendly minion Rush; DED_512 Amulet of Undying upgrades its count).
        // The callback runs once per completed trade, after the replacement draw and the traded card's self buff,
        // with the controller and the traded card entity (now back in the deck).
        internal static void RegisterTradeEffect(Card card,Action<Controller,IPlayable> effect) => TradeEffects.Add(card.AssetId,effect);

		private TradeCardTask(Controller controller, IPlayable source)
		{
			PlayerTaskType = PlayerTaskType.TRADE_CARD;
			Game = controller.Game;
			Controller = controller;
			Source = source;
		}

		public static TradeCardTask Any(Controller controller, IPlayable source)
		{
			return new TradeCardTask(controller, source);
		}

		public static bool IsValid(Controller controller, IPlayable source)
		{
			return controller != null && source != null &&
				controller.Game.State == State.RUNNING &&
				controller.Game.Step == Step.MAIN_ACTION &&
				controller.Choice == null &&
				controller.Game.CurrentPlayer == controller && source.Controller == controller &&
				source.Zone == controller.HandZone && source.Card[GameTag.TRADEABLE] == 1 &&
				Cost(source) >= 0 && controller.RemainingMana >= Cost(source) && controller.DeckZone.Count > 0;
		}

		private static int Cost(IPlayable source) =>
			source.Card.Tags.TryGetValue(GameTag.DECK_ACTION_COST, out int cost) ? cost : 1;

		public override bool Process()
		{
			if (!IsValid(Controller, Source))
				return false;

			IPlayable replacement = Controller.DeckZone.TopCard;
			if (Game.History)
				Game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.DECK_ACTION, Source.Id, "", 0, 0));

			int cost = Cost(Source);
			int temporary = Math.Min(Controller.TemporaryMana, cost);
			Controller.TemporaryMana -= temporary;
			Controller.UsedMana += cost - temporary;
			Controller.TotalManaSpentThisGame += cost;
            Game.Facts.Paid(Controller,Source,cost,action:SabberStoneCore.Model.HistoryPaymentKind.Trade);
			Source[GameTag.IS_USING_TRADE_OPTION] = 1;
			if (Game.History)
				Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(Source.Id, GameTag.IS_USING_TRADE_OPTION, 1));
			if (Game.History)
				Game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(Source));
			using (Controller.Game.Facts.Shuffle(0))
				Controller.DeckZone.AddAtRandomPosition(Controller.HandZone.RemoveForTrade(Source));
			if (Game.History)
				Game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(Source));
			Source[GameTag.IS_USING_TRADE_OPTION] = 0;
			if (Game.History)
				Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(Source.Id, GameTag.IS_USING_TRADE_OPTION, 0));
			CardSets.Client.WildEffectHooks.CardTraded?.Invoke(Source);
            QuestRules.SettleHandCountChanges(Controller);
            if (DiscoverDraws.Count != 0 && Controller.BoardZone.Interactable.Any(m =>
                !m.IsSilenced && !m.ToBeDestroyed && DiscoverDraws.Contains(m.Card.Identity)))
                TradeDraw.Process(Game, Controller, Source, null);
            else
            {
                Generic.Draw(Controller, Controller.DeckZone.ToList().IndexOf(replacement));
                FinishTrade(Controller, Source);
            }
            if (Game.History) Game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            return true;
        }

        private static void FinishTrade(Controller owner, IPlayable source)
        {
            var game = owner.Game;
            int effectDbf = Loader.ConstructedIds.EffectDbf(source.Card.AssetId);
            if (SpellDiscounts.TryGetValue(effectDbf, out string buff))
            {
                var spells = owner.HandZone.Where(card => card is Spell).ToArray();
                if (spells.Length > 1) game.OnRandomHappened(true);
                if (spells.Length > 0) Generic.AddEnchantmentBlock(game, Cards.FromId(buff), source,
                    spells.Length == 1 ? spells[0] : spells[game.Random.Next(spells.Length)]);
            }
            if (SelfBuffs.TryGetValue(effectDbf, out string tradeBuff))
                Generic.AddEnchantmentBlock(game, Cards.FromId(tradeBuff), source, source);
            if (TradeEffects.TryGetValue(effectDbf, out var tradeEffect))
                tradeEffect(owner, source);
			// The draw can summon (Eredar Deceptor's Felbat). "After you summon" triggers such as Collapsing Star's refresh
			// fire in the cleanup step, as after any other action, and so do deaths.
            game.DeathProcessingAndAuraUpdate();
		}

		public override string FullPrint()
		{
			return $"TradeCardTask => [{Controller.Name}] trade {Source}";
		}
	}
}
