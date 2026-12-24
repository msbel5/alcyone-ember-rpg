using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Views;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        private EmberCrpg.Domain.Core.SiteId ResolveCombatSiteId(ActorRecord attacker, ActorRecord target)
        {
            if (_world.Sites == null) return default;
            ActorRecord anchor = attacker ?? target;
            if (anchor != null)
            {
                int bestDistance = int.MaxValue;
                EmberCrpg.Domain.Core.SiteId bestId = default;
                foreach (var site in _world.Sites.Records)
                {
                    var sitePosition = CenterOf(site);
                    var dx = sitePosition.X - anchor.Position.X;
                    var dz = sitePosition.Y - anchor.Position.Y;
                    int d = dx * dx + dz * dz;
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        bestId = site.Id;
                    }
                }
                if (!bestId.IsEmpty) return bestId;
            }
            // Fallback: first authored site, then default.
            foreach (var site in _world.Sites.Records)
            {
                return site.Id;
            }
            return default;
        }

        private static GridPosition CenterOf(SiteRecord site)
        {
            if (site == null) return default;
            return new GridPosition(
                (site.MinBound.X + site.MaxBound.X) / 2,
                (site.MinBound.Y + site.MaxBound.Y) / 2);
        }

        private static WorksiteKind WorksiteKindFor(string siteName)
        {
            if (string.Equals(siteName, "Furnace", System.StringComparison.Ordinal)
                || string.Equals(siteName, "Forge", System.StringComparison.Ordinal))
                return WorksiteKind.Furnace;
            if (string.Equals(siteName, "Hearth", System.StringComparison.Ordinal))
                return WorksiteKind.Bakery;
            if (string.Equals(siteName, "HarvestShed", System.StringComparison.Ordinal))
                return WorksiteKind.Field;
            return WorksiteKind.Generic;
        }

        /// <summary>F29: the struck target's hit-impact material — bestiary types by name prefix;
        /// the Warden sounds like its archetype's apex; everyone else thuds as flesh.</summary>
        private static string HitMaterialFor(ActorRecord target)
        {
            if (target?.Name != null && target.Name.StartsWith("Warden of", System.StringComparison.Ordinal))
            {
                var apex = EmberCrpg.Simulation.Bestiary.WorldBestiaryCatalog.Find(
                    EmberCrpg.Simulation.Bestiary.WorldBestiaryCatalog.ApexKeyFor(
                        EmberCrpg.Presentation.Ember.WorldDirector.RuntimeDungeonLayoutInfo.ArchetypeName));
                if (apex != null) return apex.HitMaterial;
            }
            return EmberCrpg.Simulation.Bestiary.WorldBestiaryCatalog.HitMaterialForName(target?.Name);
        }

        /// <summary>
        /// F28 WARD: the resolver's defender-mitigation seam, bound to the PLAYER's shield-buff
        /// bag (cast writes it, the tick decays it, the save round-trips it). Consumes ward
        /// magnitude before health. The caller says what the ward ate, in the line about the blow.
        /// </summary>
        private int AbsorbWithPlayerWard(int incomingDamage)
        {
            var wardBag = _world?.PlayerShieldBuffs;
            if (wardBag == null || incomingDamage <= 0) return incomingDamage;
            return new EmberCrpg.Simulation.Magic.ShieldBuffService().AbsorbDamage(wardBag, incomingDamage).RemainingDamage;
        }

    }
}
