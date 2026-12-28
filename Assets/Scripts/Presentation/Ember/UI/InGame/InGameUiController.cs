// Why this file is intentionally long: the in-game UI controller is the single presentation orchestrator for HUD refresh, screen routing, and adapter-backed live read-model projection until the remaining screens are split behind narrower controllers.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using EmberCrpg.Domain.Configuration;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Presentation.Ember.Inputs;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Sprites;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.UI.InGame.Screens;
using EmberCrpg.Simulation.Magic;
// ICombatHudSource / ISpellBarSource / IEmberHudSource live in the enclosing EmberCrpg.Presentation.Ember.UI
// namespace, so they resolve here without an explicit using.

namespace EmberCrpg.Presentation.Ember.UI.InGame
{
    /// <summary>
    /// Hosts the UI-Toolkit in-game UI (Phase 1: the World HUD; later phases add the modal screens) over the
    /// live gameplay scene. Mounts its own <see cref="UIDocument"/> so it is independent of the menu/char-creation
    /// surface, builds the self-scaling stage + <see cref="WorldHudView"/>, and binds REAL values each frame
    /// (vitals from <see cref="ICombatHudSource"/>, location from the clock + starting settlement, spell slots +
    /// recent world events). It owns the screen keys: one screen at a time, and Esc goes back one step.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InGameUiController : MonoBehaviour
    {
        private WorldHudView _hud;
        private InGameStage _stage;
        private object _host;
        private VisualElement _dropdown;
        private VisualElement _activeScreen;   // the overlay the open view added — tracked directly so ANY screen
                                               // (IgModal-named OR a bare Pause/Combat/LevelUp/Death/Dialog/DM/Loot
                                               // VisualElement) can be detected + closed, not just "IgModalOverlay"
        private CharacterView _activeCharacter;
        private int _playerPortraitVersion = -1;
        private IDialogSource _activeDialogSource;   // live NPC conversation behind the redesigned DialogView
        private DialogView _activeDialog;
        private string _activeDialogPortrait;        // portrait key, re-resolved each frame until the sprite loads
        private ConsulFateView _activeOracle;        // the open Oracle screen, polled for its async prophecy
        private TradeView _activeTrade;
        private CraftingView _activeCrafting;
        private SaveLoadView _activeSaveLoad;
        private CombatView _activeCombat;
        private DeathView _activeDeath;
        private WaitView _activeWait;
        private HistoryPages _history;
        private string _activeScreenId;              // the id OpenScreen was called with; its own key closes it again
        private bool _backToPause;                   // opened from the pause menu, so Esc and ✕ return there
        private bool _oraclePending;
        private bool _wasOpen;
        private bool _deathScreenShown; // F13: live combat can kill — route to the death screen exactly once
        private bool _levelUpPrompted;  // F17: open the level-up screen once per XP-threshold crossing

        /// <summary>True while this controller is active — the legacy EmberWorldHost key handlers (M / Tab / K /
        /// R) yield to it so the redesigned screens own input instead of opening the old uGUI panels.</summary>
        public static bool OwnsInput { get; private set; }

        /// <summary>True while a redesigned screen (a modal or the ☰ browser) is open — folded into
        /// EmberWorldHost.IsModalOpen() so FPS look/move stop, and the controller frees the cursor + pauses.</summary>
        public static bool AnyScreenOpen { get; private set; }
        public static bool TypingFocused { get; private set; }

        private void OnEnable() => OwnsInput = true;
        private void OnDisable()
        {
            OwnsInput = false; AnyScreenOpen = false; TypingFocused = false;
            ActiveOpeningDismiss = null; // static: must not outlive this scene's overlay
            if (Mathf.Approximately(Time.timeScale, 0f)) Time.timeScale = 1f;   // never leave the world paused
        }

        private void Awake()
        {
            var doc = GetComponent<UIDocument>();
            if (doc == null) doc = gameObject.AddComponent<UIDocument>();
            if (doc.panelSettings == null)
            {
                doc.panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                doc.panelSettings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("DefaultRuntimeTheme");
            }
            doc.panelSettings.sortingOrder = 100;   // over the world
            var root = doc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;   // the HUD must not eat world clicks

            _stage = new InGameStage(root);
            BuildHud();
            BuildScreenBrowser(_stage.Canvas);   // ☰ pill: every screen reachable for use + inspection

            // uGUI ScreenSpace-Overlay HUD renders OVER UI-Toolkit panels, so the redesigned HUD cannot sit on
            // top of the legacy EmberHud — Phase 1 retires it and the new HUD owns the screen. The action-bar
            // commands are re-bound onto the new spell bar / buttons in later phases.
            foreach (var legacy in FindObjectsByType<EmberHud>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                legacy.gameObject.SetActive(false);
            // The always-on top-right event log and the legacy uGUI pause menu are part of the old HUD stack the
            // redesigned UI replaces: retire them too so (a) the old log stops showing over the new HUD and
            // (b) Esc no longer pops the old menu — the controller routes Esc to the redesigned PauseView instead.
            // (EnsureInGameUi is mounted LAST in EmberWorldHost.Awake so both already exist when this runs.)
            foreach (var log in FindObjectsByType<EventLogHudPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                log.gameObject.SetActive(false);
            foreach (var pause in FindObjectsByType<PauseMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                pause.gameObject.SetActive(false);
            Debug.Log("[InGameUI] World HUD mounted; legacy EmberHud + event log + pause menu retired.");
        }

        // Also runs when the options close, because text size and key letters may have changed.
        private void BuildHud()
        {
            _hud?.Root.RemoveFromHierarchy();
            _hud = new WorldHudView { OnOpenScreen = OpenScreen, OnConsulDm = ConsulDm };
            _stage.Canvas.Insert(0, _hud.Root);
        }

        /// <summary>Wire the data + button host (the EmberWorldHost). Called by EmberWorldHost.EnsureInGameUi.</summary>
        public void Bind(MonoBehaviour host)
        {
            _host = host;
        }

        private void Update()
        {
            // PLAYTEST FIX ("baslangic hikayesi yok"): a fresh world opens on its STORY, once.
            // M3b.2 proof surface: --ember-speech-check speaks one line through the FULL
            // routed stack (piper-or-SAPI) at world start so headless runs can assert wavs.
            if (!_speechCheckDone && System.Environment.CommandLine.Contains("--ember-speech-check"))
            {
                _speechCheckDone = true;
                EmberCrpg.Presentation.Ember.Audio.SpeechDirector.FeedFinal(42UL,
                    "The ember wakes, and the town speaks with many voices.");
            }

            // Enter does what the BEGIN button does; Esc also closes. Returning keeps the page modal for
            // the rest of this frame, so the dismissing key cannot also attack, jump or open a screen.
            // MUST be the new Input System: legacy UnityEngine.Input throws in this project.
            var openingKeyboard = UnityEngine.InputSystem.Keyboard.current;
            if (ActiveOpeningDismiss != null && openingKeyboard != null
                && (openingKeyboard.enterKey.wasPressedThisFrame || openingKeyboard.numpadEnterKey.wasPressedThisFrame
                    || openingKeyboard.escapeKey.wasPressedThisFrame))
            {
                ActiveOpeningDismiss();
                return;
            }

            if (EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter.JustCreatedWorld)
            {
                EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter.JustCreatedWorld = false;
                string hook = EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter.OpeningHook;
                ShowPage("THE EMBER WAKES", string.IsNullOrWhiteSpace(hook)
                    ? "The world remembers what burned beneath it. Walk, ask, and listen — the road knows your name before you do." : hook,
                    string.Join(" · ",
                        "Move " + EmberKeys.Name("forward") + EmberKeys.Name("left") + EmberKeys.Name("back") + EmberKeys.Name("right"),
                        "Talk and use " + EmberKeys.Name("interact"), "Map " + EmberKeys.Name("worldmap"),
                        "Wait or rest " + EmberKeys.Name("wait"), "Say aloud " + EmberKeys.Name("say"), "Ask the DM " + EmberKeys.Name("consul")), "BEGIN");
            }

            if (_hud == null) return;
            _stage?.Fit();
            ShowEnding();
            if (ActiveOpeningDismiss == null) HandleScreenInput();
            // A load in the middle of a question asks it again.
            if (!_timeSkipRunning && ActiveOpeningDismiss == null && EmberDomainAdapterLocator.Current is DomainSimulationAdapter { Journey: { Status: EmberCrpg.Domain.Overland.JourneyStatus.Event } }) SetOut(_ => null);
            var brokenOff = _activeDialogSource?.BrokenOffBecause;
            if (brokenOff != null)
            {
                CloseScreen();
                HudNotice.Show(brokenOff);
            }

            // Free the cursor whenever any redesign-owned screen is open, but only PAUSE for menu-like screens.
            // Live conversation/oracle screens must keep the tick running so the adapter drains its async LLM
            // completions onto the main thread just like the old non-pausing dialog/oracle panels did.
            bool open = IsAnyOpen();
            bool conversationOpen = _activeDialog != null || _activeOracle != null;
            AnyScreenOpen = open;
            TypingFocused = IsTextInputFocused();
            if (open != _wasOpen)
            {
                _wasOpen = open;
                // Fully-qualified: this file has both `using UnityEngine` and `using UnityEngine.UIElements`,
                // and UIElements also defines a `Cursor` type (CS0104 ambiguity otherwise).
                UnityEngine.Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
                UnityEngine.Cursor.visible = open;
            }
            Time.timeScale = open && !conversationOpen ? 0f : 1f;

            // Stream the NPC's live line into the open DialogView each frame (the off-thread LLM resolves even at
            // timeScale 0; Update still runs), so "{name} thinks…" becomes the real greeting/answer. Also keep
            // re-resolving the portrait until it loads — forge portraits generate asynchronously.
            if (_activeDialog != null && _activeDialogSource != null)
            {
                var line = _activeDialogSource.GetCurrentLine();
                _activeDialog.SetCurrentLine(line);
                var liveTopics = BuildDialogTopics(_activeDialogSource, out var topicsSig);
                if (!string.Equals(topicsSig, _activeDialogTopicsSig, System.StringComparison.Ordinal))
                {
                    _activeDialogTopicsSig = topicsSig;
                    _activeDialog.SetTopics(liveTopics);
                }
                _activeDialog.SetNote(_activeDialogSource.AnswerNote, DomainSimulationAdapter.ModelCanAnswer);
                if (_activeDialogSource.IsThinking)
                    _activeDialog.UpdateLatestLoading(line); // M3a: the bubble streams too
                // PLAYTEST FIX ("tts yok"): finished lines are spoken; the service dedupes on
                // text so the per-frame poll costs one string compare while nothing changes.
                if (!_activeDialogSource.IsThinking) // only what is settled is said aloud: a line that is still being written may yet be refused
                    EmberCrpg.Presentation.Ember.Audio.SpeechDirector.FeedFinal(_activeDialogSource.VoiceKey, line);
                if (_activeDialog.HasPendingResponse && !_activeDialogSource.IsThinking)
                    _activeDialog.ResolveLatestResponse(line);
                if (!_activeDialog.HasPortrait && !string.IsNullOrEmpty(_activeDialogPortrait) && _host is ISpriteByName sprites)
                {
                    var sp = sprites.GetSprite(_activeDialogPortrait);
                    if (sp != null) _activeDialog.SetPortrait(sp);
                }
            }

            if (_activeCharacter != null && PlayerPortraitHandoff.Version != _playerPortraitVersion)
            {
                var sp = TryGetPlayerPortraitSprite(forceRefresh: true);
                if (sp != null)
                    _activeCharacter.SetPortrait(sp);
            }

            if (_activeOracle != null && !_activeOracle.HasPortrait && _host is ISpriteByName oracleSprites)
            {
                var sp = oracleSprites.GetSprite(DialogPortraitKey.DungeonMaster);
                if (sp != null)
                    _activeOracle.SetPortrait(sp);
            }

            // Stream the Oracle's async prophecy into the open Consul-Fate screen (same poll pattern as dialog).
            if (_activeOracle != null && _oraclePending)
            {
                var resolved = EmberDomainAdapterLocator.ConsultFateOracle?.TryConsumeResolvedFate();
                if (!string.IsNullOrEmpty(resolved))
                {
                    _activeOracle.SetOracleLine(resolved);
                    _activeOracle.ResolveLatestAnswer(resolved);
                    _activeOracle.SetNote(EmberDomainAdapterLocator.ConsultFateOracle.FateNote, DomainSimulationAdapter.ModelCanAnswer);
                    if (EmberDomainAdapterLocator.Current is EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter fateAdapter)
                        _activeOracle.AbsorbSuggestions(fateAdapter.ConsumePendingFateFollowups());
                    _oraclePending = false;
                    if (EmberCrpg.Presentation.Ember.WorldDirector.ScreenRequestSignal.Pending != null)
                        CloseScreen(); // what was agreed to at the table happens in the world, or on a page of its own
                }
            }

            // F13 REAL-TIME COMBAT ("savaş ekranında pause olmamalı"): an outlaw drawing steel no longer
            // opens the paused modal — the HUD grows an enemy panel, the BATTLE music slot flips, and the
            // fight runs LIVE in the world (F swings, 1-5 casts). CombatView survives only as a screens page.
            if (EmberCrpg.Presentation.Ember.Adapters.WorldEncounterSignal.Consume())
                Debug.Log("[InGameUI] world encounter signal consumed — LIVE combat engaged (no modal, no pause).");

            if (_activeCombat != null && _host is ICombatScreenSource combatScreen)
                _activeCombat.Refresh(combatScreen.ReadCombatScreenState());

            var d = new WorldHudData();

            if (_host is ICombatHudSource combat)
            {
                var s = combat.Read();
                d.Hp = s.Health; d.HpMax = s.HealthMax;
                d.Fatigue = s.Stamina; d.FatigueMax = s.StaminaMax;
                d.Mana = s.Mana; d.ManaMax = s.ManaMax;
                // BUYER FEEL ("dovus hissi"): ANY hp drop - melee counter, encounter strike,
                // hazard - flashes the red edge vignette. HP delta is the one honest trigger
                // that catches every damage source without a per-source hook.
                if (_lastHpSeen > 0 && s.Health < _lastHpSeen) ShowHurtFlash();
                _lastHpSeen = s.Health;
            }
            UpdateHurtFlash();

            // F14 hostile AI pump: outlaws in sight give chase every unpaused frame (throttled inside).
            if (!open && EmberDomainAdapterLocator.Current
                    is EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter aiAdapter)
            {
                aiAdapter.TickHostileAi(Time.time);
                // F18: chase steps land between world ticks — push fresh view targets at frame rate so
                // the pursuit is VISIBLE at full speed (views otherwise jump only on the tick cadence).
                if (_host is EmberCrpg.Presentation.Ember.Bootstrap.EmberWorldHost chaseHost)
                    chaseHost.ProjectWorldViewsNow();
                // F26: world props (the shop counter) can request a screen — one flag, one consumer.
                var requestedScreen = EmberCrpg.Presentation.Ember.WorldDirector.ScreenRequestSignal.Consume();
                if (requestedScreen == EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter.NightWatchScreen)
                    StartCoroutine(TimeSkipRoutine(aiAdapter, TimeSkip.Watch));
                else if (requestedScreen == EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter.WaitScreen)
                    StartCoroutine(TimeSkipRoutine(aiAdapter, TimeSkip.Wait));
                else if (!string.IsNullOrEmpty(requestedScreen))
                    OpenScreen(requestedScreen);
            }

            // F13 live-encounter pump: the combat read settles spoils + publishes the battle mirror, the
            // HUD shows the enemy panel, and the enemy swings BACK on its own clock while unpaused.
            if (_host is ICombatScreenSource liveCombat)
            {
                var cs = liveCombat.ReadCombatScreenState();
                // Battle-mirror gate: ReadCombatScreenState falls back to the authored slice enemy
                // ("Ash Rat") via room equality — without the gate the HUD panel would be PERMANENT in
                // generated worlds. The mirror is true only while a real WORLD encounter is bound.
                if (cs.HasEncounter && EmberCrpg.Presentation.Ember.WorldDirector.RuntimeBattleMirror.Active)
                {
                    d.EnemyName = cs.EnemyName;
                    d.EnemyHp = cs.EnemyHealth;
                    d.EnemyHpMax = cs.EnemyHealthMax;
                    if (!open && EmberDomainAdapterLocator.Current
                            is EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter rtAdapter)
                    {
                        rtAdapter.TickWorldEncounter(Time.time);
                        d.Guarding = rtAdapter.PlayerGuards;
                    }
                }
            }

            // F17: crossing the XP threshold opens the level-up screen ONCE per crossing (the gate
            // re-arms after the level is spent and readiness drops below the next threshold).
            if (!open && EmberDomainAdapterLocator.Current
                    is EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter xpAdapter)
            {
                bool ready = xpAdapter.LevelUpReady;
                if (ready && !_levelUpPrompted)
                {
                    _levelUpPrompted = true;
                    OpenScreen("levelup");
                    Debug.Log("[InGameUI] XP threshold crossed — level-up screen opened.");
                }
                else if (!ready)
                {
                    _levelUpPrompted = false;
                }
            }

            // F13: dying in live combat must land somewhere honest — the death screen, not a frozen HUD.
            // F15: being alive re-arms the gate (adapter-side respawns — proofs — bypass the UI button).
            if (d.HpMax > 0 && d.Hp > 0)
                _deathScreenShown = false;
            if (d.HpMax > 0 && d.Hp <= 0 && !_deathScreenShown)
            {
                _deathScreenShown = true;
                OpenScreen("death");
            }
            d.Spells = (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.ReadSpells();
            if (_host is IEmberHudSource hud)
                d.Location = hud.GetHudText();
            if (_host is IPlayerSheetSource sheetSource)
            {
                var sheet = sheetSource.ReadPlayerSheet();
                d.Gold = sheet.Gold;
                d.Level = sheet.Level;
                d.ClassName = sheet.ClassName;
            }
            d.ScreenOpen = open;
            d.Notice = HudNotice.Read();
            var under = EmberCrpg.Presentation.Ember.Interaction.EmberPlayerInteractRaycaster.Prompt;
            d.Prompt = string.IsNullOrEmpty(under) ? EmberCrpg.Presentation.Ember.Interaction.EmberPlayerInteractRaycaster.Hint
                : "[" + EmberKeys.Name("interact") + "] " + under;
            if (EmberCrpg.Presentation.Ember.Interaction.EmberPlayerInteractRaycaster.HasMore) d.Prompt += $"   [{EmberKeys.Name("ways")}] other ways";
            var worldOptions = EmberRuntimeOptionsProvider.Current.WorldHost;
            if ((worldOptions.ShowQuestGuidance || worldOptions.ShowQuestCompass) && _host is IQuestGuidanceSource guidance)
            {
                var row = guidance.ReadQuestGuidance();
                if (row.HasTarget)
                {
                    if (worldOptions.ShowQuestGuidance)
                        d.EventLine = row.Line;
                    if (worldOptions.ShowQuestCompass)
                        d.CompassLine = BuildCompassLine(row);
                }

                // What stands beside the story never takes its place, and says nothing the first line has said.
                var side = guidance.ReadSideGuidance();
                if (side.HasTarget && !(row.HasTarget && row.TargetName == side.TargetName))
                    d.SideLine = "SIDE · " + StepOf(side) + WhereTo(side, "here");
            }

            _hud.Refresh(in d);
        }

        private static string BuildCompassLine(QuestGuidanceRow row) => "MAIN · " + StepOf(row) + WhereTo(row, "nearby");

        private static string StepOf(QuestGuidanceRow row) => row.Step.Length == 0 ? string.Empty : row.Step + " · ";

        // Metres within a town, days on the road to any other, as the map counts them.
        private static string WhereTo(QuestGuidanceRow row, string arrived)
        {
            if (row.DistanceTiles < 0) return row.TargetName + " · no way there";
            if (row.DistanceTiles == 0) return row.TargetName + " · " + (row.Unit == "m" && row.Direction.Length > 0 && row.Direction != "nearby" ? row.Direction : arrived); // somebody said where, nobody how far
            string far = row.Unit == "m" ? row.DistanceTiles + " m"
                : row.DistanceTiles == 1 ? "1 day" : row.DistanceTiles + " days";
            return row.TargetName + " · " + far + " · " + row.Direction + (row.Place == 0UL ? string.Empty : " · " + EmberKeys.Name("worldmap") + " to travel");
        }

        // F15 ölüm+respawn: the adapter pays the toll (20% gold, +8h, vitals refill, actor to plaza);
        // this side returns the BODY — rig teleports to the recorded realize spawn — and re-arms the
        // death gate so a later death can open the screen again.
        private void AwakenAction()
        {
            if (EmberDomainAdapterLocator.Current
                    is EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter rt)
            {
                bool abroad = rt.World.OpenLand != null;
                Debug.Log("[InGameUI] " + rt.RespawnAfterDeath());
                if (abroad) // that place is not in this scene
                {
                    EmberCrpg.Presentation.Ember.Bootstrap.EmberWorldContinuity.Carry(rt);
                    UnityEngine.SceneManagement.SceneManager.LoadScene(EmberCrpg.Presentation.Ember.EmberScenes.GeneratedWorld);
                    return;
                }
            }

            var rig = GameObject.Find("PlayerRig");
            if (rig != null)
            {
                var cc = rig.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                rig.transform.position = EmberCrpg.Presentation.Ember.WorldDirector.RuntimePlayerSpawn.Position;
                if (cc != null) cc.enabled = true;
            }
            _deathScreenShown = false;
            CloseScreen();
        }

        // Every in-game screen, opened by id. One modal at a time: CloseScreen() drops any open IgModal overlay
        // first. The HUD buttons (I/C/M/J/K/DM) + the ☰ screen browser route here.
        /// <summary>F32 proof hook: the ig-tour toggles the Tab browser programmatically
        /// (ProofOpenScreen already exists further down for the named screens).</summary>
        public void ProofToggleBrowser() => ToggleBrowser();

        private void OpenScreen(string screenId)
        {
            EmberCrpg.Presentation.Ember.WorldDirector.RuntimeAudioDirector.PlayUiClick(); // F3/audio: every screen open clicks
            bool fromPause = _activeScreenId == "pause";
            CloseScreen();
            CloseBrowser();
            _activeScreenId = screenId;
            _backToPause = fromPause;
            RefreshLivePlayer();   // feed the screens the REAL created character (name / stats / vitals)
            var c = _stage.Canvas;
            int before = c.childCount;
            switch (screenId)
            {
                case "inventory":
                    new InventoryView(c, StepBack, EmberDomainAdapterLocator.Current as IPlayerPack);
                    break;
                case "character":
                    _activeCharacter = new CharacterView(c, StepBack, OpenScreen);
                    var playerPortrait = TryGetPlayerPortraitSprite();
                    if (playerPortrait != null)
                        _activeCharacter.SetPortrait(playerPortrait);
                    break;
                case "spellbook":
                    var book = EmberDomainAdapterLocator.Current as DomainSimulationAdapter;
                    new SpellbookView(c, StepBack, book?.KnownSpells, CastFromBook, book == null ? null : book.AssignSpell,
                        book == null ? null : book.ReadSpells, book == null ? null : book.SpellChance);
                    break;
                case "inn-room":
                    if (EmberDomainAdapterLocator.Current is DomainSimulationAdapter inn)
                        WaitView.ConfirmRoom(c, StepBack, inn);
                    break;
                case "journal":
                    RefreshLiveJournal();
                    var chronicler = EmberDomainAdapterLocator.Current as DomainSimulationAdapter;
                    if (chronicler == null) _history = null;
                    else if (_history == null || !_history.BelongsTo(chronicler))
                        _history = new HistoryPages(chronicler);
                    new JournalView(c, StepBack, _history, () =>
                    {
                        if (chronicler?.PointToStart() == true) OpenScreen("worldmap");
                    });
                    break;
                case "worldmap":
                    new WorldMapView(c, StepBack, EmberDomainAdapterLocator.Current as DomainSimulationAdapter, FastTravelAction, ResumeJourneyAction);
                    break;
                case "colony":
                    new ColonyView(c, StepBack, (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.ReadTown());
                    break;
                case DomainSimulationAdapter.RestPage:
                    if (EmberDomainAdapterLocator.Current is DomainSimulationAdapter stays)
                        _activeWait = new WaitView(c, StepBack, stays.ReadWaiting(), minutes => { CloseScreen(); stays.BeginToWait(minutes); }, () => LieDown(stays));
                    break;
                case "say":
                    EmberCrpg.Presentation.Ember.Audio.VoiceInput.Hint = () => (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.LikelyWords();
                    new SayView(c, CloseScreen, SayIt).Focus();
                    break;
                case "consul":
                    EmberCrpg.Presentation.Ember.Audio.VoiceInput.Hint = () => (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.LikelyWords();
                    _activeOracle = new ConsulFateView(c, StepBack, AskOracle);
                    if (_host is ISpriteByName oracleSprites)
                    {
                        var sp = oracleSprites.GetSprite(DialogPortraitKey.DungeonMaster);
                        if (sp != null)
                            _activeOracle.SetPortrait(sp);
                    }
                    break;
                case "dialog":    new DialogView(c, CloseScreen); break;
                case "combat":
                    _activeCombat = new CombatView(c, StepBack, ReadCombatScreenState(), CombatAction);
                    break;
                case EmberCrpg.Presentation.Ember.WorldDirector.RuntimeThing.Page:
                    new ThingView(c, StepBack, EmberDomainAdapterLocator.Current as DomainSimulationAdapter,
                        EmberCrpg.Presentation.Ember.WorldDirector.RuntimeThing.OnPage, EmberCrpg.Presentation.Ember.WorldDirector.RuntimeThing.Pending);
                    break;
                case "loot":
                    new LootView(c, StepBack, EmberCrpg.Presentation.Ember.WorldDirector.RuntimeChestView.Nearby());
                    break;
                case "trade":
                    OpenTrade(c, 0UL);
                    break;
                case "crafting":
                    RefreshLiveCrafting();
                    _activeCrafting = new CraftingView(c, StepBack, CraftAction);
                    break;
                case "pause":
                    new PauseView(c, CloseScreen, OpenScreen, OpenSettings, GoToMainMenu);
                    break;
                case "levelup":
                    new LevelUpView(c, StepBack, ReadLevelUpState(), ConfirmLevelUp);
                    break;
                case "death":
                    _activeDeath = new DeathView(c, (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.RespawnTerms,
                        AwakenAction, LoadLastSave, GoToMainMenu);
                    break;
                case "savegame":
                    RefreshLiveSaveLoad();
                    _activeSaveLoad = new SaveLoadView(c, StepBack, SaveSlot, LoadSlot, DeleteSlot);
                    break;
            }
            // Every view calls stageCanvas.Add(_overlay) exactly once, so the newly-added last child IS this
            // screen's overlay — whether IgModal-based ("IgModalOverlay") or a bare VisualElement (Pause/Combat/
            // LevelUp/Death/Dialog/DM/Loot). Tracking the element itself is what lets CloseScreen + IsAnyOpen
            // handle ALL screens, so Esc closes them and the cursor/pause toggle fires correctly.
            _activeScreen = c.childCount > before ? c.ElementAt(c.childCount - 1) : null;
            if (_activeScreen != null)
            {
                _activeScreen.schedule.Execute(() =>
                {
                    if (_activeScreen == null) return;
                    _activeScreen.Query<ScrollView>().ForEach(IgDesign.StyleScroll);
                }).StartingIn(0);
            }
        }

        private void CloseScreen()
        {
            // End any live NPC conversation FIRST so a late async reply can't bleed into the next one (bumps the
            // conversation serial) — covers every close path: Farewell, Esc, the X, or opening another screen.
            if (_activeDialogSource != null)
            {
                _activeDialogSource.EndConversation();
                _activeDialogSource = null; _activeDialog = null; _activeDialogPortrait = null;
            }
            if (_activeOracle != null) EmberDomainAdapterLocator.ConsultFateOracle?.EndConsult();
            EmberCrpg.Presentation.Ember.Audio.SpeechDirector.StopConversationSpeech(); // 'cikinca konusmaya devam ediyor'
            _activeCharacter = null;
            _activeOracle = null; _oraclePending = false; _activeTrade = null; _activeCrafting = null; _activeSaveLoad = null; _activeCombat = null;
            _activeDeath = null; _activeWait = null; _activeScreenId = null; _backToPause = false;
            if (_activeScreen != null) { _activeScreen.RemoveFromHierarchy(); _activeScreen = null; }
            // Safety net for IgModal-based views in case the tracked element ever desyncs.
            for (var open = _stage.Canvas.Q("IgModalOverlay"); open != null; open = _stage.Canvas.Q("IgModalOverlay"))
                open.RemoveFromHierarchy();
        }

        /// <summary>Open the redesigned NPC dialogue, driven by the REAL <see cref="IDialogSource"/> (greeting +
        /// topics + async LLM replies). The interact raycaster calls this instead of the legacy DialogBoxPanel.</summary>
        public void OpenNpcDialog(IDialogSource src, string npcName, string portrait,
            UnityEngine.Transform speakerAnchor = null)
        {
            if (src == null || _stage == null) return;
            CloseScreen();   // ends any prior conversation + drops any open screen
            CloseBrowser();
            var c = _stage.Canvas;
            int before = c.childCount;

            var topics = BuildDialogTopics(src, out _activeDialogTopicsSig);

            _activeScreenId = "dialog";
            _activeDialogSource = src;
            _activeDialogPortrait = portrait;
            EmberCrpg.Presentation.Ember.Audio.SpeechDirector.SetSpeaker(src.VoiceKey, src.SpeaksAsWoman, speakerAnchor);
            _activeDialog = new DialogView(
                c, CloseScreen,
                string.IsNullOrEmpty(npcName) ? "Stranger" : npcName,
                portrait,
                src.GetCurrentLine(),
                topics,
                id => src.SelectTopic(id),
                question => src.AskFreeText(question),
                src.TraderId == 0UL ? (Action)null : () => OpenTradeFromDialog(src.TraderId),
                CloseScreen,
                src.AskAgain);
            _activeScreen = c.childCount > before ? c.ElementAt(c.childCount - 1) : null;
            if (EmberDomainAdapterLocator.Current is DomainSimulationAdapter { SpeakerLikeness: { } speaker } && speaker.Key == portrait)
                _activeDialog.ShowPortrait(new PaintedPicture(speaker.Portrait, () => NpcPortraitGallery.SketchOf(speaker), 120, 150,
                    new Color(speaker.Tint.R, speaker.Tint.G, speaker.Tint.B), onPaper: true));
            else if (!string.IsNullOrEmpty(portrait) && _host is ISpriteByName spriteLookup)
            {
                var sp = spriteLookup.GetSprite(portrait);
                if (sp != null) _activeDialog.SetPortrait(sp);
            }
        }

        private string _activeDialogTopicsSig;

        // The list as it stands now. An id is never shown: an option without words is none.
        private List<DialogTopicOption> BuildDialogTopics(IDialogSource src, out string signature)
        {
            var topics = new List<DialogTopicOption>();
            var ids = src.GetTopics();
            if (ids != null)
                foreach (var id in ids)
                    if (src.GetTopicLabel(id) is { Length: > 0 } label) topics.Add(new DialogTopicOption(id, label, src.WasAsked(id)));
            signature = string.Join("\u0001", topics.ConvertAll(t => t.Label + t.Asked));
            return topics;
        }

        /// <summary>As if it had been written into the talk that is open.</summary>
        public void AskInTalk(string words)
        {
            if (_activeDialog == null || _activeDialogSource == null) return;
            _activeDialog.BeginQuestion(words);
            _activeDialogSource.AskFreeText(words);
        }

        // Said once: the line closes first, so whatever comes of it happens in the world.
        private void SayIt(string words, EmberCrpg.Simulation.Living.Loudness loud)
        {
            CloseScreen();
            var eyes = FindFirstObjectByType<EmberCrpg.Presentation.Ember.Interaction.EmberPlayerInteractRaycaster>();
            var said = (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.SayAloud(words, loud, eyes == null ? default : eyes.Faced);
            if (said is { OpensATalk: true } && eyes != null) eyes.TalkTo(said.Addressed.Id, words);
        }

        private const float HeldNotTapped = 0.4f; // Windows begins to repeat a letter no sooner than this
        private float _speakSince;
        private MicButton _speakTarget;

        // The key to speak. In the world it opens the line and listens at once. On a page one can write on it is held a
        // moment first, because there it is a letter too.
        private void HoldToSpeak()
        {
            if (!EmberInput.Held("speak"))
            {
                _speakTarget = null;
                MicButton.Shown?.LetGoOfKey();
            }
            else if (_timeSkipRunning || _deathScreenShown || !EmberCrpg.Presentation.Ember.Audio.VoiceInput.IsOffered) return;
            else if (EmberInput.Pressed("speak"))
            {
                var keys = UnityEngine.InputSystem.Keyboard.current;
                if (keys != null && (keys.ctrlKey.isPressed || keys.altKey.isPressed || keys.leftMetaKey.isPressed
                    || keys.rightMetaKey.isPressed || keys.imeSelected.isPressed)) return;
                _speakSince = Time.unscaledTime;
                bool typing = IsAnyOpen();
                if (!typing) OpenScreen("say");
                _speakTarget = MicButton.Shown;
                if (!typing) _speakTarget?.HoldKey();
            }
            else if (_speakTarget == MicButton.Shown && Time.unscaledTime - _speakSince > HeldNotTapped) _speakTarget?.HoldKey();
        }

        private void ConsulDm() => OpenScreen("consul");

        // The Oracle (Consul Fate): each Ask (typed or a suggested chip) fires a REAL fate consult through the
        // adapter — the player's free-text question colours the LLM prophecy — and the immediate "consults…"
        // placeholder shows at once; Update() polls TryConsumeResolvedFate() and streams the prophecy in.
        private void AskOracle(string question)
        {
            var oracle = EmberDomainAdapterLocator.ConsultFateOracle;
            if (oracle == null) return;
            var trimmed = question == null ? string.Empty : question.Trim();
            if (string.IsNullOrEmpty(trimmed)) return;

            EmberCrpg.Presentation.Ember.Audio.SpeechDirector.Ask();
            _activeOracle?.BeginQuestion(trimmed);
            _activeOracle?.SetOracleLine(oracle.ConsultFate(trimmed));
            _oraclePending = true;
        }

        // Only unbound preview screens use the sample character.
        private void RefreshLivePlayer()
        {
            if (!(_host is IPlayerSheetSource sheetSrc)) return;
            var sheet = sheetSrc.ReadPlayerSheet();
            if (!sheet.HasData) return;

            var mock = IgMockData.DefaultPlayer;
            int hp = mock.Hp, hpMax = mock.HpMax, ft = mock.Fatigue, ftMax = mock.FatigueMax, mp = mock.Mana, mpMax = mock.ManaMax;
            if (_host is ICombatHudSource hudSrc)
            {
                var v = hudSrc.Read();
                hp = v.Health; hpMax = v.HealthMax; ft = v.Stamina; ftMax = v.StaminaMax; mp = v.Mana; mpMax = v.ManaMax;
            }

            var profile = sheet.Profile;
            IgMockData.Player = mock with
            {
                Name = string.IsNullOrWhiteSpace(sheet.Name) ? "Adventurer" : sheet.Name,
                ClassName = string.IsNullOrEmpty(sheet.ClassName) ? "Adventurer" : sheet.ClassName,
                Level = Math.Max(1, sheet.Level), Xp = sheet.Xp, XpNext = Math.Max(1, sheet.XpNext), Gold = sheet.Gold,
                Birthsign = string.IsNullOrEmpty(profile?.BirthsignId) ? "Unknown" :
                    CharacterCreationCatalog.GetBirthsign(profile.BirthsignId).Name,
                Alignment = CharacterCreationCatalog.AlignmentName(profile?.AlignmentId),
                Skills = profile?.SkillIds ?? Array.Empty<string>(),
                Accuracy = sheet.Accuracy, Dodge = sheet.Dodge, Armor = sheet.Armor, BaseDamage = sheet.BaseDamage,
                Hp = hp, HpMax = hpMax, Fatigue = ft, FatigueMax = ftMax, Mana = mp, ManaMax = mpMax,
                Stats = new[]
                {
                    new StatData("MIG", sheet.Mig, profile?.RollFor("MIG") ?? 0),
                    new StatData("AGI", sheet.Agi, profile?.RollFor("AGI") ?? 0),
                    new StatData("END", sheet.End, profile?.RollFor("END") ?? 0),
                    new StatData("MND", sheet.Mnd, profile?.RollFor("MND") ?? 0),
                    new StatData("INS", sheet.Ins, profile?.RollFor("INS") ?? 0),
                    new StatData("PRE", sheet.Pre, profile?.RollFor("PRE") ?? 0),
                },
            };
        }

        private void RefreshLiveJournal()
        {
            IgJournalData.Chapters = Array.Empty<JournalChapterData>();
            IgJournalData.CurrentChapter = 0;
            IgJournalData.EmptyTitle = "Journal";
            IgJournalData.EmptyBody = "No active quests — the world has asked nothing of you yet.";
            IgJournalData.EmptyDetail = string.Empty;
            if (EmberRuntimeOptionsProvider.Current.WorldHost.ShowQuestGuidance && _host is IQuestGuidanceSource guidance)
            {
                var row = guidance.ReadQuestGuidance();
                if (row.HasTarget)
                {
                    IgJournalData.EmptyTitle = row.Title;
                    IgJournalData.EmptyBody = row.Line;
                    IgJournalData.EmptyDetail = "Speak with them to accept it.";
                }
            }
            var live = Array.Empty<JournalChapterData>();
            if (_host is IJournalSource journalSrc)
            {
                var chapters = journalSrc.GetChapters();
                if (chapters != null && chapters.Count > 0)
                {
                    live = new JournalChapterData[chapters.Count];
                    for (int i = 0; i < chapters.Count; i++)
                    {
                        var chapter = chapters[i];
                        var entries = chapter.Entries ?? Array.Empty<JournalEntryRow>();
                        var rows = new JournalEntryData[entries.Count];
                        for (int e = 0; e < entries.Count; e++)
                        {
                            var entry = entries[e];
                            rows[e] = new JournalEntryData(
                                entry.EntryId,
                                entry.Title,
                                entry.DateLabel,
                                entry.Body,
                                entry.CategoryLabel,
                                JournalStatusLabel(entry.Status),
                                entry.Status) { Picture = entry.Picture };
                        }

                        live[i] = new JournalChapterData(chapter.ChapterIndex, chapter.Title, rows);
                    }
                    IgJournalData.CurrentChapter = Mathf.Clamp(journalSrc.GetCurrentChapter(), 0, live.Length - 1);
                }
            }

            // Paid work has a chapter of its own.
            if (EmberDomainAdapterLocator.Current
                    is EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter contractAdapter)
            {
                var contracts = contractAdapter.ReadPaidWork();
                if (contracts != null && contracts.Count > 0)
                {
                    var rows = new JournalEntryData[contracts.Count];
                    for (int i = 0; i < contracts.Count; i++)
                    {
                        var q = contracts[i];
                        var status = q.State == EmberCrpg.Domain.Quest.WorkState.Done ? EmberCrpg.Presentation.Ember.UI.JournalEntryStatus.Completed
                            : q.State == EmberCrpg.Domain.Quest.WorkState.Open ? EmberCrpg.Presentation.Ember.UI.JournalEntryStatus.Active
                            : EmberCrpg.Presentation.Ember.UI.JournalEntryStatus.Failed;
                        rows[i] = new JournalEntryData(
                            "contract-" + q.Id.Value,
                            q.Title,
                            $"Day {q.DeadlineDay} latest",
                            contractAdapter.WorkInWords(q),
                            "Contract",
                            JournalStatusLabel(status),
                            status);
                    }
                    var withContracts = new JournalChapterData[live.Length + 1];
                    for (int i = 0; i < live.Length; i++) withContracts[i] = live[i];
                    withContracts[live.Length] = new JournalChapterData(live.Length, "Contracts", rows);
                    live = withContracts;
                }
            }

            if (live.Length == 0) return;
            IgJournalData.Chapters = live;
        }

        private void RefreshLiveTrade(string statusLine = null, bool done = false)
        {
            IgTradeData.Current = IgTradeData.Default;
            if (!(_host is ITradeSource tradeSrc)) return;

            var state = tradeSrc.ReadTradeState();
            var merchant = new TradeOfferData[state.MerchantItems.Count];
            for (int i = 0; i < state.MerchantItems.Count; i++)
            {
                var row = state.MerchantItems[i];
                merchant[i] = new TradeOfferData(row.TemplateId, row.Name, row.Category, row.Quantity, row.UnitPrice, row.CanAfford, row.Equipped, TradeActionKind.Buy, row.ItemId);
            }

            var player = new TradeOfferData[state.PlayerItems.Count];
            for (int i = 0; i < state.PlayerItems.Count; i++)
            {
                var row = state.PlayerItems[i];
                player[i] = new TradeOfferData(row.TemplateId, row.Name, row.Category, row.Quantity, row.UnitPrice, row.CanAfford, row.Equipped, TradeActionKind.Sell, row.ItemId);
            }

            var line = statusLine ?? (merchant.Length == 0 ? "There is nothing for sale here today." : "Choose what to buy or sell. Nothing changes hands until you do.");
            IgMockData.Player = IgMockData.Player with { Gold = state.PlayerGold };
            IgTradeData.Current = new TradeScreenData(
                state.MerchantName,
                state.SettlementName,
                state.PlayerGold,
                state.MerchantGold,
                line,
                merchant,
                player,
                state.PackUsed, state.PackRoom, state.ShelfUsed, state.ShelfRoom,
                done);
        }

        private void OpenTrade(VisualElement canvas, ulong traderId)
        {
            if (traderId != 0UL) (_host as ITradeSource)?.ChooseTrader(traderId); // else whoever was chosen at the counter
            RefreshLiveTrade();
            _activeTrade = new TradeView(canvas, StepBack, TradeAction);
        }

        private void OpenTradeFromDialog(ulong traderId)
        {
            if (_stage == null)
                return;

            CloseScreen();
            CloseBrowser();

            _activeScreenId = "trade";

            var canvas = _stage.Canvas;
            int before = canvas.childCount;
            OpenTrade(canvas, traderId);
            _activeScreen = canvas.childCount > before ? canvas.ElementAt(canvas.childCount - 1) : null;
        }

        private void RefreshLiveCrafting(string statusLine = null)
        {
            IgCraftingData.Current = IgCraftingData.Default;
            if (!(_host is ICraftingSource craftSrc)) return;

            var state = craftSrc.ReadCraftingState();
            var recipes = new CraftingRecipeData[state.Recipes.Count];
            for (int i = 0; i < state.Recipes.Count; i++)
            {
                var row = state.Recipes[i];
                recipes[i] = new CraftingRecipeData(
                    row.RecipeId,
                    row.Name,
                    row.Station,
                    row.IngredientSummary,
                    row.OutputSummary,
                    row.AvailabilityLabel,
                    row.CanCraft);
            }

            var line = statusLine ?? (recipes.Length == 0 ? "There is nothing to make here." : "The materials are used up when you start.");
            IgCraftingData.Current = new CraftingScreenData(state.StationName, line, recipes);
        }

        private void RefreshLiveSaveLoad(string statusLine = null)
        {
            IgSaveLoadData.Current = IgSaveLoadData.Default;
            if (!(_host is ISaveLoadSource saveSrc)) return;

            IgSaveLoadData.Current = BuildSaveLoadData(saveSrc.ReadSaveLoadState(), statusLine ?? "Choose a slot to save or load.");
        }

        /// <summary>Slot rows for the in-game screen and the main menu's Load Game list.</summary>
        public static SaveLoadScreenData BuildSaveLoadData(SaveLoadScreenState state, string statusLine)
        {
            var lookup = new Dictionary<string, EmberCrpg.Data.Save.SaveSlotMetadata>(StringComparer.Ordinal);
            for (int i = 0; i < state.Slots.Count; i++)
            {
                var meta = state.Slots[i];
                if (meta == null) continue;
                lookup[EmberCrpg.Presentation.Ember.Save.EmberSaveService.SlotIdOf(meta).FileStem()] = meta;
            }

            var rows = new List<SaveSlotViewData>(state.ManualSlotCap + 2);
            AddSaveSlotRow(rows, lookup, EmberCrpg.Data.Save.SaveSlotId.Quick);
            AddSaveSlotRow(rows, lookup, EmberCrpg.Data.Save.SaveSlotId.Auto);
            for (int i = 0; i < state.ManualSlotCap; i++)
                AddSaveSlotRow(rows, lookup, EmberCrpg.Data.Save.SaveSlotId.Manual(i));
            if (lookup.ContainsKey(EmberCrpg.Data.Save.SaveSlotId.Legacy.FileStem()))
                AddSaveSlotRow(rows, lookup, EmberCrpg.Data.Save.SaveSlotId.Legacy);

            return new SaveLoadScreenData(statusLine, rows.ToArray());
        }

        private LevelUpScreenState ReadLevelUpState()
        {
            if (_host is ILevelUpSource levelSrc)
                return levelSrc.ReadLevelUpState();

            var player = IgMockData.Player;
            var stats = new[]
            {
                new LevelUpStatRow("MIG", "MIG", player.Stats[0].Value),
                new LevelUpStatRow("AGI", "AGI", player.Stats[1].Value),
                new LevelUpStatRow("END", "END", player.Stats[2].Value),
                new LevelUpStatRow("MND", "MND", player.Stats[3].Value),
                new LevelUpStatRow("INS", "INS", player.Stats[4].Value),
                new LevelUpStatRow("PRE", "PRE", player.Stats[5].Value),
            };

            var choices = new List<LevelUpSpellRow>();
            foreach (var spell in WorldSpellCatalog.All)
                choices.Add(new LevelUpSpellRow(spell.TemplateId, spell.DisplayName, spell.School.ToString(), spell.ManaCost, SpellText.Effect(spell)));
            return new LevelUpScreenState(player.Name, player.Level, 5, stats, choices);
        }

        private CombatScreenState ReadCombatScreenState()
        {
            return _host is ICombatScreenSource combatSource
                ? combatSource.ReadCombatScreenState()
                : new CombatScreenState(false, "Unknown", 0, 0, 0, 0, 0, 0, string.Empty, 0, 0, string.Empty, System.Array.Empty<CombatSpellActionRow>());
        }

        private static string JournalStatusLabel(JournalEntryStatus status)
        {
            switch (status)
            {
                case JournalEntryStatus.Completed: return "Completed";
                case JournalEntryStatus.Failed: return "Failed";
                default: return "Active";
            }
        }

        private static void AddSaveSlotRow(List<SaveSlotViewData> rows, Dictionary<string, EmberCrpg.Data.Save.SaveSlotMetadata> lookup, EmberCrpg.Data.Save.SaveSlotId slot)
        {
            lookup.TryGetValue(slot.FileStem(), out var meta);
            rows.Add(new SaveSlotViewData(
                slot,
                EmberCrpg.Presentation.Ember.Save.SaveSlotLabelFormatter.Title(slot),
                EmberCrpg.Presentation.Ember.Save.SaveSlotLabelFormatter.Detail(slot, meta),
                meta != null));
        }

        private void OpenSettings()
        {
            CloseScreen();
            EmberCrpg.Presentation.Ember.UI.Options.OptionsScreen.Show(() => { BuildHud(); OpenScreen("pause"); });
        }

        private void GoToMainMenu()
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(EmberScenes.MainMenu);
        }

        private void LoadLastSave()
        {
            var result = _host is ISaveLoadCommandSink saveSink
                ? saveSink.LoadLatestSave()
                : new SaveLoadActionResult(false, "Loading is not available here.");
            if (result.Success) CloseScreen();
            else _activeDeath?.ShowMessage(result.Message);
        }

        private void CastFromBook(int slot)
        {
            CloseAll(); // the target is whoever stands under the crosshair when the spell leaves the hand
            UnityEngine.Object.FindFirstObjectByType<EmberCrpg.Presentation.Ember.Combat.EmberPlayerSpellCaster>()?.Cast(slot);
        }

        private LevelUpActionResult ConfirmLevelUp(LevelUpSelection selection)
        {
            if (!(_host is ILevelUpCommandSink levelSink))
                return new LevelUpActionResult(false, "Level-up commands are unavailable.");

            var result = levelSink.ApplyLevelUp(selection);
            if (result.Success)
                RefreshLivePlayer();

            Debug.Log("[InGameUI] level-up: " + result.Message);
            return result;
        }

        private void TradeAction(TradeActionRequest request)
        {
            if (!(_host is ITradeCommandSink tradeSink))
            {
                RefreshLiveTrade("Trade commands are unavailable in this scene.");
                _activeTrade?.Refresh();
                return;
            }

            var result = tradeSink.ExecuteTrade(request);
            RefreshLiveTrade(result.Message, result.Success);
            _activeTrade?.Refresh();
        }

        private void CraftAction(string recipeId)
        {
            if (!(_host is ICraftingCommandSink craftSink))
            {
                RefreshLiveCrafting("Craft commands are unavailable in this scene.");
                _activeCrafting?.Refresh();
                return;
            }

            var result = craftSink.ExecuteCraft(recipeId);
            RefreshLiveCrafting(result.Message);
            _activeCrafting?.Refresh();
        }
        // The road is walked behind a page, step by step, and the reload runs the proven EmberWorldHost.Awake path on the
        // carried world: whether the party arrived or halted, the place it is in is built fresh with no stale reference.
        // Returns why the journey did not start, or null when it did.
        private string FastTravelAction(ulong settlementId, bool byLand, bool working) => SetOut(adapter =>
            adapter.TryBeginTravel(settlementId, out _, out var message, byLand, working) ? null : message);

        // The button that was pressed names what more people will cost, so pressing it is the yes to that.
        private string ResumeJourneyAction() => SetOut(adapter =>
        {
            if (!adapter.TryResumeJourney(out var message, agreed: true)) return message;
            if (message != null) HudNotice.Show(message);
            return null;
        });

        private string SetOut(Func<DomainSimulationAdapter, string> start)
        {
            var hostMono = _host as MonoBehaviour;
            if (!(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter) || hostMono == null)
                return "Travel is not available here.";
            if (_timeSkipRunning) return "You are already on the road.";
            if (start(adapter) is { } refusal) return refusal;

            CloseAll();
            _timeSkipRunning = true; // until the reload: no key, no second journey
            Debug.Log($"[Travel] to {adapter.Journey.To}, {adapter.Journey.Legs.Count} tiles, {adapter.Journey.MinutesLeft} minutes to go");
            hostMono.StartCoroutine(TravelRoutine(adapter));
            return null;
        }

        // What a key may wait for. The picture stands still that long, and all the pictures between take time from the road.
        // The last step may take as long again, at the end of a month for instance.
        private const float TravelFrameSeconds = 0.04f;

        // A short way is over before one could say stop, so it takes at least a few seconds: two for a day, seven for a
        // week. A long one goes as fast as the world can live through it.
        private static float MostMinutesASecond(int minutes) => 1440f * (0.4f + 0.1f * minutes / 1440f);

        private System.Collections.IEnumerator TravelRoutine(DomainSimulationAdapter adapter)
        {
            var overlay = BuildTravelOverlay("On the road", out var label);
            var eye = UnityEngine.Camera.main;
            if (eye != null) eye.cullingMask = 0; // the place that was left stands behind the page until the next one is built
            bool stop = false;
            var halt = PageButton("STOP HERE", () => stop = true);
            halt.style.marginTop = 28;
            overlay.Add(halt);
            var hint = new Label("ESC stops as well. You then stand where the road is, can walk and camp, and go on from the map.");
            hint.style.fontSize = IgDesign.Px(13);
            hint.style.color = new Color(0.62f, 0.60f, 0.55f);
            hint.style.marginTop = 12;
            overlay.Add(hint);

            var journey = adapter.Journey;
            float started = Time.realtimeSinceStartup, pace = MostMinutesASecond(journey.Spent + journey.MinutesLeft);
            int spent = journey.Spent;
            float answering = 0f; // the time the player takes to answer is not the road's
            while (journey.Status != EmberCrpg.Domain.Overland.JourneyStatus.Halted && !journey.IsAtGoal)
            {
                if (journey.Status == EmberCrpg.Domain.Overland.JourneyStatus.Event)
                {
                    float met = Time.realtimeSinceStartup;
                    halt.style.display = hint.style.display = DisplayStyle.None;
                    yield return Meet(adapter, overlay, label, () => stop = true);
                    halt.style.display = hint.style.display = DisplayStyle.Flex;
                    answering += Time.realtimeSinceStartup - met;
                    if (journey.Status == EmberCrpg.Domain.Overland.JourneyStatus.Halted) break;
                }
                label.text = adapter.RoadInWords;
                yield return null;
                if (stop || EmberInput.PauseDown)
                {
                    halt.SetEnabled(false);
                    label.text = "The party stops.";
                    yield return null;
                    adapter.HaltJourney();
                    break;
                }
                // As many steps as fit in one frame, so a long road neither freezes the window nor crawls.
                float frame = Time.realtimeSinceStartup;
                while (journey.Spent - spent < (Time.realtimeSinceStartup - started - answering) * pace && adapter.AdvanceTravelStep()
                    && Time.realtimeSinceStartup - frame < TravelFrameSeconds) { }
            }
            journey.Watched += Time.realtimeSinceStartup - started - answering;
            adapter.ArriveAtDestination();
            // PLAYTEST FIX ("auto save yok"): arriving anywhere is a checkpoint.
            EmberCrpg.Presentation.Ember.Save.EmberSaveService.RequestArrivalAutosave();
            Debug.Log(FormattableString.Invariant($"[Travel] {(journey.IsAtGoal ? "arrived" : "halted")} at {adapter.PlaceInWords} after {(journey.Spent - spent) / 1440f:0.##} days ")
                + FormattableString.Invariant($"in {Time.realtimeSinceStartup - started - answering:0.00} s and {answering:0.0} s of answering, the whole journey so far {journey.Spent / 1440f:0.##} days in {journey.Watched:0.0} s."));
            // Carry the LIVE world across the reload: the old host's OnDestroy clears the locator mid-load,
            // and without this hand-off the new host would bootstrap a fresh default world (the bug where
            // travel ended in a black screen + "overland unavailable").
            EmberCrpg.Presentation.Ember.Bootstrap.EmberWorldContinuity.Carry(EmberDomainAdapterLocator.Current);
            UnityEngine.SceneManagement.SceneManager.LoadScene(EmberCrpg.Presentation.Ember.EmberScenes.GeneratedWorld);
        }

        private static Button PageButton(string text, Action click)
        {
            var button = new Button(click) { text = text };
            IgDesign.ResetButton(button);
            button.style.marginTop = 10;
            button.style.paddingTop = button.style.paddingBottom = 12;
            button.style.paddingLeft = button.style.paddingRight = 38;
            button.style.backgroundColor = IgDesign.Gold;
            button.style.color = IgDesign.Ink;
            button.style.fontSize = IgDesign.Px(16);
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            IgDesign.Radius(button, 10);
            return button;
        }

        // Something waits on the road. The clock stands still until it is answered, with the mouse or with the number of
        // the answer. The checkpoint before it holds the question, not an answer.
        private System.Collections.IEnumerator Meet(DomainSimulationAdapter adapter, VisualElement page, Label label, Action stop)
        {
            string said = null;
            bool fight = false, kept = false;
            while (adapter.ReadRoad() is { } scene)
            {
                string choice = null;
                label.text = scene.Title;
                var answers = new List<(string, Action)>();
                foreach (var offered in scene.Choices) answers.Add((offered.Label, () => choice = offered.Id));
                yield return Ask(page, scene.Text, answers, kept ? (Action)null : () => EmberCrpg.Presentation.Ember.Save.EmberSaveService.TryAutosaveActiveScene());
                kept = true;
                said = adapter.AnswerRoad(choice, out fight) ?? said;
                if (choice == EmberCrpg.Simulation.Overland.RoadEvents.Meet) yield break; // the rest is said to their face
            }
            Debug.Log("[Road] " + said);
            yield return Ask(page, said, fight ? new List<(string, Action)> { ("TO ARMS", () => { }) }
                : new List<(string, Action)> { ("GO ON", () => { }), ("STOP HERE", stop) });
        }

        /// <param name="shown">Done once the question can be read, because it takes a moment.</param>
        private static System.Collections.IEnumerator Ask(VisualElement page, string text, List<(string Label, Action Pick)> answers, Action shown = null)
        {
            var panel = new VisualElement();
            panel.style.alignItems = Align.Center;
            var words = new Label(text);
            words.style.fontSize = IgDesign.Px(18);
            words.style.color = new Color(0.86f, 0.82f, 0.74f);
            words.style.maxWidth = 720;
            words.style.whiteSpace = WhiteSpace.Normal;
            words.style.unityTextAlign = TextAnchor.MiddleCenter;
            words.style.marginTop = 18;
            words.style.marginBottom = 12;
            panel.Add(words);
            bool answered = false;
            void Pick(int index)
            {
                if (answered) return;
                answered = true;
                answers[index].Pick();
            }
            for (int i = 0; i < answers.Count; i++)
            {
                int index = i;
                panel.Add(PageButton($"{i + 1} · {answers[i].Label}", () => Pick(index)));
            }
            page.Add(panel);
            if (shown != null)
            {
                yield return null;
                yield return null;
                shown();
            }
            while (!answered)
            {
                yield return null;
                var keys = UnityEngine.InputSystem.Keyboard.current;
                for (int i = 0; keys != null && i < answers.Count && i < 9; i++)
                    if (keys[UnityEngine.InputSystem.Key.Digit1 + i].wasPressedThisFrame) Pick(i);
            }
            panel.RemoveFromHierarchy();
        }

        // Proof drivers press BEGIN like a player would (playtest catch: the overlay sat
        // unclicked across every scripted screenshot).
        public static System.Action ActiveOpeningDismiss;

        private Label _ending;

        // The adapter asks for this page when the story is over. The clock stands still while it is up, so the
        // narrator's last words are fetched here.
        private void ShowEnding()
        {
            if (!(EmberDomainAdapterLocator.Current is DomainSimulationAdapter teller)) return;
            if (ActiveOpeningDismiss == null) _ending = null;
            if (_ending != null)
            {
                teller.AdvanceTick(teller.TickIndex);
                _ending.text = teller.LatestStory;
                EmberCrpg.Presentation.Ember.Audio.SpeechDirector.FeedFinal(EmberCrpg.Presentation.Ember.Audio.SpeechDirector.Narrator, _ending.text);
            }
            else if (EmberCrpg.Presentation.Ember.WorldDirector.RuntimeMainQuestMirror.FinaleRequested && !IsAnyOpen())
            {
                EmberCrpg.Presentation.Ember.WorldDirector.RuntimeMainQuestMirror.FinaleRequested = false;
                _ending = ShowPage(teller.World.IsShortAdventure ? "HOME AGAIN" : teller.World.MainQuest.KeptPact ? "THE WARDEN RESTS" : "THE WARDEN FALLS", teller.LatestStory,
                    "Design and code by msbel", "CONTINUE");
                if (teller.EndingPicture is { } ending)
                    _ending.parent.Insert(_ending.parent.IndexOf(_ending), new PaintedPicture(ending, null, 540, 360) { style = { marginTop = 16 } });
                Debug.Log("[MainQuest] finale overlay raised — credits on screen.");
            }
        }

        // The page a story opens and closes on.
        private Label ShowPage(string heading, string body, string footer, string button)
        {
            var overlay = new VisualElement();
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0; overlay.style.top = 0; overlay.style.right = 0; overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.05f, 0.04f, 0.04f, 0.96f);
            IgDesign.ApplyFont(overlay, IgDesign.Serif);
            overlay.style.justifyContent = Justify.Center;
            overlay.style.alignItems = Align.Center;

            var title = new Label(heading);
            title.style.fontSize = IgDesign.Px(34);
            title.style.color = new Color(0.85f, 0.72f, 0.45f);
            overlay.Add(title);

            var story = new Label(body);
            story.style.fontSize = IgDesign.Px(18);
            story.style.color = new Color(0.82f, 0.79f, 0.74f);
            story.style.maxWidth = 640;
            story.style.whiteSpace = WhiteSpace.Normal; // PLAYTEST: long lines WRAP, never truncate
            story.style.marginTop = 16;
            overlay.Add(story);

            var hint = new Label(footer);
            hint.style.fontSize = IgDesign.Px(14);
            hint.style.color = new Color(0.62f, 0.60f, 0.55f);
            hint.style.marginTop = 14;
            overlay.Add(hint);

            // While this is set IsAnyOpen is true, so Update frees the cursor and pauses like any screen.
            System.Action dismiss = () =>
            {
                overlay.RemoveFromHierarchy();
                ActiveOpeningDismiss = null;
                HudNotice.Clear();
                EmberCrpg.Presentation.Ember.Audio.SpeechDirector.StopConversationSpeech();
            };
            ActiveOpeningDismiss = dismiss;
            var begin = new Button(() => dismiss()) { text = button };
            IgDesign.ResetButton(begin);
            begin.style.marginTop = 22;
            begin.style.paddingTop = begin.style.paddingBottom = 12;
            begin.style.paddingLeft = begin.style.paddingRight = 38;
            begin.style.backgroundColor = IgDesign.Gold;
            begin.style.color = IgDesign.Ink;
            begin.style.fontSize = IgDesign.Px(16);
            begin.style.letterSpacing = 2f;
            begin.style.unityFontStyleAndWeight = FontStyle.Bold;
            IgDesign.ApplyFont(begin, IgDesign.Serif);
            IgDesign.Radius(begin, 10);
            overlay.Add(begin);
            _stage?.Canvas?.Add(overlay); // same canvas the travel overlay rides
            EmberCrpg.Presentation.Ember.Audio.SpeechDirector.FeedFinal(EmberCrpg.Presentation.Ember.Audio.SpeechDirector.Narrator, body);
            return story;
        }

        private VisualElement BuildTravelOverlay(string title, out Label dayLabel)
        {
            var overlay = new VisualElement();
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0; overlay.style.top = 0; overlay.style.right = 0; overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.05f, 0.04f, 0.04f, 0.97f);
            IgDesign.ApplyFont(overlay, IgDesign.Serif);
            overlay.style.justifyContent = Justify.Center;
            overlay.style.alignItems = Align.Center;

            var titleLabel = new Label(title);
            titleLabel.style.fontSize = IgDesign.Px(30);
            titleLabel.style.color = new Color(0.85f, 0.72f, 0.45f);
            overlay.Add(titleLabel);

            dayLabel = new Label("...");
            dayLabel.style.fontSize = IgDesign.Px(18);
            dayLabel.style.color = new Color(0.78f, 0.75f, 0.70f);
            dayLabel.style.marginTop = 10;
            dayLabel.style.unityTextAlign = TextAnchor.UpperCenter;
            overlay.Add(dayLabel);

            _stage.Canvas.Add(overlay); // travel: the scene reload tears it down; wait/rest removes it itself
            return overlay;
        }

        private bool _timeSkipRunning;
        private bool _speechCheckDone;
        private VisualElement _hurtFlash;
        private float _hurtFlashUntil;
        private int _lastHpSeen = -1;

        // BUYER FEEL: a red EDGE vignette - border only, the centre stays clear, 0.35s fade.
        private void ShowHurtFlash()
        {
            if (_hurtFlash == null)
            {
                var canvas = _stage?.Canvas;
                if (canvas == null) return;
                _hurtFlash = new VisualElement();
                _hurtFlash.style.position = Position.Absolute;
                _hurtFlash.style.left = 0; _hurtFlash.style.top = 0;
                _hurtFlash.style.right = 0; _hurtFlash.style.bottom = 0;
                _hurtFlash.pickingMode = PickingMode.Ignore;
                var red = new Color(0.78f, 0.09f, 0.06f, 1f);
                _hurtFlash.style.borderLeftWidth = 22; _hurtFlash.style.borderRightWidth = 22;
                _hurtFlash.style.borderTopWidth = 22; _hurtFlash.style.borderBottomWidth = 22;
                _hurtFlash.style.borderLeftColor = red; _hurtFlash.style.borderRightColor = red;
                _hurtFlash.style.borderTopColor = red; _hurtFlash.style.borderBottomColor = red;
                canvas.Add(_hurtFlash);
            }
            _hurtFlash.style.opacity = 0.85f;
            _hurtFlashUntil = Time.unscaledTime + 0.35f;
        }

        private void UpdateHurtFlash()
        {
            if (_hurtFlash == null) return;
            float remain = _hurtFlashUntil - Time.unscaledTime;
            _hurtFlash.style.opacity = Mathf.Clamp01(remain / 0.35f) * 0.85f;
        }

        // Chosen on the page of WaitView. The world lives through the hours one by one (schedules, needs, weather),
        // nothing is teleported.
        private void LieDown(DomainSimulationAdapter adapter)
        {
            CloseScreen();
            string camp = null;
            if (adapter.World.OpenLand != null && !adapter.MakeCamp(out camp))
            {
                HudNotice.Show(camp);
                return;
            }
            StartCoroutine(TimeSkipRoutine(adapter, TimeSkip.Rest, camp));
        }

        private enum TimeSkip { Wait, Rest, Watch }

        /// <param name="camp">What the night in open land will be like, or null under a roof.</param>
        private System.Collections.IEnumerator TimeSkipRoutine(DomainSimulationAdapter adapter, TimeSkip kind, string camp = null)
        {
            _timeSkipRunning = true;
            int minutes = adapter.TakeWait();
            if (kind != TimeSkip.Wait) minutes = 60 * adapter.RestHoursUntilDawn();
            int hours = (minutes + 59) / 60, passed = 0;
            string stopped = null;
            var overlay = BuildTravelOverlay(kind == TimeSkip.Watch ? "The Night Watch" : camp != null ? "Camp" : kind.ToString(), out var label);
            if (camp != null)
            {
                label.text = camp;
                yield return new WaitForSecondsRealtime(1.6f);
            }
            for (int h = 1; h <= hours && stopped == null; h++)
            {
                int step = Mathf.Min(60, minutes - passed);
                adapter.WaitFor(step);
                passed += step;
                var now = adapter.World.Time;
                label.text = (kind == TimeSkip.Rest ? $"You sleep - hour {h} of {hours}"
                    : kind == TimeSkip.Watch ? $"You stand the watch. Hour {h} of {hours}" : hours == 1 ? "An hour passes..." : $"You wait - hour {h} of {hours}") + $"\nDay {now.DayOfYear}, {now.Hour:00}:{now.Minute:00}";
                stopped = adapter.WhatStopsTheWait(kind == TimeSkip.Wait ? minutes - passed : 0);
                yield return new WaitForSecondsRealtime(Mathf.Min(0.08f, 2f / hours)); // one sees the clock go round
            }
            if (stopped != null)
            {
                if (kind == TimeSkip.Rest) adapter.ApplyRest(passed / 60);
                label.text = stopped;
                adapter.LogCombat(stopped);
                yield return new WaitForSecondsRealtime(1.6f);
            }
            else if (kind == TimeSkip.Watch)
            {
                label.text = adapter.FinishNightWatch();
                yield return new WaitForSecondsRealtime(3f);
            }
            else if (camp != null)
            {
                label.text = adapter.BreakCamp();
                yield return new WaitForSecondsRealtime(1.6f);
            }
            else if (kind == TimeSkip.Rest)
            {
                adapter.ApplyRest(hours);
                label.text = "Day breaks. You feel mended.";
                yield return new WaitForSecondsRealtime(0.9f);
            }
            else
            {
                yield return new WaitForSecondsRealtime(0.4f);
            }
            overlay.RemoveFromHierarchy();
            _timeSkipRunning = false;
        }

        private void CombatAction(string actionId)
        {
            var commands = EmberDomainAdapterLocator.PlayerCommandSink;
            if (commands == null)
            {
                Debug.Log("[InGameUI] combat commands unavailable.");
                return;
            }

            // Whatever comes of it, the command has said so itself.
            if (string.Equals(actionId, "attack", StringComparison.Ordinal))
            {
                commands.TryMeleeStrike(string.Empty, EmberRuntimeOptionsProvider.Current.Combat.MeleeRawDamage);
            }
            else if (!string.IsNullOrEmpty(actionId) && actionId.StartsWith("cast:", StringComparison.Ordinal))
            {
                var indexText = actionId.Substring("cast:".Length);
                if (int.TryParse(indexText, out var slotIndex))
                    commands.TryCastSpell(slotIndex);
            }

            _activeCombat?.Refresh(ReadCombatScreenState());
        }

        private void SaveSlot(EmberCrpg.Data.Save.SaveSlotId slot)
        {
            if (!(_host is ISaveLoadCommandSink saveSink))
            {
                RefreshLiveSaveLoad("Save service is unavailable.");
                _activeSaveLoad?.Refresh();
                return;
            }

            var result = saveSink.SaveToSlot(slot);
            RefreshLiveSaveLoad(result.Message);
            _activeSaveLoad?.Refresh();
        }

        private void DeleteSlot(EmberCrpg.Data.Save.SaveSlotId slot)
        {
            RefreshLiveSaveLoad(EmberCrpg.Presentation.Ember.Save.EmberSaveService.DeleteFromUi(slot).Message);
            _activeSaveLoad?.Refresh();
        }

        private void LoadSlot(EmberCrpg.Data.Save.SaveSlotId slot)
        {
            if (!(_host is ISaveLoadCommandSink saveSink))
            {
                RefreshLiveSaveLoad("Load service is unavailable.");
                _activeSaveLoad?.Refresh();
                return;
            }

            var result = saveSink.LoadFromSlot(slot);
            if (result.Success)
            {
                CloseScreen();
                return;
            }

            RefreshLiveSaveLoad(result.Message);
            _activeSaveLoad?.Refresh();
        }
        // ── input. The keys come from EmberKeys, so a rebind changes them here and on every hint. A screen's own
        // key closes it again. The death screen, the options, a journey and a night's sleep take no screen keys.
        private void HandleScreenInput()
        {
            HoldToSpeak();
            if (_deathScreenShown || _timeSkipRunning || EmberCrpg.Presentation.Ember.UI.Options.OptionsScreen.IsOpen) return;
            if (EmberInput.PauseDown) { StepBack(); return; }
            if (IsTextInputFocused()) return; // typing "r" must not reopen the screen
            if (_activeDialog != null && EmberInput.NumberKeyDown() > 0)
            {
                _activeDialog.ChooseTopic(EmberInput.NumberKeyDown());
                return;
            }
            if (_activeWait != null && EmberInput.KeyDown(KeyCode.LeftArrow)) _activeWait.Step(-1);
            else if (_activeWait != null && EmberInput.KeyDown(KeyCode.RightArrow)) _activeWait.Step(1);
            else if (_activeWait != null && EmberInput.KeyDown(KeyCode.Return)) { _activeWait.Wait(); return; }
            if (_activeDialog != null && EmberInput.KeyDown(KeyCode.DownArrow)) _activeDialog.MarkTopic(1);
            else if (_activeDialog != null && EmberInput.KeyDown(KeyCode.UpArrow)) _activeDialog.MarkTopic(-1);
            else if (_activeDialog != null && EmberInput.KeyDown(KeyCode.Return)) _activeDialog.TakeMarkedTopic();
            foreach (var row in EmberKeys.All)
            {
                if (!EmberInput.Pressed(row.Id)) continue;
                switch (row.Id)
                {
                    case "character": case "inventory": case "worldmap": case "journal":
                    case "colony": case "consul": case "crafting":
                        if (_activeScreenId == row.Id) CloseScreen(); else OpenScreen(row.Id);
                        return;
                    case "say":
                        if (!IsAnyOpen()) OpenScreen("say");
                        return;
                    case "screens": ToggleBrowser(); return;
                    case "wait": case "rest":
                        if (_activeWait == null) { if (!IsAnyOpen()) OpenScreen(DomainSimulationAdapter.RestPage); }
                        else if (row.Id == "rest") _activeWait.Sleep();
                        else CloseScreen();
                        return;
                    case "lantern":
                        if (!IsAnyOpen()) (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.SwitchLantern();
                        return;
                }
            }
        }

        // One step: a screen opened from the pause menu returns to it, any other closes, and with nothing open
        // the pause menu opens.
        private void StepBack()
        {
            if (_backToPause) OpenScreen("pause");
            else if (IsAnyOpen()) CloseAll();
            else OpenScreen("pause");
        }

        // True when a TextField (or its inner text input) holds focus — suppresses screen hotkeys while typing.
        private bool IsTextInputFocused()
        {
            var focused = _stage?.Canvas?.panel?.focusController?.focusedElement as VisualElement;
            if (focused == null) return false;
            return focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null;
        }

        private bool IsAnyOpen() =>
            ActiveOpeningDismiss != null ||
            _activeScreen != null ||
            _timeSkipRunning ||
            EmberCrpg.Presentation.Ember.UI.Options.OptionsScreen.IsOpen ||
            (_dropdown != null && _dropdown.style.display == DisplayStyle.Flex) ||
            (_stage != null && _stage.Canvas.Q("IgModalOverlay") != null);

        private void ToggleBrowser()
        {
            if (_dropdown == null) return;
            bool show = _dropdown.style.display != DisplayStyle.Flex;
            CloseScreen();   // a modal and the browser are mutually exclusive
            _dropdown.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void CloseBrowser() { if (_dropdown != null) _dropdown.style.display = DisplayStyle.None; }
        private void CloseAll() { CloseScreen(); CloseBrowser(); }

        /// <summary>Proof/diagnostic hook: open a screen by id from the screenshot driver (verification tours).</summary>
        public void ProofOpenScreen(string id)
        {
            // Diagnostics for the known-broken proof tour (modals render manually but not in proof captures):
            // these counters tell the next autoplay log whether the overlay was even added to the canvas.
            int before = _stage?.Canvas != null ? _stage.Canvas.childCount : -1;
            OpenScreen(id);
            int after = _stage?.Canvas != null ? _stage.Canvas.childCount : -1;
            UnityEngine.Debug.Log($"[ProofUI] open '{id}': stage={(_stage != null)} canvas {before}->{after} active={(_activeScreen != null)}");

            // Proof-modal render hunt: the overlay ATTACHES (childCount grows) but never shows in captures.
            // One frame later, log the attached element's RESOLVED geometry — zero size / display:none /
            // opacity 0 each point to a different root cause.
            var canvas = _stage?.Canvas;
            canvas?.schedule.Execute(() =>
            {
                var last = canvas.childCount > 0 ? canvas[canvas.childCount - 1] : null;
                UnityEngine.Debug.Log(last == null
                    ? $"[ProofUI] modal probe '{id}': canvas is EMPTY one frame later"
                    : $"[ProofUI] modal probe '{id}': last='{last.name}' size={last.resolvedStyle.width:0}x{last.resolvedStyle.height:0} " +
                      $"display={last.resolvedStyle.display} opacity={last.resolvedStyle.opacity:0.##} visible={last.visible}");
            }).ExecuteLater(120);
        }

        /// <summary>Proof/diagnostic hook: programmatic Escape — close any open modal/browser between captures.</summary>
        public void ProofCloseScreens() => CloseAll();

        // The player's approved portrait travels from character creation as PNG bytes on the pending
        // worldgen intent (real forge face if it generated, else the deterministic creation swatch).
        // Build it into a Sprite once and cache it so the Character screen shows the real likeness
        // instead of the "C" glyph fallback. Returns null when no portrait was carried.
        private Sprite _playerPortraitSprite;
        private bool _playerPortraitResolved;
        private Sprite TryGetPlayerPortraitSprite(bool forceRefresh = false)
        {
            int version = PlayerPortraitHandoff.Version;
            if (!forceRefresh && _playerPortraitResolved && version == _playerPortraitVersion)
                return _playerPortraitSprite;
            _playerPortraitResolved = true;

            if (_playerPortraitSprite != null)
            {
                Destroy(_playerPortraitSprite.texture);
                Destroy(_playerPortraitSprite);
            }
            _playerPortraitSprite = PlayerPortraitHandoff.TryCreateSprite();
            _playerPortraitVersion = version;
            return _playerPortraitSprite;
        }

        private static readonly (string id, string label)[] AllScreens =
        {
            ("inventory", "Inventory"), ("character", "Character"), ("spellbook", "Spellbook"),
            ("journal", "Journal"), ("worldmap", "World Map"), (DomainSimulationAdapter.RestPage, "Wait or Rest"), ("colony", "Settlement"), ("consul", "Ask the DM"),
            ("crafting", "Crafting"), ("savegame", "Save / Load"), ("pause", "Pause"),
        };

        // A ☰ pill at top-centre with every screen the player may open anywhere. Talk, loot, trade, combat,
        // level-up and death open from the world, so they are not listed.
        private void BuildScreenBrowser(VisualElement canvas)
        {
            var wrap = new VisualElement { pickingMode = PickingMode.Ignore }; // the clock and its button lie beside the pill
            // Full-width row, children centred — robustly keeps the pill + dropdown centred under the ☰ (the old
            // left:50% + translate slid the opened dropdown off to the right).
            wrap.style.position = Position.Absolute; wrap.style.top = 8; wrap.style.left = 0; wrap.style.right = 0;
            wrap.style.alignItems = Align.Center;

            _dropdown = new VisualElement();
            var dropdown = _dropdown;
            dropdown.style.display = DisplayStyle.None;
            dropdown.style.flexDirection = FlexDirection.Row; dropdown.style.flexWrap = Wrap.Wrap;
            dropdown.style.maxWidth = 720; dropdown.style.marginTop = 6;
            dropdown.style.backgroundColor = IgDesign.C(8, 6, 4, 0.96f);
            IgDesign.Border(dropdown, IgDesign.PA(0.18f), 1); IgDesign.Radius(dropdown, 12);
            dropdown.style.paddingTop = 12; dropdown.style.paddingBottom = 12;
            dropdown.style.paddingLeft = 14; dropdown.style.paddingRight = 14;
            foreach (var (id, label) in AllScreens)
            {
                var sid = id;
                var b = new Button(() => { OpenScreen(sid); dropdown.style.display = DisplayStyle.None; }) { text = label };
                IgDesign.ResetButton(b);
                b.style.fontSize = IgDesign.Px(11); b.style.color = IgDesign.ParchDim; IgDesign.ApplyFont(b, IgDesign.Sans);
                b.style.backgroundColor = IgDesign.C(22, 17, 10, 0.65f); IgDesign.Border(b, IgDesign.PA(0.14f), 1);
                IgDesign.Radius(b, 7); b.style.marginRight = 6; b.style.marginTop = 6;
                b.style.paddingLeft = 12; b.style.paddingRight = 12; b.style.paddingTop = 7; b.style.paddingBottom = 7;
                dropdown.Add(b);
            }

            var pill = new Button(() =>
                dropdown.style.display = dropdown.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None)
            { text = "☰ SCREENS" };
            IgDesign.ResetButton(pill);
            pill.style.fontSize = IgDesign.Px(11); pill.style.letterSpacing = 1.3f; pill.style.color = IgDesign.Gold;
            IgDesign.ApplyFont(pill, IgDesign.Sans); pill.style.unityFontStyleAndWeight = FontStyle.Bold;
            pill.style.backgroundColor = IgDesign.C(6, 5, 3, 0.88f); IgDesign.Border(pill, IgDesign.PA(0.30f), 1);
            IgDesign.Radius(pill, 999); pill.style.paddingLeft = 20; pill.style.paddingRight = 20;
            pill.style.paddingTop = 7; pill.style.paddingBottom = 7;

            wrap.Add(pill); wrap.Add(dropdown);
            canvas.Add(wrap);
        }
    }
}
