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
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.SimpleTasks
{
	public class MoveToGraveYard : SimpleTask
	{
        private readonly bool _destroy;
		public MoveToGraveYard(EntityType type, bool destroy = false)
		{
			Type = type;
            _destroy = destroy;
		}

		public EntityType Type { get; set; }

		public override TaskState Process(in Game game, in Controller controller, in IEntity source,
			in IPlayable target,
			in TaskStack stack = null)
		{
			//List<IPlayable> entities = IncludeTask.GetEntities(Type, in controller, source, target, stack?.Playables);
			//entities.ForEach(p =>
			foreach (IPlayable p in IncludeTask.GetEntities(Type, in controller, source, target, stack?.Playables))
			{
                if (p.Card.IsSecret && p.Zone == p.Controller.GraveyardZone) continue;
                if (_destroy && Actions.DrawReplacementRules.DestroyOffboard(p)) continue;
                // GDB_142 无界空宇: a destroyed card (including a Secret destroyed without being revealed) counts;
                // a revealed Secret or a card merely removed to the graveyard does not.
                bool destroyed = _destroy || p.Card.IsSecret && p[GameTag.REVEALED] != 1;
				var souls = p.Card.IsSecret && p[GameTag.REVEALED] == 1
                    ? CardSets.Client.CompleteRevendreth.CaptureSouls(p) : null;
                p.Controller.GraveyardZone.Add(p.Zone.Remove(p));
				if (destroyed)
					CardSets.Client.WildEffectHooks.CardDestroyed?.Invoke(p);
				if (p.Card.IsSecret && p[GameTag.REVEALED] == 1)
				{
					game.TriggerManager.OnSecretRevealedTrigger(p);
                    CardSets.Client.CompleteRevendreth.ReleaseSouls(p, souls);
					// TITANS TTN_088 Starstrung Bow: a friendly Secret triggered (was revealed and left play).
					CardSets.Client.WildEffectHooks.SecretRevealed?.Invoke(p.Controller);
				}
			}
			return TaskState.COMPLETE;
		}
	}
}
