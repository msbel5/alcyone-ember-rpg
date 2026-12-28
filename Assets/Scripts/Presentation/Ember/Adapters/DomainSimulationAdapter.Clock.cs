using EmberCrpg.Domain.Core;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        // ----- IEmberSimulationClock -----
        public void AdvanceTick(int tickIndex)
        {
            DrainMainThreadApply(); // DET-02: apply queued off-thread LLM results on the main thread
            GiveUpOnSilentModel();
            // W39 CENSUS-PEAK FIX: when the marathon has armed proof-mode sampling, walk the
            // composer ONE tick at a time and fold ProofSampleLivingPeaks after each step —
            // otherwise slices that start AND end inside a jumped Advance never light the
            // peaks and the marathon reports peaks(eat=0) beside meals=6198. REFORM #2 in
            // WorldTickComposer pins chunking-invariance ("a 40-tick jump and forty 1-tick
            // calls produce the IDENTICAL history"), so the step-loop stays deterministic.
            // Production paths (armed=false) keep the single-shot Advance and pay zero cost.
            if (_peakSamplingArmed && tickIndex > _tick + 1)
            {
                int target = tickIndex;
                while (_tick < target)
                {
                    _tick++;
                    _tickComposer.Advance(_world, _tick);
                    ProofSampleLivingPeaks();
                }
            }
            else
            {
                _tick = tickIndex;
                _tickComposer.Advance(_world, tickIndex);
                if (_peakSamplingArmed) ProofSampleLivingPeaks();
            }
            TellOfEndedWork();
            WatchOverTalk();
            MeetWhoeverWakes();
            PublishEventEchoes();
            PublishFieldMirror();
        }

        // DET-02: post-await LLM continuations enqueue their _world / dialog-state writes here instead
        // of mutating shared state on whatever thread the await resumes on. Relying on Unity's
        // SynchronizationContext to marshal them back to the main thread is implicit and null in a
        // headless run, which would reopen the EMB-007 race on _world. Draining here, at the top of the
        // deterministic main-thread tick, guarantees those writes land on the main thread in order.
        private readonly System.Collections.Concurrent.ConcurrentQueue<System.Action> _mainThreadApply
            = new System.Collections.Concurrent.ConcurrentQueue<System.Action>();
        private static readonly EmberCrpg.Simulation.Diagnostics.EmberLogger MainThreadApplyLog
            = EmberCrpg.Simulation.Diagnostics.EmberLog.For("main-thread-apply");
        private long _mainThreadApplyFailureCount;

        /// <summary>Monotone diagnostic count of queued applies that threw while draining.</summary>
        public long MainThreadApplyFailureCount
            => System.Threading.Interlocked.Read(ref _mainThreadApplyFailureCount);

        private void DrainMainThreadApply()
        {
            while (_mainThreadApply.TryDequeue(out var apply))
            {
                try { apply(); }
                catch (System.Exception ex)
                {
                    var count = System.Threading.Interlocked.Increment(
                        ref _mainThreadApplyFailureCount);
                    var message = (ex.Message ?? string.Empty)
                        .Replace('\r', ' ')
                        .Replace('\n', ' ');
                    MainThreadApplyLog.Warn(
                        $"severity=error event=apply_failed count={count} " +
                        $"exception={ex.GetType().FullName} message={message}");
                }
            }
        }
        public int TickIndex => _tick;

        // F1/CROPS: publish the home site's REAL PlantGrowth stage census to the field mirror each tick —
        // the realized farm plot's stalks read it and rise from seed to ripe as sim days pass. Cheap scan
        // (a handful of plant components); dominant stage keeps the visual stable.
        private long _echoCursorSeq = -1L;
        private ulong _lastPlantsHash;
        private ulong _lastSoilsHash;

        // M6: every NEW world event that names actors becomes a floating echo. Cursor starts at
        // the CURRENT end so loading a 10k-event save replays nothing; per-tick scan is capped.
        private void PublishEventEchoes()
        {
            var log = _world?.Events;
            var events = log?.Events;
            if (events == null) return;
            if (_echoCursorSeq < 0) { _echoCursorSeq = log.TotalAppended; return; }
            if (_echoCursorSeq < log.FirstRetainedSeq)
                _echoCursorSeq = log.FirstRetainedSeq;
            if (_echoCursorSeq > log.TotalAppended)
                _echoCursorSeq = log.TotalAppended;
            if (log.TotalAppended - _echoCursorSeq > 256)
                _echoCursorSeq = log.TotalAppended - 256;
            log.TryIndexForSeq(_echoCursorSeq, out int start);
            for (int i = start; i < events.Count; i++)
            {
                var evt = events[i];
                ulong subject = evt.ActorId.Value;
                switch (evt.Kind)
                {
                    case EmberCrpg.Domain.World.WorldEventKind.WitnessRecorded:
                        bool isReport = evt.Reason != null && evt.Reason.StartsWith("reported", System.StringComparison.Ordinal);
                        if (subject != 0UL)
                            EmberCrpg.Presentation.Ember.WorldDirector.NpcEventEchoFeed.Raise(
                                subject, isReport
                                    ? EmberCrpg.Presentation.Ember.WorldDirector.NpcEventEchoFeed.KindReport
                                    : EmberCrpg.Presentation.Ember.WorldDirector.NpcEventEchoFeed.KindWitness);
                        break;
                    case EmberCrpg.Domain.World.WorldEventKind.GuardResponded:
                        if (subject != 0UL)
                            EmberCrpg.Presentation.Ember.WorldDirector.NpcEventEchoFeed.Raise(
                                subject, EmberCrpg.Presentation.Ember.WorldDirector.NpcEventEchoFeed.KindGuard);
                        break;
                    case EmberCrpg.Domain.World.WorldEventKind.PlantHarvested:
                        if (subject != 0UL)
                            EmberCrpg.Presentation.Ember.WorldDirector.NpcEventEchoFeed.Raise(
                                subject, EmberCrpg.Presentation.Ember.WorldDirector.NpcEventEchoFeed.KindHarvest);
                        break;
                    case EmberCrpg.Domain.World.WorldEventKind.ActorTalked:
                        if (EmberCrpg.Simulation.Interaction.FirstReaction.Cried(evt, out var loud) is { } cry)
                        {
                            HearACry(evt.ActorId, cry, loud);
                            break;
                        }
                        // Only what people really tell each other is overheard. The player's own questions are
                        // events of this kind too, and nobody mutters a rumour because of them.
                        var news = EmberCrpg.Simulation.Living.NpcExchangeService.Overheard(_world, evt, out var listener);
                        if (subject != 0UL && news != null)
                        {
                            EmberCrpg.Presentation.Ember.WorldDirector.NpcEventEchoFeed.Raise(
                                subject, EmberCrpg.Presentation.Ember.WorldDirector.NpcEventEchoFeed.KindTalk);
                            // W31: the chat pictogram, the spatial mutter and its caption come from the SAME event
                            EmberCrpg.Presentation.Ember.Audio.AmbientVoiceDirector.Offer(subject, VoiceKeyOf(evt.ActorId), LikenessOf(evt.ActorId)?.Woman, news);
                            CaptionOverheard(evt.ActorId, listener, news);
                        }
                        break;
                }
            }
            _echoCursorSeq = log.TotalAppended;
        }

        // Close enough to follow the words, and nothing else on the screen.
        private void CaptionOverheard(ActorId speaker, string listener, string news)
        {
            if (EmberCrpg.Presentation.Ember.UI.InGame.InGameUiController.AnyScreenOpen
                || !TryGetGuidancePlayerPosition(out var ear) || !_world.Actors.TryGet(speaker, out var actor)
                || !IsInThisPlace(actor) || actor.Position.ChebyshevDistanceTo(ear) > 10) return;
            EmberCrpg.Presentation.Ember.UI.InGame.HudNotice.Show($"{actor.Name} to {listener}: “{news}”");
        }

        private void PublishFieldMirror()
        {
            var plants = _world?.Plants;
            if (plants == null) return;

            var site = SettlementSiteId(CurrentSettlementOrStart);
            var origin = BillboardOrigin();

            // HARVEST-CHAIN FIX: publish soils separately so the plot GameObject survives an
            // emptied bed — the sim keeps the SoilComponent row across harvest/replant, so the
            // visual bed must, too. Same 64-cap guardrail the plants side has always used.
            ulong soilsHash = 1469598103934665603UL; // Historical chaos seed (NOT the standard FNV offset).
            var soilCells = new System.Collections.Generic.List<
                EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.SoilCell>();
            var soils = _world?.Soils;
            if (soils != null)
            {
                foreach (var row in soils.Rows)
                {
                    var s = row.Value;
                    if (s == null || !s.SiteId.Equals(site)) continue;
                    if (soilCells.Count < 64)
                        soilCells.Add(new EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.SoilCell
                        {
                            Id = s.Id.Value,
                            LocalX = s.Position.X - origin.X,
                            LocalZ = s.Position.Y - origin.Y,
                        });
                    soilsHash = Fnv1a.Fold64(soilsHash, s.Id.Value);
                }
            }

            int seedCount = 0, sproutCount = 0, ripeCount = 0;
            ulong plantsHash = 1469598103934665603UL; // Historical chaos seed (NOT the standard FNV offset).
            var plantCells = new System.Collections.Generic.List<
                EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.PlantCell>();
            foreach (var row in plants.Rows)
            {
                var p = row.Value;
                if (p == null || !p.SiteId.Equals(site)) continue;
                int stageIdx = p.StageId.Value == "ripe" ? 2 : (p.StageId.Value == "sprout" ? 1 : 0);
                // Deterministic inverse of FarmOperations.PlantIdFor — the plot's identity for
                // the visual layer without a Soil lookup. Kept as a single helper (no duplicated arithmetic).
                ulong soilIdValue = EmberCrpg.Simulation.Living.Actions.FarmOperations
                    .SoilIdFromPlantId(p.Id).Value;
                if (plantCells.Count < 64)
                    plantCells.Add(new EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.PlantCell
                    {
                        Id = p.Id.Value,
                        SoilId = soilIdValue,
                        LocalX = p.Position.X - origin.X,
                        LocalZ = p.Position.Y - origin.Y,
                        Stage = stageIdx,
                    });
                plantsHash = Fnv1a.Fold64(plantsHash, p.Id.Value + (ulong)stageIdx);
                switch (p.StageId.Value)
                {
                    case "ripe": ripeCount++; break;
                    case "sprout": sproutCount++; break;
                    default: seedCount++; break;
                }
            }

            int stage = ripeCount > 0 && ripeCount >= sproutCount && ripeCount >= seedCount ? 2
                : (sproutCount > 0 && sproutCount >= seedCount ? 1 : 0);
            EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.Publish(
                seedCount + sproutCount + ripeCount, stage);
            // HARVEST-CHAIN FIX: publish soils BEFORE plants — the view's BuildStalk resolves its
            // parent plot from _plots keyed by SoilId; keeping them in dependency order avoids the
            // fallback synthesize-a-plot branch on the first frame.
            if (soilsHash != _lastSoilsHash)
            {
                _lastSoilsHash = soilsHash;
                EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.PublishSoils(soilCells.ToArray());
            }
            // REFORM #1: per-plant cells go out only when the composition actually changed.
            if (plantsHash != _lastPlantsHash)
            {
                _lastPlantsHash = plantsHash;
                EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.PublishPlants(plantCells.ToArray());
            }
            // F6/night staging: the street empties after dark — curfew views read this hour.
            EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.HourOfDay =
                (int)((_world.Time.TotalMinutes / EmberCrpg.Domain.Core.GameTime.MinutesPerHour) % 24);
            // F24: the sky reads WORLD-TIME TRUTH in minutes — the old tick re-derivation drifted
            // after clock jumps (respawn +8h, travel days) and left bright skies at midnight.
            EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.MinutesOfDay =
                (int)(_world.Time.TotalMinutes % EmberCrpg.Domain.Core.GameTime.MinutesPerDay);
            // F25: the deterministic weather pick keys on the world day.
            EmberCrpg.Presentation.Ember.WorldDirector.RuntimeFieldMirror.WorldDay =
                (int)(_world.Time.TotalMinutes / EmberCrpg.Domain.Core.GameTime.MinutesPerDay) + 1;

            // F1/CARAVANS: how many caravans are AT the home site right now — the plaza trade cart shows
            // itself only while one is in town, so the daily CaravanSystem becomes watchable.
            int atSite = 0;
            var caravans = _world.Caravans;
            if (caravans != null)
            {
                for (int i = 0; i < caravans.Count; i++)
                {
                    if (caravans[i] != null && caravans[i].CurrentSiteId.Equals(site))
                        atSite++;
                }
            }
            EmberCrpg.Presentation.Ember.WorldDirector.RuntimeCaravanMirror.Publish(atSite);
        }
    }
}
