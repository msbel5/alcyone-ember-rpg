using System.Collections.Generic;
using EmberCrpg.Domain.Overland;

// Design note:
// MainQuestState is the F31 three-act spine: ACT 1 — gather the ancient inscription pieces from
// the delves (one per delve, the requirement adapts to worlds with fewer delves); ACT 2 — bring
// them to the capital's sage; ACT 3 — descend the FINAL delve and fell its Warden. Pure Domain
// state machine: deterministic, no Unity dependency, save-mapped like every other world store.
// Out-of-order calls REFUSE instead of silently advancing — the acts are a spine, not a checklist.
namespace EmberCrpg.Domain.Quest
{
    public sealed class StoryEntry
    {
        public long Minutes;
        public string Text;
    }

    /// <summary>The three-act main quest spine. Acts: 1 = inscriptions, 2 = the sage,
    /// 3 = the final Warden, 4 = complete.</summary>
    public sealed class MainQuestState
    {
        /// <summary>What the player learned or did, oldest first. The journal reads it.</summary>
        public List<StoryEntry> Story = new List<StoryEntry>();
        /// <summary>Towns whose watch lets the player through. A passage opens nothing anywhere else.</summary>
        public List<ulong> WatchPassages = new List<ulong>();
        public int Act = 1;
        public bool HeardWitness;
        public bool OfferedPact;
        public bool KeptPact;
        public bool ReturnedHome;
        /// <summary>Why the three were sent below, in one sentence. Fixed the first time somebody tells it.</summary>
        public string Reason = string.Empty;
        /// <summary>Nights of watch still owed for the lives the oath freed, how many were kept and how many paid for, and the gold
        /// that lies in the watch chest for those. NightWatch alone changes them.</summary>
        public int NightsOwed, NightsWalked, NightsPaid, WatchGold;
        /// <summary>The last evening that paid for a night, as the number of its day. One evening is never two nights.</summary>
        public long LastNight = -1;
        /// <summary>The watch the player has taken over, or null.</summary>
        public WatchRound Round;
        /// <summary>The number of the lantern that was handed to the player for the oath. 0 while it still waits for them.</summary>
        public ulong LanternId;

        public bool TryOfferPact(bool hasPassage)
        {
            if (Act != 3 || OfferedPact || (!HeardWitness && !hasPassage)) return false;
            OfferedPact = true;
            return true;
        }

        public bool TryKeepPact(ulong settlement)
        {
            if (!OfferedPact || Act != 3 || settlement == 0 || settlement != FinalDelveId) return false;
            KeptPact = true;
            Act = 4;
            return true;
        }

        /// <summary>The health that stayed in the stone of the last door, for good. 0 for whoever fought, and before the end.</summary>
        public int LifeGiven;

        /// <summary>The peaceful end of the large world. Somebody has told what the copper left out, and the price is paid.</summary>
        public bool TryLeaveLife(ulong settlement, int health)
        {
            if (Act != 3 || !HeardWitness || health < 1 || settlement == 0 || settlement != FinalDelveId) return false;
            LifeGiven = health;
            KeptPact = true;
            Act = 4;
            return true;
        }

        public bool TryReturnHome(ulong settlement, ulong home)
        {
            if (Act != 4 || ReturnedHome || home == 0 || settlement != home || settlement == FinalDelveId)
                return false;
            ReturnedHome = true;
            return true;
        }
        public int RequiredInscriptions = 3;
        public ulong FinalDelveId;
        /// <summary>The ruins of this world, the last one with the Warden at its end. They were chosen when it was made, so that
        /// one can walk to each of them from the first town. Empty in older games, where small places became delves.</summary>
        public List<OverlandSettlement> Delves = new List<OverlandSettlement>();
        /// <summary>Boats to delves of an older game that no way led to.</summary>
        public List<Ferry> Ferries = new List<Ferry>();
        /// <summary>Settlement ids of delves that already yielded their piece (one each).</summary>
        public List<ulong> ClaimedDelveIds = new List<ulong>();

        public int InscriptionsFound => ClaimedDelveIds?.Count ?? 0;
        public bool IsComplete => Act >= 4;

        public void EnsureInvariants()
        {
            ClaimedDelveIds ??= new List<ulong>();
            Delves ??= new List<OverlandSettlement>();
            Ferries ??= new List<Ferry>();
            Story ??= new List<StoryEntry>();
            WatchPassages ??= new List<ulong>();
            Reason ??= string.Empty;
            if (NightsOwed < 0) NightsOwed = 0;
            if (Act < 1) Act = 1;
            if (Act > 4) Act = 4;
            if (RequiredInscriptions < 1) RequiredInscriptions = 1;
        }

        /// <summary>Configure at world seed: the requirement adapts to small worlds (a one-delve
        /// world still has a complete spine) and the final delve is pinned deterministically.</summary>
        public void Configure(int delveCount, ulong finalDelveId)
        {
            RequiredInscriptions = delveCount < 3 ? (delveCount < 1 ? 1 : delveCount) : 3;
            FinalDelveId = finalDelveId;
        }

        /// <summary>ACT 1: a delve chest yields its inscription piece — once per delve.</summary>
        public bool TryFindInscription(ulong delveSettlementId, out string line)
        {
            EnsureInvariants();
            if (Act != 1)
            {
                line = null;
                return false;
            }
            if (ClaimedDelveIds.Contains(delveSettlementId))
            {
                line = null; // this delve already gave its piece
                return false;
            }
            ClaimedDelveIds.Add(delveSettlementId);
            if (InscriptionsFound >= RequiredInscriptions)
            {
                Act = 2;
                line = $"The inscription is whole ({InscriptionsFound}/{RequiredInscriptions}). " +
                       "Somebody who reads old script must see it.";
            }
            else
            {
                line = $"An ancient inscription piece ({InscriptionsFound}/{RequiredInscriptions}).";
            }
            return true;
        }

        /// <summary>ACT 2: the sage reads the gathered inscription. Where nobody is left who could, the player makes it out alone.</summary>
        public bool TryConsultSage(out string line, bool alone = false)
        {
            EnsureInvariants();
            if (Act != 2)
            {
                line = null;
                return false;
            }
            Act = 3;
            line = (alone ? "You lay the pieces side by side until the light fails. By morning you can read them: the warden under the old stones keeps "
                       : "The sage traces the joined glyphs: the warden under the old stones keeps ") +
                   "the ember's name. Fell it, and the road to the ember opens.";
            return true;
        }

        /// <summary>ACT 3: the FINAL delve's Warden falls.</summary>
        public bool TryFellFinalWarden(ulong delveSettlementId, out string line)
        {
            EnsureInvariants();
            if (Act != 3 || delveSettlementId != FinalDelveId)
            {
                line = null;
                return false;
            }
            Act = 4;
            line = "The Warden falls and the old stones go quiet. The ember's name is yours.";
            return true;
        }
    }
}
