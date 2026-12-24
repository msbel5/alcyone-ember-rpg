using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Magic;
using EmberCrpg.Simulation.Living;

// Design note:
// SpellTargetValidator is the deterministic Sprint 5 target/route gate that sits between the cast
// validation (mana spend) and the effect resolver. It refuses target shapes the resolver cannot honour
// yet (area kinds) and routes the supported shapes (CasterSelf, Touch, SingleTarget) to a concrete
// ActorRecord so the resolver does not have to second-guess its input.
// Inputs: SpellDefinition, caster ActorRecord, optional requested ActorRecord target.
// Outputs: SpellTargetValidationResult with the routed target on success, deterministic refusal on failure.
// Bible reference: EMBER_VISION_BIBLE.md §3 Layer 3 (Unity-free Domain/Simulation),
// MASTER_MECHANICS_BIBLE.md §14 targetMultiplier (target taxonomy),
// EMBER_VISION_BIBLE.md §8 Sprint 5 (deterministic mechanics, area systems land later).
namespace EmberCrpg.Simulation.Magic
{
    /// <summary>Pure deterministic validator that routes a spell to its concrete target actor.</summary>
    public sealed class SpellTargetValidator
    {
        /// <param name="castFrom">Where the caster's live body stands. With it the rules of the walked world hold:
        /// metres in a straight line, a clear view, and an arm's length for a touch, which the caster may turn on
        /// itself. Without it the authored grid rules hold, measured from the caster's record.</param>
        public SpellTargetValidationResult Validate(SpellDefinition spell, ActorRecord caster, ActorRecord requestedTarget,
            GridPosition? castFrom = null, IWorldNavigability nav = null)
        {
            if (spell == null)
                return SpellTargetValidationResult.Fail(SpellTargetValidationError.InvalidSpell, null, "No spell supplied for target validation.");
            if (caster == null)
                return SpellTargetValidationResult.Fail(SpellTargetValidationError.InvalidCaster, spell, "No caster supplied for target validation.");
            if (!caster.IsAlive)
                return SpellTargetValidationResult.Fail(SpellTargetValidationError.InvalidCaster, spell, $"{caster.Name} cannot target while incapacitated.");

            if (castFrom.HasValue && (spell.TargetKind == SpellTargetKind.Touch || spell.TargetKind == SpellTargetKind.SingleTarget))
                return ValidateInTheWorld(spell, caster, requestedTarget, castFrom.Value, nav);

            switch (spell.TargetKind)
            {
                case SpellTargetKind.CasterSelf:
                    return ValidateCasterSelf(spell, caster, requestedTarget);
                case SpellTargetKind.Touch:
                    return ValidateTouch(spell, caster, requestedTarget);
                case SpellTargetKind.SingleTarget:
                    return ValidateSingleTarget(spell, caster, requestedTarget);
                case SpellTargetKind.AreaAroundCaster:
                case SpellTargetKind.AreaAtRange:
                    return SpellTargetValidationResult.Fail(
                        SpellTargetValidationError.UnsupportedTargetKind,
                        spell,
                        $"{spell.DisplayName} uses {spell.TargetKind} targeting which is not supported until area resolution lands.");
                default:
                    return SpellTargetValidationResult.Fail(
                        SpellTargetValidationError.UnsupportedTargetKind,
                        spell,
                        $"{spell.DisplayName} declares an unsupported target kind ({spell.TargetKind}).");
            }
        }

        private static SpellTargetValidationResult ValidateInTheWorld(SpellDefinition spell, ActorRecord caster, ActorRecord target,
            GridPosition from, IWorldNavigability nav)
        {
            bool touch = spell.TargetKind == SpellTargetKind.Touch;
            bool self = target != null && target.Id.Equals(caster.Id);
            if (target == null || !target.IsAlive || (self && !touch))
                return SpellTargetValidationResult.Fail(SpellTargetValidationError.InvalidTarget, spell, $"{spell.DisplayName} needs a living target.");
            if (self)
                return SpellTargetValidationResult.Ok(spell, caster, $"{spell.DisplayName} routed to caster {caster.Name}.");

            int dx = from.X - target.Position.X, dy = from.Y - target.Position.Y;
            int reach = spell.RangeInTiles + 1; // the crosshair has measured the metres, a body may lag a cell behind
            if (touch ? !HostilePursuit.InReach(null, from, target.Position) : spell.RangeInTiles > 0 && dx * dx + dy * dy > reach * reach)
                return SpellTargetValidationResult.Fail(
                    touch ? SpellTargetValidationError.TargetNotAdjacent : SpellTargetValidationError.TargetOutOfRange,
                    spell,
                    $"{spell.DisplayName} cannot reach {target.Name}.");
            if (!Sight.Clear(nav, from, target.Position))
                return SpellTargetValidationResult.Fail(SpellTargetValidationError.NoClearView, spell, $"Something stands between {caster.Name} and {target.Name}.");
            return SpellTargetValidationResult.Ok(spell, target, $"{spell.DisplayName} routed to {target.Name}.");
        }

        private static SpellTargetValidationResult ValidateCasterSelf(SpellDefinition spell, ActorRecord caster, ActorRecord requestedTarget)
        {
            if (requestedTarget != null && !caster.Id.Equals(requestedTarget.Id))
                return SpellTargetValidationResult.Fail(
                    SpellTargetValidationError.WrongTargetForSelfSpell,
                    spell,
                    $"{spell.DisplayName} only affects {caster.Name}.");

            return SpellTargetValidationResult.Ok(spell, caster, $"{spell.DisplayName} routed to caster {caster.Name}.");
        }

        private static SpellTargetValidationResult ValidateTouch(SpellDefinition spell, ActorRecord caster, ActorRecord requestedTarget)
        {
            if (requestedTarget == null)
                return SpellTargetValidationResult.Fail(
                    SpellTargetValidationError.InvalidTarget,
                    spell,
                    $"{spell.DisplayName} requires a touch target.");
            if (!requestedTarget.IsAlive)
                return SpellTargetValidationResult.Fail(
                    SpellTargetValidationError.InvalidTarget,
                    spell,
                    $"{spell.DisplayName} cannot touch {requestedTarget.Name} (incapacitated).");

            var distance = caster.Position.ManhattanDistanceTo(requestedTarget.Position);
            if (distance != 1)
                return SpellTargetValidationResult.Fail(
                    SpellTargetValidationError.TargetNotAdjacent,
                    spell,
                    $"{spell.DisplayName} requires an orthogonally adjacent target (distance={distance}).");

            return SpellTargetValidationResult.Ok(spell, requestedTarget, $"{spell.DisplayName} routed to touched {requestedTarget.Name}.");
        }

        private static SpellTargetValidationResult ValidateSingleTarget(SpellDefinition spell, ActorRecord caster, ActorRecord requestedTarget)
        {
            if (requestedTarget == null)
                return SpellTargetValidationResult.Fail(
                    SpellTargetValidationError.InvalidTarget,
                    spell,
                    $"{spell.DisplayName} requires a single target.");
            if (!requestedTarget.IsAlive)
                return SpellTargetValidationResult.Fail(
                    SpellTargetValidationError.InvalidTarget,
                    spell,
                    $"{spell.DisplayName} cannot target {requestedTarget.Name} (incapacitated).");

            if (spell.RangeInTiles > 0)
            {
                var distance = caster.Position.ManhattanDistanceTo(requestedTarget.Position);
                if (distance > spell.RangeInTiles)
                    return SpellTargetValidationResult.Fail(
                        SpellTargetValidationError.TargetOutOfRange,
                        spell,
                        $"{spell.DisplayName} cannot reach {requestedTarget.Name} (distance={distance}, range={spell.RangeInTiles}).");
            }

            return SpellTargetValidationResult.Ok(spell, requestedTarget, $"{spell.DisplayName} routed to {requestedTarget.Name}.");
        }
    }
}
