using System.Collections.Generic;

namespace SabberStoneCore.Model
{
    public sealed class LocationState
    {
        public int UsesCompleted;
        public int Stage;
        public bool ConditionLocked;
        // Cards drawn by this location whose play reopens it, with the turn they were drawn and their printed asset id.
        // Stored on the location (not as tags on the drawn card) so tracking is invisible to history/presentation.
        public List<int> ReopenCardIds = new List<int>();
        public List<int> ReopenTurns = new List<int>();
        public List<int> ReopenAssets = new List<int>();
        public LocationState Clone()
        {
            var copy = (LocationState)MemberwiseClone();
            copy.ReopenCardIds = new List<int>(ReopenCardIds);
            copy.ReopenTurns = new List<int>(ReopenTurns);
            copy.ReopenAssets = new List<int>(ReopenAssets);
            return copy;
        }
    }
}
