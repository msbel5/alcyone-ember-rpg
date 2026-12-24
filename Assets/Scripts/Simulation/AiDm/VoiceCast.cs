using System;
using System.Collections.Generic;
using System.Linq;

namespace EmberCrpg.Simulation.AiDm
{
    /// <summary>
    /// Which voices of the shipped pack (en_US-libritts_r-medium, 904 readers) sound like a man and which like a woman,
    /// so that nobody speaks with a voice that does not fit their face. Measured from one sentence per reader: up to
    /// 140 Hz a man, from 168 Hz a woman. Readers in between or unusually slow or fast are in neither list.
    /// </summary>
    public static class VoiceCast
    {
        public const int PackVoices = 904;

        private const string MenBits =
            "e80169891d1cbf04c04142164247361ad00b86910861e1ecc01b12eb8a0348612ba149c0ab931160c1d76e406283ca10"
            + "16cff7e685be6924509902a75a9e7fa5c58f29d40d80189b86a534f5a745a8376fa1d8e462b10712275a35c6dde1438d"
            + "162d39ab7f7b65bfd0ded9af58d01cbf7d";

        private const string WomenBits =
            "17fe9440e2e100eb37bea9e8bd3849e52ff47926f71e1e133fe4ec1435ec879ec41eb60f146c6e973e08911b1d4034e7"
            + "29100819784186d9af26b900a161800a1a30d20ad27ee76079528b0a588257c8905e270a9906d0ecd8a188382014ac72"
            + "e9928454808498402b002650232fc34082";

        private static readonly int[] Men = Read(MenBits), Women = Read(WomenBits);

        /// <summary>The voices for a man, a woman or, when nobody can tell, anybody. A pack this table was not
        /// measured for is used as a whole.</summary>
        public static IReadOnlyList<int> Of(bool? woman, int voicesInPack)
            => voicesInPack == PackVoices && woman != null ? woman.Value ? Women : Men
                : Enumerable.Range(0, Math.Max(1, voicesInPack)).ToArray();

        private static int[] Read(string bits)
            => Enumerable.Range(0, PackVoices)
                .Where(voice => (Convert.ToInt32(bits.Substring(voice / 8 * 2, 2), 16) >> (voice % 8) & 1) != 0)
                .ToArray();
    }
}
