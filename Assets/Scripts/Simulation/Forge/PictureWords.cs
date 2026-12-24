using EmberCrpg.Domain.Worldgen;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>Words that several kinds of pictures share: the land and the age the story plays in.</summary>
    public static class PictureWords
    {
        public static string A(string thing) => ("aeiou".IndexOf(char.ToLowerInvariant(thing[0])) >= 0 ? "an " : "a ") + thing;

        public static string Land(BiomeKind land) => land switch
        {
            BiomeKind.Forest => "dark pine forest",
            BiomeKind.Mountain => "bare mountain slope",
            BiomeKind.Coast => "grey sea coast",
            BiomeKind.Swamp => "misty marsh",
            BiomeKind.Desert => "dry stony hills",
            BiomeKind.Tundra => "wide snowfield",
            BiomeKind.Ash => "grey ash plain",
            _ => "open grassland",
        };

        /// <summary>What the land of a town leaves on the people who live there. Null when nobody knows the land.</summary>
        public static string Weather(BiomeKind? land) => land switch
        {
            null => null,
            BiomeKind.Forest => "pine needles on the shoulders",
            BiomeKind.Mountain => "frost on the collar",
            BiomeKind.Coast => "a salt-stained collar",
            BiomeKind.Swamp => "a mud-stained collar",
            BiomeKind.Desert => "dust on the shoulders",
            BiomeKind.Tundra => "snow on the shoulders",
            BiomeKind.Ash => "ash on the shoulders",
            _ => "a straw on the collar",
        };

        public static string Age(WorldStyle style) => style switch
        {
            WorldStyle.LowFantasy => "plain medieval",
            WorldStyle.HighFantasy => "bright heroic",
            WorldStyle.SteampunkRevolution => "brass and steam age",
            WorldStyle.AncientMythology => "ancient mythic",
            _ => "grim and worn",
        };
    }
}
