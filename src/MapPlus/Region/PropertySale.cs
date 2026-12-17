using System;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.Persistence.Datas;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Property;
using MelonLoader;

namespace MapPlus.Region
{
    /// <summary>
    /// What MapPlus puts up for sale: the Shore Drive Estate (a property, <see cref="EstateProperty"/>) and the Casino
    /// (a business, <see cref="CasinoBusiness"/>), both sold by Ray (<see cref="Realtor"/>).
    ///
    /// Timing matters. Their templates are made while the scene initializes (the game's Barn and Laundromat are there
    /// to copy). They are spawned once the host's own player has joined, like S1API's NPCs: spawned before that, the
    /// network never sets them up for that player, and every message the game sends players about them (a laundering
    /// operation starting, say) is dropped. And they must exist before the save loads its properties, or a bought one
    /// would load as unowned: if the save gets there first, they are spawned right then.
    /// </summary>
    internal static class PropertySale
    {
        private static MelonLogger.Instance _log;
        private static bool _pending;
        private static bool _observed;
        private static bool _settledOnce;

        public static void Build(MelonLogger.Instance log)
        {
            _log = log;
            _observed = false;
            Step(log, "estate", () => EstateProperty.Prepare(log));
            Step(log, "casino", () => CasinoBusiness.Prepare(log));
            _pending = true;
        }

        /// <summary>Every frame while waiting: spawns them once the host's player has joined.</summary>
        public static void Update()
        {
            if (_pending && Player.Local != null)
                SpawnNow("the player has joined");
            if (_deferred != null)
                LoadDeferred();
        }

        /// <summary>Spawns both (once a load) and puts them on Ray's lists.</summary>
        public static void SpawnNow(string why)
        {
            if (!_pending || _log == null)
                return;
            _pending = false;
            var log = _log;
            log.Msg($"Putting the Estate and the Casino up for sale ({why}).");
            Step(log, "estate", () => EstateProperty.Spawn(log));
            Step(log, "casino", () => CasinoBusiness.Spawn(log));
            Step(log, "realtor", () => Realtor.Build(log));
        }

        /// <summary>Once a second.</summary>
        public static void Tick(MelonLogger.Instance log)
        {
            CasinoBusiness.Tick(log);
            Realtor.Tick(log);
            var off = PropertyKit.SettleRenderers();
            if (off > 0 && !_settledOnce)
                log.Msg($"Properties for sale: {off} copied part(s) the network switched back on, off again (MapPlus draws them).");
            _settledOnce |= off > 0;
            var load = Singleton<LoadManager>.Instance;
            if (_observed || _pending || load == null || load.IsLoading || !load.IsGameLoaded)
                return;
            _observed = true;
            foreach (var property in new Property[] { EstateProperty.Property, CasinoBusiness.Business })
                if (property != null && !PropertyKit.Observed(property))
                    log.Warning($"{property.PropertyName}: no player saw it once loaded; its observers were rebuilt.");
        }

        public static void Reset()
        {
            PropertyKit.Reset();
            _settledOnce = false;
            _pending = false;
            _deferred = null;
            _observed = false;
            EstateProperty.Reset();
            CasinoBusiness.Reset();
            Realtor.Reset();
        }

        private static void Step(MelonLogger.Instance log, string name, Action body)
        {
            try
            {
                body();
            }
            catch (Exception e)
            {
                log.Error($"Property sale step '{name}' failed: {e}");
            }
        }

        // The save loads properties and businesses one by one: ours must be there for theirs to load.
        [HarmonyPatch(typeof(PropertyManager), nameof(PropertyManager.LoadProperty))]
        private static class BeforePropertiesLoad
        {
            private static void Prefix() => SpawnNow("the save is loading its properties");
        }

        [HarmonyPatch(typeof(BusinessManager), nameof(BusinessManager.LoadBusiness))]
        private static class BeforeBusinessesLoad
        {
            private static void Prefix() => SpawnNow("the save is loading its businesses");
        }

        // The Casino's saved laundering operations come back through a message to players, which is dropped until
        // the player's client has set the Casino up (a frame or two after it is spawned, and the save loads
        // properties right then): its saved data waits for that, then goes through the game's own load.
        [HarmonyPatch(typeof(Business), nameof(Business.Load))]
        private static class CasinoLoad
        {
            private static bool Prefix(Business __instance, PropertyData propertyData, string propertyDataString)
            {
                if (_loadingDeferred || CasinoBusiness.Business == null || __instance.Pointer != CasinoBusiness.Business.Pointer || ClientReady(__instance))
                    return true;
                _deferred = (propertyData, propertyDataString);
                return false;
            }
        }

        private static (PropertyData Data, string Text)? _deferred;
        private static bool _loadingDeferred;

        private static bool ClientReady(Property property)
        {
            if (property == null)
                return true; // nothing of ours to wait for: the game reports it
            var nob = property.GetComponent<Il2CppFishNet.Object.NetworkObject>();
            return nob == null || nob.IsClientInitialized;
        }

        /// <summary>Loads the Casino's saved data once its client side is up (from <see cref="Update"/>).</summary>
        private static void LoadDeferred()
        {
            if (_deferred == null || !ClientReady(CasinoBusiness.Business))
                return;
            var (data, text) = _deferred.Value;
            _deferred = null;
            _loadingDeferred = true;
            try
            {
                CasinoBusiness.Business.Load(data, text);
            }
            finally
            {
                _loadingDeferred = false;
            }
            _log?.Msg($"{CasinoBusiness.Name}: saved data loaded once the player's client had the Casino (its laundering operations follow).");
        }
    }
}
