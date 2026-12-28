using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>What a person can do to a thing. Which of these a door or a chest knows is up to the rules of that thing.</summary>
    public enum Deed { None, Look, Knock, AskIn, Open, Shut, Unlock, Pick, Force, Break, Take, Put, Drop, Sit, Rise, Sleep, Drink, Pet, Reap, Lead, Give }

    /// <summary>
    /// One wish, the same from the key, from typed words and from a page. It names the thing and nothing about it: whose it
    /// is, what it holds and what may come of it is read from the world when it is done.
    /// </summary>
    public readonly struct DeedCommand
    {
        public DeedCommand(Deed verb, FixtureId target, ItemId item = default, int quantity = 1, bool agreed = false)
        {
            Verb = verb;
            Target = target;
            Item = item;
            Quantity = quantity;
            Agreed = agreed;
        }

        public Deed Verb { get; }
        /// <summary>Empty for something that lies about, and for putting something down.</summary>
        public FixtureId Target { get; }
        /// <summary>What is taken, put down or used as a tool.</summary>
        public ItemId Item { get; }
        public int Quantity { get; }
        /// <summary>The one who does it was told the odds and whose it is, and said yes to that.</summary>
        public bool Agreed { get; }

        public DeedCommand WithConsent() => new DeedCommand(Verb, Target, Item, Quantity, agreed: true);
    }

    /// <summary>What would come of a wish. Asking for it changes nothing.</summary>
    public readonly struct DeedVerdict
    {
        private DeedVerdict(string reason, string refusal, int chance, string skill, string attribute, string warning)
        {
            Reason = reason;
            Refusal = refusal;
            Chance = chance;
            Skill = skill;
            Attribute = attribute;
            Warning = warning;
        }

        /// <summary>One word for the log: "far", "locked", "ok".</summary>
        public string Reason { get; }
        /// <summary>Why it cannot be done, as the player reads it. Null when it can.</summary>
        public string Refusal { get; }
        /// <summary>In a hundred. 0 when no dice are needed.</summary>
        public int Chance { get; }
        public string Skill { get; }
        public string Attribute { get; }
        /// <summary>Whose it is and what may come of it. Null when nobody minds.</summary>
        public string Warning { get; }

        public bool Possible => Refusal == null;
        /// <summary>It is told first, and done only after a yes.</summary>
        public bool NeedsConsent => Chance > 0 || Warning != null;

        public static readonly DeedVerdict Fine = new DeedVerdict("ok", null, 0, null, null, null);
        public static DeedVerdict Refuse(string reason, string text) => new DeedVerdict(reason, text, 0, null, null, null);
        /// <summary>It can be done, but whose it is or what it costs is told before.</summary>
        public static DeedVerdict Warn(string warning) => new DeedVerdict("ok", null, 0, null, null, warning);
        public static DeedVerdict Dice((string Skill, string Attribute, int Chance) odds, string warning = null)
            => new DeedVerdict("ok", null, odds.Chance, odds.Skill, odds.Attribute, warning);

        /// <summary>What is told before a yes, in one or two sentences.</summary>
        public string Stakes => string.Join(" ", new[] { Warning, Chance > 0 ? $"One {Skill} check, {Chance}% chance. There is no second try with the same hands." : null }).Trim();
    }

    /// <summary>What came of it.</summary>
    public readonly struct DeedResult
    {
        public DeedResult(bool done, string reason, string text, CrimeOutcome crime = CrimeOutcome.NoCrime)
        {
            Done = done;
            Reason = reason;
            Text = text;
            Crime = crime;
        }

        /// <summary>It was tried. A lock that held is a try as well, a refusal is none.</summary>
        public bool Done { get; }
        public string Reason { get; }
        public string Text { get; }
        public CrimeOutcome Crime { get; }
    }
}
