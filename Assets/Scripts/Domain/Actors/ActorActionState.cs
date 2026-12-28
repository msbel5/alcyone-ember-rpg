using System;
using EmberCrpg.Domain.Core;

namespace EmberCrpg.Domain.Actors
{
    /// <summary>Aktörün üst niyeti. Save'e int olarak yazılır: değerler SABİTTİR, silme/yeniden numaralama yasak.</summary>
    /// <remarks>W33: Plant/Harvest ayrı değerlerdir (tek "Farm" değil) — zincir çatalı NextLink'te
    /// bu MEVCUT alandan çözülür, ek saved alt-mod alanı gerekmez (W33-01 §2.1).</remarks>
    // W34: Rest/Work appended (docs/ruh/w34/04 §0 numbering; naming per docs/ruh/w34/01 §2 + 02 §4).
    // W36 GUARD+COMBAT: Watch (guard's beat), Hunt (enemy's prey loop) — append-only, values saved.
    public enum ActorIntent
    {
        None = 0, Eat = 1, Plant = 2, Harvest = 3, Rest = 4, Work = 5, Watch = 6, Hunt = 7,
        // PRD-04 companion cutover (append-only; persisted numeric values):
        GuardCompanion = 8, FollowPlayer = 9,
        // PRD-05 witness/guard cutover:
        ReportCrime = 10, Pursue = 11,
        // FRP-49: startled in their own house, or called for help
        Alarm = 12,
    }

    /// <summary>Tipli eylem kimliği. UI bu değeri VERBATIM okur (RUH_TESHIS §10: activity == CurrentAction).</summary>
    public enum ActorActionType
    {
        None = 0, MoveToFood = 1, TakeFood = 2, ConsumeFood = 3,
        // W33 FARM slice (append-only; values are saved as ints and MUST stay fixed):
        MoveToPlot = 4, PlantSeed = 5, HarvestCrop = 6, HaulCrop = 7,
        // W34 SLEEP slice (append-only; values are saved as ints and MUST stay fixed):
        MoveToBed = 8, Sleep = 9,
        // W34 WORK slice (append-only; values are saved as ints and MUST stay fixed):
        MoveToWorksite = 10, PerformWork = 11,
        // W36 GUARD+COMBAT slice (append-only; values are saved as ints and MUST stay fixed):
        // OnWatch = guard walks-the-beat single action (MoveToPost + stand-post fused, HaulCrop mould).
        // Hunt / StrikeQuarry form the shared approach->strike loop used by Enemy Hunt intent
        // (Chase for a Guard's pursuit is the same body, dispatched from the pursuit ledger).
        OnWatch = 12, Hunt = 13, StrikeQuarry = 14,
        // PRD-04: guard reuses Hunt/StrikeQuarry; only follow needs a new projected verb.
        FollowPlayer = 15,
        // PRD-05: report and pursuit movement are explicit projected actions.
        ReportCrime = 16, Pursue = 17,
        // FRP-49: up to a stranger to have it out with them, or away from one
        Confront = 18, Flee = 19,
    }

    /// <summary>
    /// Eylem fazı. Succeeded/Failed TEK advancement'lık devri-teslim halleridir:
    /// bir sonraki advancement bunları tüketip ya zincirin sıradaki action'ını başlatır ya da Idle'a döner.
    /// </summary>
    public enum ActionPhase { None = 0, Running = 1, Succeeded = 2, Failed = 3 }

    /// <summary>Neden başarısız oldu — hikâyenin hammaddesi ("Mehmet ekmeği kaptı" = ReservationLost).</summary>
    /// <remarks>Append-only (save'e int yazılır). SourceDrained: rezervasyona rağmen pile harici yazarca boşaldı (W32-03 §7).</remarks>
    public enum ActionFailureReason
    {
        None = 0, NoFoodFound = 1, ReservationLost = 2, Unreachable = 3, Interrupted = 4, TimedOut = 5, SourceDrained = 6,
        PlotTaken = 7,   // W33: plot'ta beklenmeyen bitki — benden önce ekilmiş / doğrulama kaybı
        CropGone = 8,    // W33: hasat hedefi bitki yok ya da artık harvestable değil
        JobLost = 9,     // W34 WORK: claim süpürüldü / job iptal / başkasına geçti (uyku YENİ değer eklemez)
        WorksiteGone = 10, // W34 WORK: ocak söndü / worksite kaydı silindi ya da kind uyuşmaz
        TargetGone = 11, // PRD-05: a durable actor target disappeared or died
    }

    /// <summary>Karar sistemi yeni intent atamadan önce buna bakmak ZORUNDADIR.</summary>
    public enum ActionInterruptPolicy { Interruptible = 0, NonInterruptible = 1 }

    // Design note:
    // ActorActionState is the actor's persistent mind for W32: intent + current action + phase.
    // CONSTRAINT (save/backward-compat): default(ActorActionState) MUST equal Idle and MUST be
    // the all-zero bit pattern — pre-W32 saves deserialize missing fields to 0 and load as Idle.
    // CONSTRAINT (determinism): pure data, no Unity/IO/RNG; transitions are pure functions.
    /// <summary>Kalıcı zihin durumu: niyet + mevcut eylem + faz + hedefler + ilerleme.</summary>
    public readonly struct ActorActionState : IEquatable<ActorActionState>
    {
        // CONSTRAINT ("None => all zero"): with CurrentAction == None every action-scoped field
        // must be zero (CurrentIntent may be set: the ForIntent handover). Silent fixup would be
        // a determinism leak, so violations die loudly here and the load path normalizes to Idle.
        private ActorActionState(
            ActorIntent currentIntent,
            ActorActionType currentAction,
            ActionPhase phase,
            ItemId targetItemId,
            SiteId targetSiteId,
            ActorId targetActorId,
            ReservationId reservationId,
            int progressTicks,
            long startedAtMinutes,
            int carriedUnits,
            string carriedMatterTag,
            ActionFailureReason failureReason,
            ActionInterruptPolicy interruptPolicy)
        {
            if (currentAction == ActorActionType.None
                && (phase != ActionPhase.None || !targetItemId.IsEmpty || !targetSiteId.IsEmpty
                    || !targetActorId.IsEmpty || !reservationId.IsEmpty
                    || progressTicks != 0 || startedAtMinutes != 0L
                    || carriedUnits != 0 || !string.IsNullOrEmpty(carriedMatterTag)
                    || failureReason != ActionFailureReason.None))
                throw new InvalidOperationException("ActorActionState invariant: None action requires all action fields zero.");

            CurrentIntent = currentIntent;
            CurrentAction = currentAction;
            Phase = phase;
            TargetItemId = targetItemId;
            TargetSiteId = targetSiteId;
            TargetActorId = targetActorId;
            ReservationId = reservationId;
            ProgressTicks = progressTicks;
            StartedAtMinutes = startedAtMinutes;
            CarriedUnits = carriedUnits;
            CarriedMatterTag = string.IsNullOrWhiteSpace(carriedMatterTag)
                ? null
                : carriedMatterTag.Trim();
            FailureReason = failureReason;
            InterruptPolicy = interruptPolicy;
        }

        public static ActorActionState Idle => default;

        public ActorIntent CurrentIntent { get; }
        public ActorActionType CurrentAction { get; }
        public ActionPhase Phase { get; }
        /// <summary>TakeFood başarısında dünyaya doğan (mint edilen) yemek biriminin kimliği; öncesinde Empty.</summary>
        public ItemId TargetItemId { get; }
        /// <summary>Rezervasyonun yapıldığı stockpile'ın sitesi; MoveToFood'un varış hedefi buradan türetilir.</summary>
        public SiteId TargetSiteId { get; }
        /// <summary>PRD-05: report/pursuit/hunt target identity; zero remains old-save compatible.</summary>
        public ActorId TargetActorId { get; }
        public ReservationId ReservationId { get; }
        /// <summary>Yalnızca Running fazında, yalnızca advancer tarafından artar.</summary>
        public int ProgressTicks { get; }
        /// <summary>Eylemin başladığı GameTime.TotalMinutes; CurrentAction == None iken 0.</summary>
        public long StartedAtMinutes { get; }
        /// <summary>W33: eldeki hasat adedi; yalnız HarvestCrop/HaulCrop yaşam aralığında sıfırdan farklı.</summary>
        public int CarriedUnits { get; }
        /// <summary>PRD-08: carried commodity identity survives reservation loss and save/load.</summary>
        public string CarriedMatterTag { get; }
        public ActionFailureReason FailureReason { get; }
        public ActionInterruptPolicy InterruptPolicy { get; }

        public bool IsIdle => CurrentIntent == ActorIntent.None && CurrentAction == ActorActionType.None;

        // Geçişler — hepsi yeni değer döndürür (immutable). Geçersiz geçiş exception atar:
        // sessiz düzeltme determinism kaçağıdır, gürültülü ölüm testte yakalanır.

        /// <summary>Idle -> intent seçildi (action henüz None).</summary>
        public static ActorActionState ForIntent(ActorIntent intent)
        {
            if (intent == ActorIntent.None)
                throw new InvalidOperationException("ForIntent requires a non-None intent.");
            return new ActorActionState(intent, ActorActionType.None, ActionPhase.None,
                default(ItemId), default(SiteId), default(ActorId), ReservationId.Empty, 0, 0L, 0,
                null, ActionFailureReason.None, ActionInterruptPolicy.Interruptible);
        }

        /// <summary>-> Running, Progress=0. Geçerli: intent seçili ve action None ya da terminal fazda.</summary>
        public ActorActionState Start(ActorActionType action, SiteId targetSite,
            ItemId targetItem, ReservationId reservation, long startedAtMinutes,
            ActionInterruptPolicy policy, ActorId targetActor = default)
        {
            if (action == ActorActionType.None)
                throw new InvalidOperationException("Start requires a non-None action.");
            if (CurrentIntent == ActorIntent.None)
                throw new InvalidOperationException("Start requires an intent (ForIntent first).");
            if (Phase == ActionPhase.Running)
                throw new InvalidOperationException($"Cannot start {action} while {CurrentAction} is Running.");
            // CarriedUnits survives Start: the HarvestCrop->HaulCrop handover calls Start on the
            // Succeeded state and the load must not vanish. Fresh chains begin at ForIntent (0).
            return new ActorActionState(CurrentIntent, action, ActionPhase.Running,
                targetItem, targetSite, targetActor, reservation, 0, startedAtMinutes, CarriedUnits,
                CarriedMatterTag, ActionFailureReason.None, policy);
        }

        /// <summary>Running -> Running, Progress+1, or as many as have passed.</summary>
        public ActorActionState Advanced(int ticks = 1)
        {
            if (Phase != ActionPhase.Running)
                throw new InvalidOperationException($"Advanced requires Running, was {Phase}.");
            return new ActorActionState(CurrentIntent, CurrentAction, ActionPhase.Running,
                TargetItemId, TargetSiteId, TargetActorId, ReservationId,
                ProgressTicks + ticks, StartedAtMinutes,
                CarriedUnits, CarriedMatterTag, ActionFailureReason.None, InterruptPolicy);
        }

        /// <summary>Running -> Succeeded.</summary>
        public ActorActionState Succeeded()
        {
            if (Phase != ActionPhase.Running)
                throw new InvalidOperationException($"Succeeded requires Running, was {Phase}.");
            return new ActorActionState(CurrentIntent, CurrentAction, ActionPhase.Succeeded,
                TargetItemId, TargetSiteId, TargetActorId, ReservationId,
                ProgressTicks, StartedAtMinutes,
                CarriedUnits, CarriedMatterTag, ActionFailureReason.None, InterruptPolicy);
        }

        /// <summary>Running -> Failed(reason).</summary>
        public ActorActionState Failed(ActionFailureReason reason)
        {
            if (Phase != ActionPhase.Running)
                throw new InvalidOperationException($"Failed requires Running, was {Phase}.");
            if (reason == ActionFailureReason.None)
                throw new InvalidOperationException("Failed requires a concrete reason.");
            return new ActorActionState(CurrentIntent, CurrentAction, ActionPhase.Failed,
                TargetItemId, TargetSiteId, TargetActorId, ReservationId,
                ProgressTicks, StartedAtMinutes,
                CarriedUnits, CarriedMatterTag, reason, InterruptPolicy);
        }

        /// <summary>TakeFood başarısında hedef item'ı bağlar.</summary>
        public ActorActionState CarryingItem(ItemId item)
        {
            if (CurrentAction == ActorActionType.None)
                throw new InvalidOperationException("CarryingItem requires an active action.");
            if (item.IsEmpty)
                throw new InvalidOperationException("CarryingItem requires a non-empty item.");
            return new ActorActionState(CurrentIntent, CurrentAction, Phase,
                item, TargetSiteId, TargetActorId, ReservationId,
                ProgressTicks, StartedAtMinutes,
                CarriedUnits, CarriedMatterTag, FailureReason, InterruptPolicy);
        }

        /// <summary>W33: rezervasyon satırını değiştirir — HarvestCrop commit'inin plot→carry satır
        /// takası için (W33-01 §6 adım 4). Aktif eylem ister; takas aynı Step içinde kalır.</summary>
        public ActorActionState WithReservation(ReservationId reservation)
        {
            if (CurrentAction == ActorActionType.None)
                throw new InvalidOperationException("WithReservation requires an active action.");
            return new ActorActionState(CurrentIntent, CurrentAction, Phase,
                TargetItemId, TargetSiteId, TargetActorId, reservation,
                ProgressTicks, StartedAtMinutes,
                CarriedUnits, CarriedMatterTag, FailureReason, InterruptPolicy);
        }

        /// <summary>W33: eldeki hasat adedini bağlar (HarvestCrop commit'i doldurur, HaulCrop deposit'i sıfırlar).</summary>
        public ActorActionState WithCarriedUnits(int units)
        {
            if (CurrentAction == ActorActionType.None)
                throw new InvalidOperationException("WithCarriedUnits requires an active action.");
            if (units < 0)
                throw new InvalidOperationException("WithCarriedUnits requires units >= 0.");
            return new ActorActionState(CurrentIntent, CurrentAction, Phase,
                TargetItemId, TargetSiteId, TargetActorId, ReservationId,
                ProgressTicks, StartedAtMinutes,
                units, units == 0 ? null : CarriedMatterTag, FailureReason, InterruptPolicy);
        }

        /// <summary>PRD-08: binds carried quantity to its commodity identity atomically.</summary>
        public ActorActionState WithCarriedMatter(string itemTag, int units)
        {
            if (CurrentAction == ActorActionType.None)
                throw new InvalidOperationException("WithCarriedMatter requires an active action.");
            if (string.IsNullOrWhiteSpace(itemTag))
                throw new InvalidOperationException("WithCarriedMatter requires a non-empty item tag.");
            if (units <= 0)
                throw new InvalidOperationException("WithCarriedMatter requires units > 0.");
            return new ActorActionState(CurrentIntent, CurrentAction, Phase,
                TargetItemId, TargetSiteId, TargetActorId, ReservationId,
                ProgressTicks, StartedAtMinutes,
                units, itemTag, FailureReason, InterruptPolicy);
        }

        /// <summary>
        /// Save yolu materyalizasyonu: enum aralıkları + "None => all zero" invariantı sağlanmıyorsa
        /// false döner (mapper Idle'a normalize eder — bozuk blok sessizce yarım yüklenmez).
        /// </summary>
        public static bool TryRestore(ActorIntent intent, ActorActionType action, ActionPhase phase,
            ItemId targetItem, SiteId targetSite, ActorId targetActor, ReservationId reservation,
            int progressTicks, long startedAtMinutes, int carriedUnits, string carriedMatterTag,
            ActionFailureReason failureReason, ActionInterruptPolicy policy,
            out ActorActionState state)
        {
            state = Idle;
            // W34: caps widened to the new enum tails (append-only growth — older saves unaffected).
            if (intent < ActorIntent.None || intent > ActorIntent.Alarm) return false;
            if (action < ActorActionType.None || action > ActorActionType.Flee) return false;
            if (phase < ActionPhase.None || phase > ActionPhase.Failed) return false;
            if (failureReason < ActionFailureReason.None || failureReason > ActionFailureReason.TargetGone) return false;
            if (policy < ActionInterruptPolicy.Interruptible || policy > ActionInterruptPolicy.NonInterruptible) return false;
            if (progressTicks < 0 || startedAtMinutes < 0L || carriedUnits < 0) return false;
            if (action == ActorActionType.None
                && (phase != ActionPhase.None || !targetItem.IsEmpty || !targetSite.IsEmpty
                    || !targetActor.IsEmpty || !reservation.IsEmpty
                    || progressTicks != 0 || startedAtMinutes != 0L
                    || carriedUnits != 0 || !string.IsNullOrWhiteSpace(carriedMatterTag)
                    || failureReason != ActionFailureReason.None))
                return false;
            // A started action always carries an owning intent and a live phase; a failure
            // reason only exists in the Failed phase. Anything else is transition-unreachable.
            if (action != ActorActionType.None && (intent == ActorIntent.None || phase == ActionPhase.None)) return false;
            if (failureReason != ActionFailureReason.None && phase != ActionPhase.Failed) return false;
            // W33: hands are only full between the HarvestCrop commit and the HaulCrop deposit —
            // any other action carrying units is transition-unreachable (W33-01 §9.2).
            if (carriedUnits > 0 && action != ActorActionType.HarvestCrop && action != ActorActionType.HaulCrop)
                return false;
            if (carriedUnits == 0 && !string.IsNullOrWhiteSpace(carriedMatterTag))
                return false;

            state = new ActorActionState(intent, action, phase, targetItem, targetSite, targetActor,
                reservation, progressTicks, startedAtMinutes, carriedUnits, carriedMatterTag,
                failureReason, policy);
            return true;
        }

        /// <summary>Returns true when both states carry the same mind fields.</summary>
        public bool Equals(ActorActionState other)
        {
            return CurrentIntent == other.CurrentIntent
                && CurrentAction == other.CurrentAction
                && Phase == other.Phase
                && TargetItemId == other.TargetItemId
                && TargetSiteId == other.TargetSiteId
                && TargetActorId == other.TargetActorId
                && ReservationId == other.ReservationId
                && ProgressTicks == other.ProgressTicks
                && StartedAtMinutes == other.StartedAtMinutes
                && CarriedUnits == other.CarriedUnits
                && string.Equals(CarriedMatterTag, other.CarriedMatterTag, StringComparison.Ordinal)
                && FailureReason == other.FailureReason
                && InterruptPolicy == other.InterruptPolicy;
        }

        /// <summary>Returns true when the object is an action state with the same mind fields.</summary>
        public override bool Equals(object obj)
        {
            return obj is ActorActionState other && Equals(other);
        }

        /// <summary>Returns a hash code derived from all mind fields.</summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(
                HashCode.Combine(CurrentIntent, CurrentAction, Phase, TargetItemId,
                    TargetSiteId, TargetActorId, ReservationId),
                HashCode.Combine(ProgressTicks, StartedAtMinutes, CarriedUnits, CarriedMatterTag,
                    FailureReason, InterruptPolicy));
        }

        /// <summary>Returns a compact debug label for this action state.</summary>
        public override string ToString()
        {
            return IsIdle ? "ActorActionState.Idle" : $"ActorActionState({CurrentIntent}, {CurrentAction}, {Phase})";
        }

        /// <summary>Returns true when states carry the same mind fields.</summary>
        public static bool operator ==(ActorActionState left, ActorActionState right)
        {
            return left.Equals(right);
        }

        /// <summary>Returns true when states carry different mind fields.</summary>
        public static bool operator !=(ActorActionState left, ActorActionState right)
        {
            return !left.Equals(right);
        }
    }
}
