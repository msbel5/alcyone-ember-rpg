using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FIELD-02: TALK-01 and 02 on the page itself, with the same person at home, on the road, in the delve, after a load and back.</summary>
    public sealed class TalkPageTests : Swordplay
    {
        private static List<Button> Options => Page().Query<Button>().ToList().Where(b => Regex.IsMatch(b.text ?? string.Empty, @"^\d+\. ")).ToList();
        private static string Words(Button option) => option.text.Substring(option.text.IndexOf(' ') + 1);
        private static bool Grey(Button option) => option.Query<Label>().ToList().Any(mark => mark.text == "asked");
        private static bool Deed(string words) => words == "Will you travel with me?" || words == "It is time we parted ways.";

        // Every line of the page once, and nothing on it is a word of the program.
        private IEnumerator AskEverything(ActorId who, string where, ICollection<string> known)
        {
            yield return TalkTo(who);
            foreach (var option in Options.Where(o => known.Contains(Words(o)))) Assert.That(Grey(option), Is.True, $"{where}: '{Words(option)}' was asked before");
            var all = Options.Select(Words).ToList();
            foreach (string words in all.Where(words => !Deed(words)))
            {
                yield return Click(Options.First(o => Words(o) == words));
                yield return Frames(4);
                Assert.That(Everything, Does.Not.Contain("_").And.Not.Contain("moment has passed"), $"{where}: {words}");
                Assert.That(Options.Where(o => Words(o) == words).Select(Grey), Is.EqualTo(new[] { true }), $"{where}: '{words}' stays, and is grey");
                known.Add(words);
            }
            Note($"{where}: " + string.Join(" / ", Options.Select(o => Words(o) + (Grey(o) ? " [asked]" : string.Empty))));
            PlayerRoutes.Picture("talk " + where);
            yield return Frames(2);
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
        }

        [UnityTest]
        public IEnumerator TheSage_AtHome_OnTheRoad_AfterALoad_AndBack()
        {
            yield return NewAdventure();
            ulong home = Game.CurrentSettlementKey;
            var sage = Residents.BodyOf(World.NpcSeeds.First(n => n.Role == NpcRole.Sage && n.Home.Value == home).Id);
            var known = new HashSet<string>();
            yield return AskEverything(sage, "at home", known);
            yield return AskEverything(sage, "at home again", known);

            // Whether they come along is a matter of dice. Here they do.
            Assert.That(CompanionService.TryRecruit(World, sage, World.Actors.Get(sage).Position, out var reason), Is.True, reason);
            yield return TravelTo(World.MainQuest.FinalDelveId);
            var here = new HashSet<string>(known.Where(words => !words.Contains("old tunnels") && words != "Any news?")); // it is under their feet now
            yield return AskEverything(sage, "in the delve", here);
            Assert.That(here, Has.No.Member("What can you tell me about the old tunnels?"));
            yield return Tap(Keys.f5Key);
            yield return Frames(10);
            var before = Rig;
            yield return Tap(Keys.f9Key);
            yield return Until(() => Rig != before && Rig != null, "the load");
            yield return TheWorldStands();
            yield return AskEverything(sage, "in the delve after a load", here);
            yield return TravelTo(home);
            known.Remove("Any news?");
            yield return AskEverything(sage, "back home", known);
        }
    }
}
