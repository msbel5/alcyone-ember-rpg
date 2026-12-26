using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>What the player says aloud in the world. Who hears it and what they make of it is settled in PublicSpeech. This
    /// lets them look up, answer by the rules and be heard from where they stand.</summary>
    public sealed partial class DomainSimulationAdapter
    {
        private const long LooksUpFor = 3;
        private readonly Dictionary<ulong, long> _looksUp = new Dictionary<ulong, long>(); // until that minute

        /// <param name="faced">Whoever the player looks at, or empty.</param>
        /// <returns>Null when nobody could say anything. Its words are kept nowhere.</returns>
        public Utterance SayAloud(string words, Loudness loud, ActorId faced = default)
        {
            if (!TryGetPlayer(out var player) || !player.IsAlive) return null;
            var said = PublicSpeech.Say(_world, Town, PlayerCombatPosition(player), words, loud, faced, IsInThisPlace, WorldDirector.RuntimeWeatherMirror.Raining);
            if (said == null) return null;
            _looksUp.Clear();
            foreach (var row in said.Listeners)
                if (row.Who.ActionState.CurrentAction != ActorActionType.Sleep) _looksUp[row.Who.Id.Value] = _world.Time.TotalMinutes + LooksUpFor;
            if (said.Addressed != null && said.Answer != null)
            {
                LogCombat($"{said.Addressed.Name}: “{said.Answer}”");
                ulong voice = VoiceKeyOf(said.Addressed.Id);
                Audio.SpeechDirector.SetSpeaker(voice, LikenessOf(said.Addressed.Id)?.Woman, Views.ActorView.Of(said.Addressed.Id.Value));
                Audio.SpeechDirector.FeedFinal(voice, said.Answer);
            }
            else if (said.Addressed != null && !said.OpensATalk) LogCombat($"{said.Addressed.Name} looks round for the voice.");
            else if (said.Addressed == null) LogCombat(said.Listeners.Count == 0 ? "Nobody hears you." : said.Listeners.Any(row => row.Level >= Heard.SomeWords) ? "Heads turn, but nobody feels meant." : "Somebody has heard a voice, and no more.");
            if (said.Bystander != null && !said.OpensATalk) HudNotice.Show($"{said.Bystander.Name}: “{said.Aside}”"); // in a talk there is one voice at a time
            return said;
        }

        private bool LooksUp(ActorRecord actor) => _looksUp.TryGetValue(actor.Id.Value, out long until) && _world.Time.TotalMinutes < until;

        /// <summary>What a microphone may expect to hear in this place: who is about, and what one can say.</summary>
        public string LikelyWords()
        {
            var here = CurrentSettlementOrStart;
            var names = _world.NpcSeeds.Where(seed => seed != null && seed.Home.Equals(here) && !TownFolk.IsFolk(seed.Id)).Select(seed => seed.Name.Split(' ')[0]).Distinct().Take(14).ToList();
            if (_world.Overland != null && _world.Overland.TryGetSettlement(here, out var place)) names.Add(place.Name);
            return "In the town: innkeeper, guard, healer, smith, merchant, farmer, temple, ossuary, caravan. Light the lantern. Put out the lantern. Close the door. Knock on the door. "
                + "Buy bread. Sell two candles. Wait until dusk. Three nights of the watch. Gold for the wounds. " + string.Join(", ", names) + ".";
        }
    }
}
