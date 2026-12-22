namespace EmberCrpg.Domain.Overland
{
    /// <summary>Weather states a settlement can have for a whole world day.</summary>
    public enum DailyWeatherKind
    {
        Clear = 0,
        Rain = 1,
        Fog = 2,
        Snow = 3,
    }

    /// <summary>
    /// B27: the ONE deterministic per-day weather pick, keyed on world day and biome. The sky the player
    /// sees and the crop-growth snow gate both read it, so a field cannot grow under visible snow.
    /// </summary>
    public static class DailyWeather
    {
        private const int DaysPerSeason = 90;

        /// <summary>Season index of a 1-based world day: 0 spring, 1 summer, 2 autumn, 3 winter.</summary>
        public static int SeasonIndex(int worldDay)
        {
            return ((worldDay < 1 ? 1 : worldDay) - 1) / DaysPerSeason % 4;
        }

        /// <summary>Picks the weather of a 1-based world day from per-biome, per-season weights.</summary>
        public static DailyWeatherKind Pick(int worldDay, BiomeKind biome)
        {
            int season = SeasonIndex(worldDay);
            int roll = Roll(worldDay, biome);

            switch (biome)
            {
                case BiomeKind.Tundra:
                case BiomeKind.Mountain:
                    if (season == 3 || roll < 35) return DailyWeatherKind.Snow;
                    return roll < 55 ? DailyWeatherKind.Fog : DailyWeatherKind.Clear;
                case BiomeKind.Swamp:
                    if (roll < 40) return DailyWeatherKind.Fog;
                    return roll < 70 ? DailyWeatherKind.Rain : DailyWeatherKind.Clear;
                case BiomeKind.Desert:
                case BiomeKind.Ash:
                    return roll < 12 ? DailyWeatherKind.Fog : DailyWeatherKind.Clear;
                default: // temperate family
                    if (season == 3 && roll < 30) return DailyWeatherKind.Snow;
                    if ((season == 0 || season == 2) && roll < 35) return DailyWeatherKind.Rain;
                    if ((season == 0 || season == 2) && roll < 50) return DailyWeatherKind.Fog;
                    if (season == 1 && roll < 15) return DailyWeatherKind.Rain;
                    return DailyWeatherKind.Clear;
            }
        }

        private static int Roll(int worldDay, BiomeKind biome)
        {
            unchecked
            {
                uint h = ((uint)worldDay * 2654435761u) ^ ((uint)biome * 97u);
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return (int)(h % 100u);
            }
        }
    }
}
