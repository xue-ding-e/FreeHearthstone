using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    // This is an audited list of pairs, not a name matching algorithm. Both exact
    // physical IDs survive in the hand, deck, editor, replay and native presentation.
    internal static class VerifiedReprints
    {
        private static readonly Dictionary<string,string> Bound = new Dictionary<string,string>(StringComparer.Ordinal);
        internal static IReadOnlyDictionary<string,string> Pairs { get { _ = Cards.Count; return Bound; } }

        internal static void Apply(Dictionary<string,Card> cards)
        {
            using var stream = typeof(VerifiedReprints).Assembly.GetManifestResourceStream("SabberStoneCore.Resources.VerifiedReprints.tsv")
                ?? throw new InvalidDataException("Missing reprint data.");
            using var input = new StreamReader(stream);
            if (input.ReadLine() != "verified-reprints-v1\t258741") throw new InvalidDataException("Reprint data version");
            var mismatches = new List<string>();
            while (input.ReadLine() is string line)
            {
                var parts = line.Split('\t');
                if (parts.Length != 4 || !cards.TryGetValue(parts[0],out var printing) || !cards.TryGetValue(parts[2],out var source)
                    || !int.TryParse(parts[1],out int targetDbf) || !int.TryParse(parts[3],out int sourceDbf)
                    || printing.AssetId != targetDbf || source.AssetId != sourceDbf || targetDbf == sourceDbf)
                    throw new InvalidDataException("Reprint ID mismatch");
                if (printing.Implemented || !source.Implemented || !WildCatalog.IsPrinting(source) || !WildCatalog.IsPrinting(printing)
                    || printing.Identity != source.Identity || printing.Type != source.Type || printing.Class != source.Class
                    || printing.Cost != source.Cost || printing.ATK != source.ATK || printing.Health != source.Health
                    || printing[GameTag.DURABILITY] != source[GameTag.DURABILITY] || !printing.Races.SequenceEqual(source.Races)
                    || printing.MultiClassGroup != source.MultiClassGroup || printing[GameTag.MULTIPLE_CLASSES] != source[GameTag.MULTIPLE_CLASSES]
                    || printing.MaxAllowedInDeck != source.MaxAllowedInDeck || printing[GameTag.SPELL_SCHOOL] != source[GameTag.SPELL_SCHOOL]
                    || printing.ChooseOne || source.HandProgress != null || source.Shatter != null || source.Dormant != null
                    || source.Power == null && !source.LifeSteal)
                {
                    mismatches.Add(printing.Id + "/" + source.Id);
                    continue;
                }
                printing.UseBehaviourFrom(source);
                printing.ExcludeFromLegacyRandomPools = true;
                printing.HealthCostCondition = source.HealthCostCondition;
                printing.ConsumesHistory = source.ConsumesHistory;
                printing.CopyHandTrigger = source.CopyHandTrigger;
                printing.ExpiresOnHandExit = source.ExpiresOnHandExit;
                printing.IsAffectedBySpellDamage = source.IsAffectedBySpellDamage;
                Bound.Add(printing.Id,source.Id);
            }
            if (mismatches.Count!=0) throw new InvalidDataException("Reprint mismatch: "+string.Join(", ",mismatches));
        }
    }
}
