using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Domain.Overland
{
    /// <summary>
    /// Why a settlement is as it is: who lives there, since when, what befell it and which ways lead there. It is taken
    /// down once, when the world is made, and kept with the game. Its streets are laid from this and from nothing else, so
    /// they are the same after every load, from whichever side one comes and whatever a later version would build.
    /// </summary>
    public sealed class TownFacts
    {
        /// <summary>For a year in which nothing of the kind happened.</summary>
        public const int Never = int.MinValue;
        /// <summary>So long after a sack its ruins still stand.</summary>
        public const int RuinYears = 60;

        public SettlementId Town { get; set; }
        /// <summary>Those who live in its houses, and the farmsteads round it that count as its people but not as its houses.</summary>
        public int People { get; set; }
        public int Countryfolk { get; set; }
        /// <summary>So many of them have a name of their own from the beginning. The rest are the families of its houses.</summary>
        public int Named { get; set; }
        /// <summary>Houses for them. The empty ones and those of newcomers are among them.</summary>
        public int Homes { get; set; }
        public int EmptyHomes { get; set; }
        public int NewHomes { get; set; }
        /// <summary>Years as history counts them. The game begins in <see cref="Now"/>.</summary>
        public int Founded { get; set; } = Never;
        public int Sacked { get; set; } = Never;
        /// <summary>How often it was sacked in all its time.</summary>
        public int Sacks { get; set; }
        public int Now { get; set; }
        /// <summary>It was put there to fill the map, after history was over. Nobody claims a long past for it.</summary>
        public bool IsLate { get; set; }
        /// <summary>Towns it still trades with, and how full its larders are, a hundred being an ordinary year.</summary>
        public int Ties { get; set; }
        public int Provision { get; set; } = 100;
        /// <summary>One bit for each kind of workplace somebody there has the trade for.</summary>
        public int Trades { get; set; }
        /// <summary>One bit for each of eight directions, from the east by way of the north.</summary>
        public int Roads { get; set; }
        public int Water { get; set; }
        /// <summary>Its climate in hundredths, and how many of the 24 tiles round it are mountains and woods: what one builds with there.</summary>
        public int Warmth { get; set; } = 50;
        public int Wet { get; set; } = 30;
        public int Hills { get; set; }
        public int Woods { get; set; }
        public bool IsHotAndDry => Warmth >= 78 && Wet < 30;

        /// <summary>The power that holds it by the last thing that was decided, 0 for none.</summary>
        public ulong Lord { get; set; }

        /// <summary>Metres from the square within which its houses stand and the ground is level.</summary>
        public float Reach => ReachOf(Homes);
        public static float ReachOf(int homes) => System.Math.Min(180f, 48f + (float)System.Math.Sqrt(homes) * 8.6f);

        /// <summary>Whether that lies so little back that one still sees it.</summary>
        public bool IsFresh(int year, int within) => year != Never && Now - year <= within;
    }
}
