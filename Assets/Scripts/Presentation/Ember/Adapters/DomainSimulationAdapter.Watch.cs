using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>The nights of watch and the lantern as the player meets them: in a talk, at the table and on the way through the
    /// dark. What is so and what it costs is decided in NightWatch, LanternRules and Homecoming. No model words any of it.</summary>
    public sealed partial class DomainSimulationAdapter
    {
        private const string LanternTopic = "lantern_ask", WalkTopic = "watch_walk", StandTopic = "watch_stand", BackTopic = "watch_back",
            DuskTopic = "watch_dusk", PriceTopic = "watch_price", PayTopic = "watch_pay_", KeepTopic = "watch_keep";
        private int _nightPrice; // named in this very talk and still on the table

        private static string Gold(int gold) => gold + " gold";
        private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);
        private static string KeyOf(string id) => Inputs.EmberKeys.Name(id);

        /// <summary>Who hands the watch over on the next evening that counts, or null when no guard is left.</summary>
        private ActorRecord WatchKeeper() => NightWatch.KeeperOf(_world, StartingSettlement, _world.MainQuest.Round?.Night ?? NightWatch.NextNight(_world));

        private bool IsOfTheWatch(ActorRecord person) => person != null && person.IsAlive && AtHome
            && (person.Role == ActorRole.Guard && !CompanionService.IsCompanion(_world, person.Id) || WatchKeeper() == null && SeedOf(person.Id)?.Home.Equals(StartingSettlement) == true);

        private bool HasTheWatch(ActorRecord person) => IsOfTheWatch(person) && (WatchKeeper() is not { } keeper || keeper == person);

        /// <summary>What one night costs here and now: three times what a guard's house lives on for a day.</summary>
        private int PriceOfNight()
        {
            int Of(string goods, int usual) => MarketPrice(goods, SettlementSiteId(StartingSettlement)) is > 0 and var price ? price : usual;
            return NightWatch.PriceOfNight(2 * (Of("rye_bread", 2) + Of("dried_meat", 4)));
        }

        // ── the lantern ─────────────────────────────────────────────────────────────────────────────

        /// <summary>Who still has the lantern of the oath for the player, or null.</summary>
        private ActorRecord LanternKeeper() => !Homecoming.LanternWaits(_world) ? null
            : _world.Actors.TryGet(Homecoming.BodyOf(StartingSettlement, 0), out var kin) && kin.IsAlive ? kin : WatchKeeper();

        private string TakeTheLantern()
        {
            if (!Homecoming.TryHandOverLantern(_world)) return "Your pack is full. Make room, and it is yours.";
            WatchLog.Info($"lantern_given id={_world.MainQuest.LanternId} tick={_world.Time.TotalMinutes}");
            return $"Here it is, trimmed and filled. It is in your pack now. {KeyOf("lantern")} lights it.";
        }

        /// <summary>Lights the lantern that is carried, or puts it out. The key, the page of the pack and the words all end here.</summary>
        public string SwitchLantern()
        {
            string said = LanternRules.Burns(_world) ? LanternRules.PutOut(_world) : LanternRules.Carried(_world) == null ? LanternInWords() : LanternRules.Light(_world);
            LogCombat(said);
            return said;
        }

        /// <summary>Where the lantern is, as far as the player can know it, and how to come by one.</summary>
        private string LanternInWords()
        {
            if (LanternRules.Burns(_world)) return "Your lantern burns in your left hand.";
            if (LanternRules.InHand(_world) != null) return $"Your lantern is in your left hand. It is not lit. {KeyOf("lantern")} lights it.";
            if (LanternRules.Carried(_world) != null) return $"Your lantern is in your pack. {KeyOf("lantern")} takes it in your hand and lights it.";
            if (LanternKeeper() is { } keeper) return $"{keeper.Name} has a lantern for you" + (AtHome ? $", {DistanceFromPlayer(keeper)} metres {DirectionFromPlayer(keeper)} of here" : " in " + HomeName) + ". Ask for it there.";
            var lost = _world.MainQuest.LanternId;
            var lies = _world.LooseItems.Find(loose => LanternRules.IsLantern(loose.Item) && (loose.Item.Id.Value == lost || loose.Item.Owner.IsEmpty || TryGetPlayer(out var player) && loose.Item.Owner.Equals(player.Id)));
            if (lies != null && Town != null && lies.Town == Town.Town.Value && Hands is { } at)
            {
                var spot = Town.CellAt(lies.X, lies.Z);
                return $"You set it down here, {System.Math.Round(System.Math.Sqrt((lies.X - at.X) * (lies.X - at.X) + (lies.Z - at.Z) * (lies.Z - at.Z)))} metres {DirectionFromPlayer(spot)}. Walk up to it and take it.";
            }
            if (lies != null) return $"You set it down in {NameOfPlace(lies.Town)}.";
            var chest = _world.Fixtures.Rows.FirstOrDefault(row => row.Contents?.Items.Any(item => LanternRules.IsLantern(item) && item.Id.Value == lost) == true);
            if (chest != null) return $"You put it into a chest in {NameOfPlace(chest.Id.Town)}.";
            var sale = _world.Shops.Find(shop => shop.Town == CurrentSettlementKey && _world.Actors.TryGet(shop.Keeper, out var trader) && trader.IsAlive && shop.Stock.Items.Any(LanternRules.IsLantern));
            return "You have no lantern." + (sale == null ? " Merchants sell them." : $" {_world.Actors.Get(sale.Keeper).Name} sells one here for {Gold(PriceOf(WorldItemCatalog.LanternTemplateId, buys: true))}.");
        }

        private string NameOfPlace(ulong town) => _world.Overland != null && _world.Overland.TryGetSettlement(new Domain.Worldgen.SettlementId(town), out var place) ? place.Name : "another town";

        private string HearOfTheLantern(WatchWish wish, ActorRecord speaker)
        {
            var keeper = LanternKeeper();
            bool here = keeper != null && AtHome && (keeper == speaker || InReach(keeper));
            switch (wish)
            {
                case WatchWish.Light: return LanternRules.Carried(_world) == null ? "There is nothing to light. " + LanternInWords() : LanternRules.Light(_world);
                case WatchWish.PutOut: return LanternRules.PutOut(_world);
                case WatchWish.PutAway: return LanternRules.PutAway(_world);
                case WatchWish.WhereLantern: return LanternInWords();
                case WatchWish.AskLantern: return here ? TakeTheLantern() : LanternInWords();
                case WatchWish.TakeLantern:
                    if (Hands is { } at && _world.LooseItems.Exists(loose => LanternRules.IsLantern(loose.Item) && LooseItemRules.IsInReach(at, loose))) return null; // a deed like any other
                    if (here) return TakeTheLantern();
                    return LanternRules.InHand(_world) == null && LanternRules.Carried(_world) is { } mine ? LanternRules.Hold(_world, mine.Id) : LanternInWords();
                default: // what they want with it is not clear, so nothing is done
                    if (LanternRules.Carried(_world) == null) return LanternInWords();
                    string offer = LanternRules.Burns(_world) ? "I put the lantern out." : "I light the lantern.";
                    _pendingFateFollowups = new List<string> { offer };
                    return LanternInWords() + $" Say “{offer}” if that is what you want.";
            }
        }

        private bool InReach(ActorRecord person) => TryGetPlayer(out var player) && person.Position.ChebyshevDistanceTo(PlayerCombatPosition(player)) <= CompanionService.RecruitReachCells;

        // ── the debt ────────────────────────────────────────────────────────────────────────────────

        private string WhenIsTheWatch()
        {
            long minutes = NightWatch.MinutesToTheWatch(_world);
            return minutes == 0 ? "That is now." : (NightWatch.NightOf(_world.Time) <= _world.MainQuest.LastNight ? "Tonight is kept already. The next time is in " : "That is in ") + Lasting(minutes) + ".";
        }

        private static string Lasting(long minutes)
        {
            long hours = minutes / 60, rest = minutes % 60;
            string Of(long count, string unit) => count + " " + unit + (count == 1 ? string.Empty : "s");
            return hours == 0 ? Of(rest, "minute") : rest == 0 ? Of(hours, "hour") : Of(hours, "hour") + " and " + Of(rest, "minute");
        }

        /// <summary>The debt as it stands: how much, who, where, when, and what each way of paying it means.</summary>
        private string WatchInWords(ActorRecord speaker = null)
        {
            var quest = _world.MainQuest;
            if (!NightWatch.IsOwed(_world)) return quest.KeptPact && quest.ReturnedHome ? "You owe no more nights of watch. " + NightWatch.HowItWasPaid(quest) : "You owe nobody a night of watch.";
            var keeper = WatchKeeper();
            string owed = $"You owe {HomeName} {NightWatch.Nights(quest.NightsOwed)} of watch. ";
            if (quest.Round != null) return owed + "You have begun one. " + RoundInWords(speaker);
            string hands = keeper == null ? "Any neighbour hands" : keeper == speaker ? "I hand" : keeper.Name + " hands";
            return owed + $"{hands} the watch over on the square, from {Homecoming.DuskHour}:00 until {Homecoming.WatchEndHour:00}:00. {WhenIsTheWatch()} "
                + $"Walk the round with a burning lantern, or stand there until dawn. Or pay {Gold(PriceOfNight())} a night, and somebody else stands it.";
        }

        private string RoundInWords(ActorRecord speaker = null)
        {
            var round = _world.MainQuest.Round;
            var plan = EmberCrpg.Simulation.WorldDirector.TownPlan.Of(_world.Overland, StartingSettlement);
            int end = NightWatch.NextEnd(round);
            string bring = $"bring the watch back to {(WatchKeeper() is not { } keeper ? "a neighbour" : keeper == speaker ? "me" : keeper.Name)}";
            if (end < 0 || plan == null) return $"The light has been at both ends of the town. {Capital(bring)}.";
            string dark = NightWatch.NameOfEnd(plan, NightWatch.Ends(plan)[end]);
            return $"{Capital(dark)} is still dark. Walk there with your lantern burning, then {(end == 0 ? "to the other end, and " : string.Empty)}{bring}."
                + (Homecoming.IsWatchHour(_world.Time) ? string.Empty : $" It waits until {Homecoming.DuskHour}:00.");
        }

        private string PaidInWords()
        {
            var quest = _world.MainQuest;
            return (quest.NightsPaid == 0 ? "You have paid no gold for it. " : $"You have paid {Gold(quest.WatchGold)} for {NightWatch.Nights(quest.NightsPaid)}. ")
                + (quest.NightsOwed > 0 ? $"You still owe {NightWatch.Nights(quest.NightsOwed)}." : "You owe nothing more.");
        }

        private string GreetingOfTheWatch(ActorRecord speaker)
        {
            var quest = _world.MainQuest;
            if (LanternKeeper() == speaker) return "You went off without your lantern. I have it here for you.";
            if (!NightWatch.IsOwed(_world)) return null;
            if (speaker.Id.Equals(Homecoming.BodyOf(StartingSettlement, 0))) return Homecoming.IsWatchHour(_world.Time) ? "I keep a light in the window while you have the watch." : null;
            if (!HasTheWatch(speaker) || !Homecoming.IsWatchHour(_world.Time)) return null;
            if (quest.Round != null) return quest.Round.IsDone ? "Back already? Then tell me what you saw." : "You are not through yet. " + RoundInWords(speaker);
            if (NightWatch.MinutesToTheWatch(_world) > 0) return "You have had your night. Go and sleep.";
            return "There you are. " + (LanternRules.Burns(_world) ? "And you brought a light." : LanternRules.Carried(_world) != null ? "Light your lantern before you go." : "Where is your lantern?");
        }

        // What of the watch can be asked and done with this person here and now.
        private void AddWatchTopics(List<AskAboutTopic> topics)
        {
            var me = Speaker;
            if (me == null || !AtHome) return;
            if (LanternKeeper() == me) topics.Add(new AskAboutTopic(LanternTopic, "You have a lantern for me.", "The lantern.", TopicKind.Deed));
            if (!NightWatch.IsOwed(_world) || !IsOfTheWatch(me)) return;
            if (_nightPrice > 0)
            {
                for (int nights = 1; nights <= NightWatch.ForSale(_world); nights++)
                    topics.Add(new AskAboutTopic(PayTopic + nights, $"Here are {Gold(nights * _nightPrice)} for {NightWatch.Nights(nights)}.", "They will say that you paid.", TopicKind.Deed));
                topics.Add(new AskAboutTopic(KeepTopic, "No. I will keep my nights myself.", "Nothing changes.", TopicKind.Deed));
                return;
            }
            var round = _world.MainQuest.Round;
            if (HasTheWatch(me) && Homecoming.IsWatchHour(_world.Time) && (round != null || NightWatch.MinutesToTheWatch(_world) == 0))
            {
                if (round?.IsDone == true) topics.Add(new AskAboutTopic(BackTopic, "Here is your watch back.", "One night.", TopicKind.Deed));
                else
                {
                    if (round == null) topics.Add(new AskAboutTopic(WalkTopic, "I will walk the round with my lantern.", "To both ends of the town and back.", TopicKind.Deed));
                    topics.Add(new AskAboutTopic(StandTopic, "I will stand the watch until dawn.", $"One night, {RestHoursUntilDawn()} hours. It breaks off if somebody comes for you.", TopicKind.Deed));
                }
            }
            topics.Add(new AskAboutTopic(WatchTopic, "I am here for my night watch.", WatchInWords(me), TopicKind.Fact));
            if (NightWatch.MinutesToTheWatch(_world) is > 0 and <= GameTime.MinutesPerDay and var wait)
                topics.Add(new AskAboutTopic(DuskTopic, "I will wait here until the watch begins.", Capital(Lasting(wait)) + ". Waiting pays for nothing.", TopicKind.Deed));
            if (NightWatch.ForSale(_world) > 0) topics.Add(new AskAboutTopic(PriceTopic, "What if somebody else stands my nights?", "What it costs.", TopicKind.Deed));
        }

        private bool TryHandleWatchTopic(string topic)
        {
            var me = Speaker;
            int named = _nightPrice;
            if (topic != PriceTopic) _nightPrice = 0; // whatever else is chosen puts the price off the table
            switch (topic)
            {
                case LanternTopic: _currentDialogLine = TakeTheLantern(); return true;
                case WatchTopic: _currentDialogLine = WatchInWords(me); return true;
                case WalkTopic:
                    if (LanternRules.Carried(_world) == null) { _currentDialogLine = "Not without a light. " + LanternInWords() + " Or stand here until dawn, that takes none."; return true; }
                    NightWatch.Begin(_world, Town);
                    _currentDialogLine = "Then it is yours until you bring it back. " + RoundInWords(me) + " If a door stands open, shut it or tell me.";
                    return true;
                case StandTopic:
                    NightWatch.Begin(_world, Town);
                    BrokenOffBecause = _currentDialogLine = "You take the watch and stand by the square until it is light.";
                    ScreenRequestSignal.Request(NightWatchScreen);
                    return true;
                case BackTopic: _currentDialogLine = NightWatch.HandBack(_world, Town, me); TellTheNight(_currentDialogLine); return true;
                case DuskTopic:
                    BrokenOffBecause = _currentDialogLine = "You wait for the evening.";
                    BeginToWait((int)NightWatch.MinutesToTheWatch(_world));
                    return true;
                case PriceTopic: _currentDialogLine = NameThePrice(-1); return true;
                case KeepTopic: _currentDialogLine = "As you like. " + WatchInWords(me); return true;
            }
            if (!topic.StartsWith(PayTopic, System.StringComparison.Ordinal)) return false;
            bool paid = NightWatch.TryPay(_world, me, topic[topic.Length - 1] - '0', named, PriceOfNight(), out _currentDialogLine);
            if (paid) TellTheNight(_currentDialogLine);
            else if (NightWatch.ForSale(_world) > 0) _nightPrice = PriceOfNight(); // the terms as they are now
            return true;
        }

        private string NameThePrice(int nights)
        {
            int most = NightWatch.ForSale(_world), price = _nightPrice = most > 0 ? PriceOfNight() : 0;
            if (most < 1) return "You have begun the last one yourself. Finish your round.";
            if (nights == 0) nights = most;
            return $"{Gold(price)} a night, the wage of {NightWatch.PriceInWages} days: it has to be somebody who should be asleep. "
                + (nights > most ? $"There is gold to be taken for {NightWatch.Nights(most)} and not for more. " : nights > 0 ? $"{Capital(NightWatch.Nights(nights))} are {Gold(nights * price)}. " : string.Empty)
                + $"You have {_world.PlayerGold}. It is no fine and no bribe, but the town will know who stood and who paid.";
        }

        private void TellTheNight(string line)
        {
            var quest = _world.MainQuest;
            NarrateStory(quest.NightsOwed > 0 ? line : line + " Your oath is paid. " + NightWatch.HowItWasPaid(quest));
        }

        /// <summary>Dawn after a night on the square. Returns what there is to say about it.</summary>
        public string FinishNightWatch()
        {
            if (_world.MainQuest.Round is not { } round || !AtHome || Town == null) return "Day breaks.";
            string line = NightWatch.Stood(_world, Town, NightWatch.KeeperOf(_world, StartingSettlement, round.Night));
            TellTheNight(line);
            return line;
        }

        private void WalkTheRound(float x, float z)
        {
            if (_world.MainQuest?.Round != null && AtHome && Town != null && NightWatch.Walk(_world, Town, x, z) is { } said) LogCombat(said);
        }

        /// <summary>A sentence about the watch or the lantern, said to somebody or, without one, to the Dungeon Master. Null when it is
        /// about something else. Gold and the watch itself go from hand to hand, so at the table they are only explained.</summary>
        private string HearOfTheWatch(string text, ActorRecord speaker)
        {
            var wish = WatchSpeech.Read(text, out int nights);
            if (wish == WatchWish.None) return null;
            if (wish >= WatchWish.WhereLantern) return HearOfTheLantern(wish, speaker);
            var quest = _world.MainQuest;
            if (!quest.KeptPact || !quest.ReturnedHome) return wish == WatchWish.Pay && !OathIsOpen ? "You owe nobody a night of watch." : null;
            if (wish == WatchWish.AskPaid) return PaidInWords();
            if (!NightWatch.IsOwed(_world)) return WatchInWords(speaker);
            if (!IsOfTheWatch(speaker))
            {
                string who = WatchKeeper()?.Name ?? "a neighbour";
                if (wish == WatchWish.RefuseToPay) return $"Nobody takes gold that you do not hand over. You still owe {NightWatch.Nights(quest.NightsOwed)}.";
                if (wish != WatchWish.Pay) return WatchInWords(speaker);
                int most = NightWatch.ForSale(_world), many = nights == 0 ? most : System.Math.Max(1, nights);
                return many > most ? $"There is gold to be taken for {NightWatch.Nights(most)} and not for more." : $"Nothing is paid yet. {Capital(NightWatch.Nights(many))} cost {Gold(many * PriceOfNight())}, and you have {_world.PlayerGold}. Go to {who} in {HomeName} and say it there: only the watch takes gold for the watch.";
            }
            string id = wish == WatchWish.Walk ? WalkTopic : wish == WatchWish.Stand ? StandTopic : wish == WatchWish.Back ? BackTopic : null;
            if (wish == WatchWish.Pay || wish == WatchWish.AskPrice) return (wish == WatchWish.AskPrice ? WatchInWords(speaker) + " " : string.Empty) + NameThePrice(nights);
            _nightPrice = 0;
            if (wish == WatchWish.RefuseToPay) return $"Then keep them. You owe {NightWatch.Nights(quest.NightsOwed)}, and nobody takes gold that you do not hand over.";
            if (id != null && Topic(id) is { } topic) { Take(topic); return _currentDialogLine; }
            return WatchInWords(speaker);
        }

        private static readonly EmberCrpg.Simulation.Diagnostics.EmberLogger WatchLog = EmberCrpg.Simulation.Diagnostics.EmberLog.For("watch");
    }
}
