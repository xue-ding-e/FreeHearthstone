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
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.SimpleTasks
{
	public class CastRandomSpellTask : SimpleTask
	{
		private readonly Func<Card, bool> _condition;
		private readonly bool _phaseShift;
		private readonly ICharacter _preferredTarget;

		public CastRandomSpellTask(Func<Card, bool> condition = null, bool phaseShift = true, ICharacter preferredTarget = null)
		{
			_condition = condition;
			_phaseShift = phaseShift;
			_preferredTarget = preferredTarget;
		}

		public override TaskState Process(in Game game, in Controller controller, in IEntity source,
			in IPlayable target,
			in TaskStack stack = null)
		{
            if (target is BoardObject) return TaskState.STOP;
			// Uncached: the old process cache ignored format, and a conditional cache hit fell through
			// to the unconditional pool.
			// The match's pool (legacy replays keep the frozen list).
			var pool = Cards.RandomPool(game, PoolDestination.Other, source, controller);
			Card[] cards = (Card[])pool.WithoutSource(pool.All
				.Where(card => card.Type == CardType.SPELL && (_condition?.Invoke(card) ?? (!pool.Legacy || !card.IsQuest)))
				.ToArray(), source);
			if (!pool.Legacy && cards.Length == 0) return TaskState.STOP;

			Controller c = source.Controller;
			Util.DeepCloneableRandom rnd = game.Random;

			Card randCard;
			do
			{
				randCard = cards[rnd.Next(cards.Length)];
			} while (!randCard.Implemented || randCard.HideStat);

			game.OnRandomHappened(true);

			Spell spellToCast = (Spell) target ?? (Spell) Entity.FromCard(c, randCard);

			game.Log(LogLevel.INFO, BlockType.POWER, "CastRandomSpellTask",
				!game.Logging ? "" : $"{source} casted {c.Name}'s {spellToCast}.");

            int randChooseOne;
            ICharacter randTarget;
            if (spellToCast.ChooseOne)
            {
                randChooseOne = rnd.Next(1, spellToCast.ChooseOnePlayables.Length + 1);
                var profile = Generic.SpellTargetingProfile(spellToCast, randChooseOne);
                var legal = profile.ValidPlayTargets.Where(profile.IsValidPlayTarget).ToArray();
                // TITANS TTN_090 Prison of Yogg-Saron: prefer the chosen character when it is a legal target.
                randTarget = _preferredTarget != null && Array.IndexOf(legal, _preferredTarget) >= 0
                    ? _preferredTarget
                    : legal.Length == 0 ? null : legal[rnd.Next(legal.Length)];
                if (randTarget != null) spellToCast.CardTarget = randTarget.Id;
            }
            else
            {
                // Preserve legacy RNG order for existing non-mode random casts.
                randTarget = IsLegalPreferredTarget(spellToCast, _preferredTarget)
                    ? _preferredTarget
                    : spellToCast.GetRandomValidTarget();
                if (_preferredTarget != null && ReferenceEquals(randTarget, _preferredTarget))
                    spellToCast.CardTarget = randTarget.Id;
                randChooseOne = spellToCast.IsSecret && c.SecretZone.IsFull ? 0 : rnd.Next(1, 3);
            }

			Choice choiceTemp = c.Choice;
			c.Choice = null;

			game.TaskQueue.StartEvent();
			Generic.CastSpell.Invoke(c, game, spellToCast, randTarget, randChooseOne);
			// forced death processing & AA (Yogg)
			if (_phaseShift)
				game.DeathProcessingAndAuraUpdate();
			game.TaskQueue.EndEvent();


			//game.TaskQueue.Execute(spellToCast.Power.PowerTask, source.Controller, spellToCast, randTarget, randChooseOne);
			//game.DeathProcessingAndAuraUpdate();

			while (c.Choice != null)
			{
				game.TaskQueue.StartEvent();
				Generic.ChoicePick.Invoke(c, game, c.Choice.Choices.Choose(game.Random));
				game.ProcessTasks();
				game.TaskQueue.EndEvent();
				game.DeathProcessingAndAuraUpdate();
			}

			c.Choice = choiceTemp;

			return TaskState.COMPLETE;
		}

		// TITANS TTN_090 Prison of Yogg-Saron: the chosen character is used as the target only while it is still a
		// living, targetable board character for this spell; otherwise the normal random selection runs.
		private static bool IsLegalPreferredTarget(Playable spell, ICharacter preferred)
		{
			if (preferred == null || preferred.Game != spell.Game || preferred.ToBeDestroyed) return false;
			if (preferred is Minion minion && (minion.IsDead || minion.Zone != minion.Controller.BoardZone)) return false;
			if (preferred is Hero hero && hero.Health <= 0) return false;
			return spell.TargetingRequirements(preferred);
		}
	}
}
