namespace DrugsPlus.Stations
{
    internal static class StableHashExtensions
    {
        /// <summary>FNV-1a; string.GetHashCode is randomised per process.</summary>
        public static int GetStableHash(this string text)
        {
            unchecked
            {
                var hash = 2166136261u;
                foreach (var c in text ?? string.Empty)
                    hash = (hash ^ c) * 16777619u;
                return (int)hash;
            }
        }
    }
}
