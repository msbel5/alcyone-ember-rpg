using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed record ThingDeed(DeedCommand Wish, string Label, string Note, bool Possible);
    public sealed record ThingRow(EmberCrpg.Domain.Core.ItemId Id, string Name, int Quantity, string Note);
    /// <param name="Inside">What lies in an open chest, null for everything else.</param>
    /// <param name="Pack">What the player could put there, null where nothing can be put.</param>
    public sealed record ThingPage(string Title, ThingDeed[] Deeds, ThingRow[] Inside, ThingRow[] Pack);

    /// <summary>What the player does with their hands. The rules are in DeedRules. This says who acts and where the body
    /// stands, writes one line of log for each decision and tells what came of it.</summary>
    public sealed partial class DomainSimulationAdapter
    {
        private static readonly EmberLogger DeedLog = EmberLog.For("deed");
        private TownScene _townScene;

        /// <summary>The town as one lays hands on it, or null in open land.</summary>
        public TownScene Town
        {
            get
            {
                if (_town == null || _world.OpenLand != null) return null;
                if (_townScene?.Plan != _town) _townScene = new TownScene(_town, CurrentSettlementOrStart, BillboardOrigin());
                return _townScene;
            }
        }

        /// <summary>The player as somebody who can do something here, or null.</summary>
        public DeedScene Hands => Town != null && _bodyMetres is { } body && TryGetPlayer(out var player)
            ? new DeedScene(_world, Town, player, body.X, body.Z, IsInThisPlace, _bodyFloor) : null;

        public bool Reaches(FixtureId id) => Hands is { } at && (id.Kind == FixtureKind.Crop ? CropRules.IsInReach(at, id) : id.Kind == FixtureKind.Seal ? SealRules.IsInReach(at) : TownThings.TryFind(at.Town, id, out var thing) && at.Reaches(thing));

        /// <summary>What the interact key does with this thing, and why it does nothing when it does not.</summary>
        public (Deed Verb, string Prompt, string Obstacle, bool HasMore) OfferOf(FixtureId id)
        {
            var at = Hands;
            if (at != null && id.Kind == FixtureKind.Animal)
            {
                var animal = AnimalRules.Find(at, id);
                if (animal == null) return default;
                var verb = AnimalRules.Offered(at, animal);
                return (verb, DeedNames.Phrase(verb, "the " + animal.Kind), DeedRules.Judge(at, new DeedCommand(verb, id)).Refusal, false);
            }
            if (at == null || DeedRules.DeedsFor(at, id) is not { Count: > 0 } deeds) return default;
            string name = DeedNames.Of(at, id);
            var verdict = deeds[0] == Deed.Put ? DeedVerdict.Fine : DeedRules.Judge(at, new DeedCommand(deeds[0], id)); // what is put there is chosen on the page
            return (deeds[0], DeedNames.Phrase(deeds[0], name), verdict.Refusal == null ? null : char.ToUpperInvariant(name[0]) + name.Substring(1) + ". " + verdict.Refusal, deeds.Count > 1);
        }

        // What the hand does to it. That it opens or falls shut is heard from the door itself.
        private void DoorIsHeard(DeedScene at, DeedCommand wish)
        {
            if (!TownThings.TryFind(at.Town, wish.Target, out var door)) return;
            bool broken = _world.Fixtures.Find(wish.Target) is { Damage: not FixtureDamage.None };
            WorldDirector.DoorSound? sound = wish.Verb switch
            {
                Deed.Knock => WorldDirector.DoorSound.Knock,
                Deed.Pick or Deed.Unlock => WorldDirector.DoorSound.Pick,
                Deed.Force or Deed.Break => broken ? WorldDirector.DoorSound.Break : WorldDirector.DoorSound.Hold,
                _ => null,
            };
            if (sound is { } heard) WorldDirector.RuntimeAudioDirector.PlayDoor(heard, new UnityEngine.Vector3(door.X, 1.2f, door.Z));
        }

        private System.Func<string> _confirmBed;
        private DeedCommand _bedRequest;

        public DeedResult Do(DeedCommand wish)
        {
            var confirmBed = _confirmBed;
            _confirmBed = null;
            var at = Hands;
            // Ownership, occupancy and reach still explain a refusal even without a valid room quote.
            if (wish.Verb == Deed.Sleep && wish.Agreed && (confirmBed == null || !_bedRequest.Target.Equals(wish.Target)))
            {
                var verdict = DeedRules.Judge(at, wish);
                return verdict.Possible ? new DeedResult(false, "expired", "Ask for the room again.")
                    : new DeedResult(false, verdict.Reason, verdict.Refusal);
            }
            var result = at == null ? new DeedResult(false, "nowhere", "There is nothing like that out here.") : DeedRules.Do(at, wish);
            if (result.Done && wish.Target.Kind == FixtureKind.Door) DoorIsHeard(at, wish);
            if (result.Done && wish.Target.Kind == FixtureKind.Crop) PublishFieldMirror(); // the bed is bare now, and not with the next minute
            if (result.Done && wish.Target.Kind == FixtureKind.Seal && wish.Verb != Deed.Look) TheSealIsOpen();
            if (wish.Verb == Deed.Sleep && result.Reason == "consent")
            {
                _bedRequest = wish;
                result = new DeedResult(false, "consent", OfferBed(out _confirmBed));
            }
            else if (result.Done && wish.Verb == Deed.Sleep)
            {
                long before = _world.Time.TotalMinutes;
                var answer = confirmBed?.Invoke() ?? "Ask for the room again.";
                bool slept = _world.Time.TotalMinutes > before;
                result = new DeedResult(slept, slept ? "ok" : "declined", answer);
            }
            DeedLog.Info($"action={wish.Verb} actor={at?.Actor.Id.Value ?? 0} target={wish.Target} item={wish.Item.Value} quantity={wish.Quantity} "
                + $"result={(result.Done ? "done" : "denied")} reason={result.Reason} crime={result.Crime} tick={_world.Time.TotalMinutes}");
            LogCombat(result.Text);
            TellCrime(result.Crime);
            if (result.Crime != CrimeOutcome.NoCrime) TheHouseStirs();
            return result;
        }

        // The deed that was told with its odds and waits for a yes. Anything else in between withdraws it.
        private DeedCommand? _offeredDeed;

        /// <summary>A sentence that says what the player does with a thing here. It finds the same thing the key would find
        /// and does the same with it. False when it is about something else.</summary>
        private bool TryDeedInWords(string text, out string result)
        {
            result = null;
            var offered = _offeredDeed;
            _offeredDeed = null;
            bool compound = DeedWords.IsCompound(text, out var wish);
            if (!compound && !DeedWords.TryParse(text, out wish) || !(Hands is { } at)) return false;
            if (!DeedFinder.TryFind(at, wish, out var command, out result)) return false;
            if (compound)
            {
                result = "One step at a time. " + (result ?? OfferDeed(at, command, false));
                return true;
            }
            if (result != null) return true;
            // "Anyway" is a yes to what was just told, and to nothing else.
            bool agreed = command.Agreed && offered is { } told && told.WithConsent().Equals(command);
            var done = Do(new DeedCommand(command.Verb, command.Target, command.Item, command.Quantity, agreed));
            result = done.Reason == "consent" ? done.Text + " " + OfferDeed(at, command, true) : done.Text;
            if (done.Done) WorldDirector.RuntimeThing.Happened(command);
            return true;
        }

        private string OfferDeed(DeedScene at, DeedCommand command, bool warned)
        {
            string name = DeedNames.Of(at, command.Target);
            string phrase = "I " + char.ToLowerInvariant(DeedNames.Phrase(command.Verb, name)[0]) + DeedNames.Phrase(command.Verb, name).Substring(1);
            if (command.Verb == Deed.Take && command.Target.Kind != FixtureKind.Crop) phrase = "I take the " + NameOfGoods(at, command);
            if (warned)
            {
                phrase += " " + DeedWords.Anyway;
                _offeredDeed = new DeedCommand(command.Verb, command.Target, command.Item, command.Quantity);
            }
            _pendingFateFollowups = new System.Collections.Generic.List<string> { phrase };
            return warned ? $"Say “{phrase}” to do it." : $"You could try “{phrase}”.";
        }

        private static string NameOfGoods(DeedScene at, DeedCommand command)
        {
            var item = command.Target.IsEmpty ? at.World.LooseItems.Find(loose => loose.Item.Id.Equals(command.Item))?.Item : at.World.Fixtures.Find(command.Target)?.Contents?.FindById(command.Item);
            string name = item?.DisplayName.ToLowerInvariant() ?? "it";
            return command.Quantity > 1 ? command.Quantity + " " + name : name;
        }

        /// <summary>Everything the page of a thing shows. Reading it changes nothing.</summary>
        public ThingPage ReadThing(FixtureId id)
        {
            var at = Hands;
            if (at != null && id.Kind == FixtureKind.Animal && AnimalRules.Find(at, id) is { } animal)
            {
                var may = new System.Collections.Generic.List<ThingDeed>();
                foreach (var verb in animal.StrayedAt != 0L ? new[] { Deed.Lead, Deed.Pet } : new[] { Deed.Pet })
                {
                    var wish = new DeedCommand(verb, id);
                    var verdict = DeedRules.Judge(at, wish);
                    may.Add(new ThingDeed(wish, DeedNames.Phrase(verb, "the " + animal.Kind), verdict.Refusal ?? verdict.Stakes, verdict.Possible));
                }
                return new ThingPage("The " + animal.Kind, may.ToArray(), null, null);
            }
            if (at == null || DeedRules.DeedsFor(at, id) is not { Count: > 0 } known) return null;
            string name = DeedNames.Of(at, id);
            var state = _world.Fixtures.Find(id);
            bool isOpenChest = id.Kind == FixtureKind.Chest && state?.Open == true;
            var deeds = new System.Collections.Generic.List<ThingDeed>();
            foreach (var verb in known)
            {
                if (verb == Deed.Put || verb == Deed.Look && isOpenChest) continue; // the lists below do that
                var wish = new DeedCommand(verb, id);
                var verdict = DeedRules.Judge(at, wish);
                string note = verb == Deed.Look && id.Kind == FixtureKind.Seal && verdict.Possible ? EmberCrpg.Simulation.Quest.LastWatch.BeforeTheSeal(_world, id.Town) : verdict.Refusal ?? verdict.Stakes; // one looks before one chooses
                deeds.Add(new ThingDeed(wish, DeedNames.Phrase(verb, name), note, verdict.Possible));
            }
            return new ThingPage(char.ToUpperInvariant(name[0]) + name.Substring(1), deeds.ToArray(),
                isOpenChest ? ThingRows(state.Contents, at) : null, isOpenChest || id.Kind == FixtureKind.Table ? ThingRows(_world.PlayerInventory, at) : null);
        }

        /// <summary>The same for something that lies about.</summary>
        public ThingPage ReadLoose(DeedCommand take)
        {
            var at = Hands;
            var loose = at == null ? null : LooseItemRules.Find(at, take.Item);
            if (loose == null) return null;
            var verdict = DeedRules.Judge(at, take);
            return new ThingPage(loose.Item.DisplayName, new[] { new ThingDeed(new DeedCommand(take.Verb, take.Target, take.Item, take.Quantity), "Take it", verdict.Refusal ?? verdict.Stakes, verdict.Possible) }, null, null);
        }

        private ThingRow[] ThingRows(EmberCrpg.Domain.Inventory.InventoryState goods, DeedScene at) => System.Linq.Enumerable.ToArray(
            System.Linq.Enumerable.Select(goods.Items, item => new ThingRow(item.Id, item.DisplayName, item.Quantity,
                item.Owner.IsEmpty || item.Owner.Equals(at.Actor.Id) ? null : "not yours")));

        // Whether nobody saw it is not told: one cannot know that.
        private void TellCrime(CrimeOutcome crime, string seen = "Somebody saw that.")
        {
            if (crime != CrimeOutcome.Fined && crime != CrimeOutcome.Seen) return;
            EnsureWatchOfficers(); // a witness needs someone to tell
            LogCombat(crime == CrimeOutcome.Fined ? $"The watch saw that. It wants {_world.PlayerBountyGold} gold from you." : seen + " The watch may hear of it.");
        }

        // Whoever was startled looks up and speaks with the next picture. What they do then takes its minutes.
        private void TheHouseStirs()
        {
            foreach (var alarm in _world.Alarms) _looksUp[alarm.Person.Value] = _world.Time.TotalMinutes + LooksUpFor;
            PublishEventEchoes(); // the figures follow with every picture anyway
        }

        // Somebody calls out. What the player hears of it depends on how far and behind which walls they stand, and whose voice it is
        // on whether they see and know them. The direction is told in words as well, for whoever plays without sound.
        private void HearACry(EmberCrpg.Domain.Core.ActorId who, string words, Loudness loud)
        {
            if (!TryGetGuidancePlayerPosition(out var ear) || !_world.Actors.TryGet(who, out var actor) || !IsInThisPlace(actor)) return;
            var level = Hearing.At(_world, Town, actor.Position, loud, ear);
            if (level == Heard.Nothing) return;
            bool seen = actor.Position.ChebyshevDistanceTo(ear) <= 14 && EmberCrpg.Domain.Core.Sight.Clear(_world.NavView, ear, actor.Position);
            string whose = !seen ? "A voice from the " + DirectionFromPlayer(actor) : Household.KnowsVisitor(_world, who) ? actor.Name : "Somebody";
            string line = level == Heard.EveryWord ? $"{whose}: “{words}”" : level == Heard.SomeWords ? $"{whose}: “… {words.Substring(words.LastIndexOf(' ', System.Math.Max(0, words.Length - 6)) + 1)}”" : $"{whose}. You cannot make out a word.";
            UI.InGame.HudNotice.Show(line);
            if (level != Heard.EveryWord || _conversation != null) return; // in a talk there is one voice at a time
            ulong voice = VoiceKeyOf(who);
            Audio.SpeechDirector.SetSpeaker(voice, LikenessOf(who)?.Woman, Views.ActorView.Of(who.Value));
            Audio.SpeechDirector.FeedFinal(voice, words);
        }

        // Somebody may come upon the player where they should not be, long after the deed.
        private void MeetWhoeverWakes()
        {
            if (!(Hands is { } at)) return;
            int alarms = _world.Alarms.Count;
            FirstReaction.Minute(at);
            if (_world.Alarms.Count > alarms) TheHouseStirs();
            var found = CaughtRules.FindOut(at);
            if (found == CrimeOutcome.NoCrime) return;
            DeedLog.Info($"action=caught actor={at.Actor.Id.Value} house={at.House} result=done reason=found crime={found} tick={_world.Time.TotalMinutes}");
            TellCrime(found, "Somebody has found you here.");
        }
    }
}
