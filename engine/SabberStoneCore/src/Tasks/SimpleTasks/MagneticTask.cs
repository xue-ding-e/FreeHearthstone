#region copyright
// SabberStone, Hearthstone Simulator in C# .NET Core
// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
//
// SabberStone is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as
// published by the Free Software Foundation, either version 3 of the
// License.
// SabberStone is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
#endregion
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Tasks.SimpleTasks
{
	public class MagneticTask : SimpleTask
	{
		internal static bool CanAttach(Minion source) => source.Card.Modular && source.Power?.PowerTask is MagneticTask
			&& source.Controller.BoardZone.AnyInteractable(m => IsHost(source, m));

		internal static Minion HostAt(Minion source, int slot)
		{
			var board = source.Controller.BoardZone;
			return source.Card.Modular && slot >= 0 && slot < board.SlotCount
				&& board.GetSlot(slot) is Minion host && IsHost(source, host) ? host : null;
		}

		private static bool IsMech(Minion minion) => !minion.Untouchable && !minion.ToBeDestroyed
			&& minion.IsRace(Race.MECHANICAL);

		// Printed tag 2859 names an extra race a Magnetic minion may attach to besides Mechs (TTN_087 Absorbent
		// Parasite: 20 = Beast; DEEP_015 Prosthetic Hand: 11 = Undead). Only the source's own printed tag counts.
		private const GameTag ExtraHostRace = (GameTag)2859;

		private static bool IsHost(Minion source, Minion host) => IsMech(host)
			|| source.Card[ExtraHostRace] > 0 && host.IsRace((Race)source.Card[ExtraHostRace])
				&& !host.Untouchable && !host.ToBeDestroyed;

		// Printed tag 2787 names the dbfId of the enchantment a Magnetic minion merges into its host (for example
		// TTN_719t..t7 use the shared 火花机器人 actors TTN_719e..e7, and TTN_730t uses TTN_730e2). Older Boomsday
		// printings that do not carry the tag keep the <cardId>e naming convention.
		private const GameTag MagneticEnchantmentId = (GameTag)2787;

		internal static Card MagneticEnchantment(Card magnetic)
		{
			int dbf = magnetic[MagneticEnchantmentId];
			// An equivalent printing keeps its own physical ID but shares the
			// original script's attachment. Do not guess a CORE_ token.
			var attachment = dbf == 0
				? Cards.FromId(Loader.ConstructedIds.EffectId(magnetic.Id) + "e")
				: Cards.FromAssetId(dbf);
			return attachment?.Type == CardType.ENCHANTMENT ? attachment
				: throw new System.InvalidOperationException("Missing magnetic enchantment for " + magnetic.Id);
		}

		public override TaskState Process(in Game game, in Controller controller, in IEntity source,
			in IPlayable target,
			in TaskStack stack = null)
		{
			var s = (Minion) source;

			if (s == null || !s.Card.Modular)
			{
				game.Log(LogLevel.ERROR, BlockType.POWER, "Magnetic", $"{source}'s not a Magnetic Minion");
				return TaskState.STOP;
			}

			var host = HostAt(s, s.ZonePosition + 1);
			if (host == null) return TaskState.STOP;
			Attach(game, s, host);
			return TaskState.COMPLETE;
		}

		internal static void Attach(Game game, Minion s, Minion t)
		{
			if (game.History)
				s[GameTag.TAG_SCRIPT_DATA_NUM_1] = t.Id;

			Generic.AddEnchantmentBlock(game, game.MatchCard(MagneticEnchantment(s.Card)), s, t, s.AttackDamage,
				s.BaseHealth, 0);

			// Aggregate triggers
			if (s.Power.Trigger != null)
			{
				if (t.ActivatedTrigger != null)
				{
					var aggregatedTrigger = new MultiTrigger(t.ActivatedTrigger, s.Power.Trigger);
					t.ActivatedTrigger.Remove();
					t.ActivatedTrigger = null;
					aggregatedTrigger.Activate(t);
				}
				else
				{
					s.Power.Trigger.Activate(t);
				}
			}

			// Tag 871 ??
			// Tag 1037 ??

			// TITANS "Whenever you Magnetize a minion" listeners (TTN_732 Invent-o-matic): the host has received the
			// merge actor and aggregated triggers; notify before the source leaves the board for SETASIDE.
			WildEffectHooks.Magnetized?.Invoke(s.Controller, t);

			// Moves source to Setaside
			if (s.Zone != null) s.Zone.Remove(s);
			s.Controller.SetasideZone.Add(s);
		}
	}
}
