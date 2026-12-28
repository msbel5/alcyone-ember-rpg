using System.Globalization;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.CharacterCreation;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>The few pictures that belong to this one story: the things it hands to the player and the way it ended.
    /// They follow from the saved world alone, so a second look and a second start show the same picture.</summary>
    public static class StoryPictures
    {
        /// <summary>Null for the things of every day.</summary>
        public static AssetGenerationRequest Keepsake(WorldState world, string template)
        {
            if (world?.WorldProfile == null) return null;
            string thing = template switch
            {
                "worn_iron_sword" => "old iron longsword with a notched blade, leather-wrapped grip and "
                    + Mark(world.WorldProfile.Genre) + " stamped on the round pommel",
                "forged_iron_sword" => "new iron longsword with a bright straight blade, hammer marks and a plain cross guard",
                "tarnished_delve_key" => "large old copper key with a ring bow and square teeth, green patina, leather tag stamped with "
                    + Mark(world.WorldProfile.Genre),
                _ => null,
            };
            return thing == null ? null : Request(world, template, AssetKind.Item, thing);
        }

        /// <summary>The end as it really went, and nothing before it: nobody is shown at home who is not home yet.</summary>
        public static AssetGenerationRequest Ending(WorldState world, BiomeKind land)
        {
            var quest = world?.MainQuest;
            if (world?.WorldProfile == null || quest == null || !quest.IsComplete || world.IsShortAdventure && !quest.ReturnedHome) return null;
            string hero = PlayerLikeness.InShort(world.PlayerProfile?.PortraitJson), place = PictureWords.Land(land);
            string scene = !world.IsShortAdventure
                    ? quest.KeptPact ? $"{hero} kneels with one hand on a huge carved stone door in a dark hall, pale light runs from the hand into the stone"
                        : $"{hero} stands with a lowered sword over a fallen giant warden in a torchlit burial hall"
                : quest.KeptPact
                    ? $"{hero} lifts a glowing lantern at night before a huge sealed stone door, {place}, three travellers walk home far behind"
                    : $"{hero} sits at a long inn table with four steaming bowls of stew, tired freed travellers eat beside the warm hearth, {place} behind the window";
            return Request(world, !quest.KeptPact ? "homecoming" : world.IsShortAdventure ? "oath" : "rest", AssetKind.StoryScene, scene + ", " + PictureWords.Age(world.WorldProfile.Style));
        }

        // The sign the chronicle of the town tells about.
        private static string Mark(WorldGenre genre) => genre switch
        {
            WorldGenre.PoliticalIntrigue => "a seal",
            WorldGenre.MonsterHunt => "a fang",
            WorldGenre.MerchantEmpire => "a coin",
            WorldGenre.Pilgrimage => "a votive hand",
            _ => "a grain measure",
        };

        private static AssetGenerationRequest Request(WorldState world, string name, AssetKind kind, string subject)
        {
            uint world32 = world.WorldProfile.Seed, past = (uint)(world.PlayerProfile?.PersonalitySeed ?? 0);
            uint seed = Fnv1a.Fold32(unchecked(world32 * Fnv1a.Prime32 ^ past), name);
            return PromptComposers.Of(string.Format(CultureInfo.InvariantCulture, "picture_{0}_{1:x8}_{2:x8}", name, world32, past),
                kind, subject, world.WorldProfile.Style, world.WorldProfile.Genre, world.WorldProfile.MoodKeyword, seed);
        }
    }
}
