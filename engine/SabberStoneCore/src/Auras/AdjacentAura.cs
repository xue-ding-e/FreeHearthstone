using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
// ReSharper disable ObjectCreationAsStatement

namespace SabberStoneCore.Auras
{
	public class AdjacentAura : IAura
	{
		private Minion _left;
		private Minion _right;
		private bool _toBeRemoved;

		private readonly IEffect[] _effects;
		// Asymmetric positional auras (TTN_862 Argus: the left neighbour gets Rush, the right neighbour Lifesteal):
		// when present these arrays replace _effects for the corresponding side. Symmetric auras keep both pointing at
		// _effects, so every existing consumer behaves exactly as before.
		private readonly IEffect[] _leftEffects;
		private readonly IEffect[] _rightEffects;
        private readonly GameTag? _attackAmountTag;
		private readonly Minion _owner; 
		private readonly BoardZone _board;
		private readonly bool _history;

		public readonly Card EnchantmentCard;

		IPlayable IAura.Owner => _owner;
		public bool BoardChanged { get; set; }


		public AdjacentAura(params IEffect[] effects)
		{
			_effects = effects;
			_leftEffects = effects;
			_rightEffects = effects;
		}

		/// <summary>A positional aura with different effects for the left and right neighbour.</summary>
		public AdjacentAura(IEffect[] leftEffects, IEffect[] rightEffects)
		{
			_effects = System.Array.Empty<IEffect>();
			_leftEffects = leftEffects ?? System.Array.Empty<IEffect>();
			_rightEffects = rightEffects ?? System.Array.Empty<IEffect>();
		}

		/// <summary>Snapshot a source-owned attack magnitude when the aura activates.</summary>
        public AdjacentAura(GameTag attackAmountTag) { _attackAmountTag = attackAmountTag; }

        public AdjacentAura(string enchantmentId)
		{
			EnchantmentCard = Cards.FromId(enchantmentId);
			//_effects = EnchantmentCard.Power.Enchant.Effects;
		}

		private AdjacentAura(AdjacentAura prototype, Minion owner, bool cloning) : this()
		{
			EnchantmentCard = prototype.EnchantmentCard;
			_attackAmountTag = prototype._attackAmountTag;
			_effects = _attackAmountTag.HasValue && !cloning
                ? new IEffect[] { Effects.Attack_N(owner[_attackAmountTag.Value]) }
                : prototype._effects ?? EnchantmentCard.Power.Enchant.Effects;
			_leftEffects = prototype._leftEffects ?? _effects;
			_rightEffects = prototype._rightEffects ?? _effects;
			_owner = owner;
			_history = owner.Game.History;
			owner.OngoingEffect = this;
			owner.Game.Auras.Add(this);
			_board = owner.Controller.BoardZone;
			_board.AdjacentAuras.Add(this);

			if (cloning)
			{
				if (prototype._left != null)
					_left = (Minion)owner.Game.IdEntityDic[prototype._left.Id];
				if (prototype._right != null)
					_right = (Minion)owner.Game.IdEntityDic[prototype._right.Id];
			}
		}

		public void Update()
		{
			if (_toBeRemoved)
			{
				if (_left != null)
					DeApply(_left, toLeft: true);
				if (_right != null)
					DeApply(_right, toLeft: false);
				_left = null;
				_right = null;
				_board.AdjacentAuras.Remove(this);
				_owner.OngoingEffect = null;
				_owner.Game.Auras.Remove(this);
				return;
			}

			if (!BoardChanged) return;

			int pos = _owner.ZonePosition;

			// Check left-side
			if (_left != null)
			{
				if (_left.Zone?.Type != Zone.PLAY || _left.ZonePosition != pos - 1)
				{
					DeApply(_left, toLeft: true);
					_left = null;
				}
			}
			if (_left == null && pos > 0)
			{
				Minion left = (_board.HasLocations ? _board.GetSlot(pos - 1) as Minion : _board[pos - 1]);
				if (left != null && !left.Untouchable)
				{
					Apply(left, toLeft: true);
					_left = left;
				}
			}

			// Check right-side
			if (_right != null)
			{
				if (_right.Zone?.Type != Zone.PLAY || _right.ZonePosition != pos + 1)
				{
					DeApply(_right, toLeft: false);
					_right = null;
				}
			}
			if (_right == null && pos < _board.SlotCount - 1)
			{
				Minion right = (_board.HasLocations ? _board.GetSlot(pos + 1) as Minion : _board[pos + 1]);
				if (right != null && !right.Untouchable)
				{
					Apply(right, toLeft: false);
					_right = right;
				}
			}

			BoardChanged = false;
		}

		public void Remove()
		{
			_toBeRemoved = true;
		}

		public void Clone(IPlayable clone)
		{
			new AdjacentAura(this, (Minion) clone, true);
		}

		void IAura.Activate(IPlayable owner)
		{
			new AdjacentAura(this, (Minion) owner, false);
		}

        internal void DeApplyDormant(Minion minion)
        {
            if (_left == minion) { DeApply(minion, toLeft: true); _left = null; }
            if (_right == minion) { DeApply(minion, toLeft: false); _right = null; }
            BoardChanged = true;
        }

		private void Apply(Minion m, bool toLeft)
		{
			IEffect[] effects = toLeft ? _leftEffects : _rightEffects;
			for (int i = 0; i < effects.Length; i++)
				effects[i].ApplyAuraTo(m, _owner.Id);

			if (EnchantmentCard != null && _history)
			{
				Enchantment.GetInstance(m.Controller, _owner, m, in EnchantmentCard);
				for (int i = 0; i < effects.Length; i++)
					_owner.Game.PowerHistory.Add(
						PowerHistoryBuilder.TagChange(_owner.Id, effects[i].Tag, _owner[effects[i].Tag]));
			}
		}

		private void DeApply(Minion m, bool toLeft)
		{
			IEffect[] effects = toLeft ? _leftEffects : _rightEffects;
			for (int i = 0; i < effects.Length; i++)
				effects[i].RemoveAuraFrom(m, _owner.Id);

			if (EnchantmentCard != null && (_history || EnchantmentCard.Power.Trigger != null))
			{
				int cardId = EnchantmentCard.AssetId;
				List<Enchantment> enchantments = m.AppliedEnchantments;
				for (int i = enchantments.Count - 1; i >= 0; i--)
					if (enchantments[i].Creator == _owner && enchantments[i].Card.AssetId == cardId)
					{
						enchantments.RemoveAt(i);
						break;
					}

				if (_history)
					for (int i = 0; i < effects.Length; i++)
						_owner.Game.PowerHistory.Add(
							PowerHistoryBuilder.TagChange(_owner.Id, effects[i].Tag, _owner[effects[i].Tag]));
			}
		}

		public override string ToString()
		{
			return $"[AdjAura:{_owner}]";
		}
	}
}
