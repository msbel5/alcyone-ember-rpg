using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EmberCrpg.Data.GeneratedAssets
{
    /// <summary>
    /// Which painted figures nobody should meet in the street, and who stands in for them. Every figure of the pool was
    /// looked at by itself on 24 December 2026 for what the picture shows: one body, two hands, two feet, nothing left
    /// hanging in the air. That is a check for faults and no approval: <c>humanApproved</c> stays what a person made it.
    /// </summary>
    public static class FigureReview
    {
        private static readonly Dictionary<string, string> Faults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["npc_guard"] = "four boots, a piece of pavement between them",
            ["npc_outlaw"] = "four boots",
            ["npc_rogue"] = "three boots, a fire at the hem of the cloak",
            ["npc_beggar"] = "three boots, a fire between them",
            ["npc_farmer"] = "three boots, a second coat walking beside him",
            ["npc_knight"] = "a second sword in the air",
            ["npc_mage"] = "a flame in the air below the sword",
            ["npc_bard"] = "a third hand, a stick through the scabbard",
            ["npc_merchant"] = "a third hand",
            ["npc_bandit"] = "a dagger and a staff that nobody holds",
            ["art_blacksmith"] = "a hammer in the air",
            ["art_bard"] = "an electric guitar",
            ["art_ghost"] = "use the shrouded apparition instead",
            ["art_beast_quadruped"] = "a pale man, where a wolf is meant",
        };

        /// <summary>Trades that have fewer than two sound figures of their own borrow plainly dressed ones. This is also the
        /// list of what is still to be painted: a bard twice, an artisan, a beggar, a blacksmith, a knight, a mage and a wolf.</summary>
        private static readonly Dictionary<string, string[]> StandIns = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["artisan"] = new[] { "art_healer_bonesetter" },
            ["bard"] = new[] { "npc_artisan", "art_merchant_pedlar" },
            ["beggar"] = new[] { "npc_blacksmith" },
            ["blacksmith"] = new[] { "art_innkeeper" },
            ["knight"] = new[] { "art_guard_watchman" },
            ["mage"] = new[] { "art_spy" },
        };

        public static IReadOnlyDictionary<string, string> Rejected => Faults;

        public static bool IsRejected(string picture) => !string.IsNullOrEmpty(picture) && Faults.ContainsKey(Path.GetFileNameWithoutExtension(picture));

        public static string PictureOf(GeneratedAssetRecord record)
            => record == null ? null : Path.GetFileNameWithoutExtension(string.IsNullOrWhiteSpace(record.spritePath) ? record.relativeAssetPath : record.spritePath);

        /// <summary>Another figure for somebody whose own is rejected: the same one for the same person every time. Null when
        /// the trade has none, and nobody else's face would do for a beast.</summary>
        public static GeneratedAssetRecord StandInFor(IReadOnlyList<GeneratedAssetRecord> records, string role, int seed)
        {
            StandIns.TryGetValue(role, out var borrowed);
            var sound = records.Where(r => r != null && r.kind == GeneratedAssetKind.CharacterBillboard && r.licenseStatus != GeneratedAssetLicenseStatus.Forbidden
                    && !IsRejected(PictureOf(r)) && (GeneratedAssetIdUtility.NormalizeSegment(r.key.role) == role
                        || borrowed != null && borrowed.Contains(PictureOf(r), StringComparer.OrdinalIgnoreCase)))
                .GroupBy(PictureOf, StringComparer.OrdinalIgnoreCase).OrderBy(same => same.Key, StringComparer.Ordinal).Select(same => same.First()).ToList();
            return sound.Count == 0 ? null : sound[GeneratedAssetIdUtility.DeterministicIndex($"stand-in|{role}|{seed}", sound.Count)];
        }
    }
}
