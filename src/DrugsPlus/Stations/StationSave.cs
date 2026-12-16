using System.Collections.Generic;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace DrugsPlus.Stations
{
    /// <summary>
    /// Persists every placed station's state with the save slot (S1API discovers this class automatically).
    /// The stations themselves (position, ownership) are saved by the game as ordinary buildables.
    /// </summary>
    public sealed class DrugsPlusStationSave : Saveable
    {
        [SaveableField("stations")]
        private Dictionary<string, StationState> _stations = new();

        private static DrugsPlusStationSave _instance;

        public DrugsPlusStationSave()
        {
            _instance = this;
        }

        internal static Dictionary<string, StationState> Stations
        {
            get
            {
                if (_instance == null)
                    _instance = new DrugsPlusStationSave();
                return _instance._stations ??= new Dictionary<string, StationState>();
            }
        }

        /// <summary>Called on GameLifecycle.OnPreLoad so state from a previously loaded save never leaks into this one.</summary>
        internal static void Clear() => Stations.Clear();

        internal static StationState Get(string guid, StationKind kind)
        {
            if (!Stations.TryGetValue(guid, out var state) || state == null)
            {
                state = new StationState { Kind = kind.ToString() };
                Stations[guid] = state;
            }
            state.Pending ??= new List<PendingItem>();
            return state;
        }

        protected override void OnLoaded()
        {
            _stations ??= new Dictionary<string, StationState>();
        }
    }
}
