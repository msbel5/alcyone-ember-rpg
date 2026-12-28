using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using EmberCrpg.Presentation.Ember.WorldDirector;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame
{
    /// <summary>Live values the World HUD shows — populated each frame by the in-game UI controller.</summary>
    public struct WorldHudData
    {
        public string Location;     // "Day 3 · Dusk · Ashton Crossroads"
        public string EventLine;    // the open quest step
        public string Notice;       // what just happened; leaves by itself
        public string Prompt;       // what the interact key does now, empty for nothing
        public bool ScreenOpen;     // hides the crosshair and the prompt under a screen
        public string CompassLine;  // optional quest/navigation target
        public string SideLine;    // beside the story: an errand, or the delve of the short adventure
        public string EnemyName;    // F13 live combat: bound enemy (empty = no encounter)
        public int EnemyHp, EnemyHpMax;
        public bool Guarding;       // the player holds a guard
        public int Gold, Level;
        public string ClassName;
        public int Hp, HpMax, Fatigue, FatigueMax, Mana, ManaMax;
        public IReadOnlyList<EmberCrpg.Simulation.Magic.SpellStatus> Spells; // in the order of their keys
    }

    /// <summary>
    /// The World HUD overlay — TopBar (day/time/location · gold · level) + BottomHud (event line · HP/FAT/MP
    /// vitals · 5-slot spell bar · I/C/M/J/K/DM buttons). A 1:1 port of ig-ds.jsx TopBar + BottomHud. Sits on the
    /// in-game stage over the live 3D world; <see cref="Refresh"/> binds real values each frame. Bars/labels
    /// ignore picking so they never eat world clicks; only the buttons are interactive.
    /// </summary>
    public sealed class WorldHudView
    {
        public Action<string> OnOpenScreen;   // "inventory" / "character" / "worldmap" / "journal" / "colony"
        public Action OnConsulDm;

        /// <summary>Everything the HUD draws. The controller removes it to rebuild the HUD after a settings change.</summary>
        public readonly VisualElement Root = new VisualElement();

        private readonly Label _location, _gold, _level, _eventLine, _compassLine, _sideLine, _enemyName, _notice, _prompt, _myBlow, _foeBlow;
        private readonly VisualElement _enemyPanel, _enemyBarFill, _crosshair, _questBlock;
        private readonly VitalBar _hp, _fat, _mp;
        private readonly List<(VisualElement Slot, Label Name, Label State)> _spellSlots = new List<(VisualElement, Label, Label)>();
        private int _myBlowSeen = WorldCombatFeedbackFeed.MyBlowStamp, _foeBlowSeen = WorldCombatFeedbackFeed.FoeBlowStamp;
        private float _myBlowUntil, _foeBlowUntil;

        public WorldHudView()
        {
            var canvas = Root;
            canvas.pickingMode = PickingMode.Ignore;
            canvas.style.position = Position.Absolute;
            canvas.style.left = 0; canvas.style.right = 0; canvas.style.top = 0; canvas.style.bottom = 0;

            // ── TOP BAR (height 48) ──
            var top = Row();
            top.pickingMode = PickingMode.Ignore;
            top.style.position = Position.Absolute; top.style.left = 0; top.style.right = 0; top.style.top = 0;
            top.style.height = 48; top.style.alignItems = Align.Center;
            top.style.paddingLeft = 28; top.style.paddingRight = 28;
            top.style.backgroundColor = Alpha(VoidWarm, 0.45f);
            _location = Text("", Sans, 14, PA(0.85f));
            _location.style.letterSpacing = 1f;
            top.Add(_location);
            var rest = Chip(Inputs.EmberKeys.Name("wait") + " · REST", () => OnOpenScreen?.Invoke("rest"), 12); // beside the clock it moves
            rest.style.height = 28;
            rest.style.marginLeft = 16;
            rest.style.flexShrink = 0;
            top.Add(rest);
            var topRight = Row(); topRight.style.marginLeft = StyleKeyword.Auto;
            topRight.style.alignItems = Align.Center;
            _gold = Text("", Sans, 14, Amber, FontStyle.Bold);
            _gold.style.marginRight = 12;
            topRight.Add(_gold);
            _level = Text("", Sans, 14, PA(0.75f));
            topRight.Add(_level);
            top.Add(topRight);
            canvas.Add(top);

            // ── CROSSHAIR + what the interact key does with the thing under it ──
            _crosshair = new VisualElement { pickingMode = PickingMode.Ignore };
            _crosshair.style.position = Position.Absolute;
            _crosshair.style.left = 957; _crosshair.style.top = 537;
            _crosshair.style.width = 6; _crosshair.style.height = 6;
            _crosshair.style.backgroundColor = WA(0.85f);
            Border(_crosshair, C(0, 0, 0, 0.7f), 1); Radius(_crosshair, 3);
            canvas.Add(_crosshair);
            _prompt = Banner(canvas, 18, Parch);
            // Under the crosshair lies the body of whoever stands there, over it the face. So all words of the moment go
            // below, each with a place of its own: the blow, the foe's blow, the key. What happened stands at the side.
            _prompt.parent.style.bottom = 132;

            // ── NOTICES: hits, refusals, "Saved." — below the day and the place, gone after a few seconds ──
            _notice = Banner(canvas, 17, Parch);
            _notice.parent.style.top = 62;
            _notice.parent.style.left = 26;
            _notice.parent.style.justifyContent = Justify.FlexStart;
            _notice.style.maxWidth = 560;
            _notice.style.unityTextAlign = TextAnchor.UpperLeft;

            // ── THE FIGHT IN A WORD: the player's last blow under the crosshair, the foe's over the key ──
            _myBlow = Banner(canvas, 20, Gold);
            _myBlow.parent.style.top = 640;
            _foeBlow = Banner(canvas, 20, Parch);
            _foeBlow.parent.style.bottom = 226;

            // ── COMPASS STRIP (thin, just above the vitals) — rotates with the player; N = map north (+Z).
            _compassStrip = Text("", Sans, 13, PA(0.80f), FontStyle.Bold);
            _compassStrip.pickingMode = PickingMode.Ignore;
            _compassStrip.style.position = Position.Absolute;
            _compassStrip.style.left = 0;
            _compassStrip.style.right = 0;
            _compassStrip.style.bottom = 96;
            _compassStrip.style.unityTextAlign = TextAnchor.MiddleCenter;
            _compassStrip.style.letterSpacing = 2f;
            canvas.Add(_compassStrip);

            // ── ENEMY PANEL (F13 live combat — Daggerfall-style, no pause): name + red HP bar, top-right
            // under the top bar; visible only while an encounter is bound. ──
            _enemyPanel = new VisualElement();
            _enemyPanel.pickingMode = PickingMode.Ignore;
            _enemyPanel.style.position = Position.Absolute;
            _enemyPanel.style.right = 16; _enemyPanel.style.top = 56;
            _enemyPanel.style.paddingLeft = 12; _enemyPanel.style.paddingRight = 12;
            _enemyPanel.style.paddingTop = 8; _enemyPanel.style.paddingBottom = 10;
            _enemyPanel.style.backgroundColor = Alpha(VoidWarm, 0.78f);
            Border(_enemyPanel, Health, 1);
            Radius(_enemyPanel, 10);
            _enemyPanel.style.display = DisplayStyle.None;
            _enemyName = Text("", Sans, 14, Parch, FontStyle.Bold);
            _enemyName.style.letterSpacing = 0.6f;
            _enemyName.style.marginBottom = 5;
            _enemyPanel.Add(_enemyName);
            var enemyBar = new VisualElement();
            enemyBar.style.width = 190; enemyBar.style.height = 9;
            enemyBar.style.backgroundColor = PA(0.14f);
            Radius(enemyBar, 4);
            _enemyBarFill = new VisualElement();
            _enemyBarFill.style.height = Length.Percent(100);
            _enemyBarFill.style.backgroundColor = Health;
            Radius(_enemyBarFill, 4);
            enemyBar.Add(_enemyBarFill);
            _enemyPanel.Add(enemyBar);
            canvas.Add(_enemyPanel);

            // ── BOTTOM HUD (height 90) ──
            var bottom = Row();
            bottom.pickingMode = PickingMode.Ignore;
            bottom.style.position = Position.Absolute; bottom.style.left = 0; bottom.style.right = 0; bottom.style.bottom = 0;
            bottom.style.height = 90; bottom.style.alignItems = Align.FlexEnd;
            bottom.style.paddingLeft = 26; bottom.style.paddingRight = 26; bottom.style.paddingBottom = 18;

            // The quest stands in the corner of the canvas and not in the bar, which would cut a long line at its own
            // height. The bar keeps the place free.
            var corner = new VisualElement { pickingMode = PickingMode.Ignore };
            corner.style.width = 340; corner.style.flexShrink = 0;
            bottom.Add(corner);
            var eventWrap = new VisualElement();
            eventWrap.style.position = Position.Absolute; eventWrap.style.left = 26; eventWrap.style.bottom = 18; eventWrap.style.width = 340;
            eventWrap.pickingMode = PickingMode.Ignore;
            eventWrap.style.backgroundColor = Alpha(VoidWarm, 0.72f); Radius(eventWrap, 9);
            eventWrap.style.paddingLeft = 12; eventWrap.style.paddingRight = 12;
            eventWrap.style.paddingTop = 8; eventWrap.style.paddingBottom = 8;
            _questBlock = eventWrap;
            _compassLine = Text("", Sans, 13, Gold, FontStyle.Bold);
            _compassLine.style.whiteSpace = WhiteSpace.Normal;
            _compassLine.style.letterSpacing = 0.8f;
            _compassLine.style.marginBottom = 4;
            _compassLine.style.display = DisplayStyle.None;
            eventWrap.Add(_compassLine);
            // F9 ("zindanı bulamadım"): a second, ALWAYS-ON pointer row — nearest dungeon, quest-independent.
            _sideLine = Text("", Sans, 13, EmberGlow, FontStyle.Bold);
            _sideLine.style.whiteSpace = WhiteSpace.Normal;
            _sideLine.style.letterSpacing = 0.8f;
            _sideLine.style.marginBottom = 4;
            _sideLine.style.display = DisplayStyle.None;
            eventWrap.Add(_sideLine);
            _eventLine = Text("", Serif, 15, Parch);
            _eventLine.style.whiteSpace = WhiteSpace.Normal;
            eventWrap.Add(_eventLine);

            // vitals (flex 1)
            var vitals = Row(); vitals.style.flexGrow = 1; vitals.style.marginLeft = 24;
            _hp = new VitalBar("HP", Health); _fat = new VitalBar("FAT", Fatigue); _mp = new VitalBar("MP", Mana);
            _hp.Root.style.marginRight = 9; _fat.Root.style.marginRight = 9;
            vitals.Add(_hp.Root); vitals.Add(_fat.Root); vitals.Add(_mp.Root);
            bottom.Add(vitals);

            // spell bar (5 slots)
            var spells = Row(); spells.style.flexShrink = 0; spells.style.marginLeft = 24;
            for (int i = 0; i < 5; i++)
            {
                var slot = new VisualElement();
                slot.style.width = Fit(116); slot.style.height = Fit(50); Radius(slot, 9);
                slot.style.marginRight = i < 4 ? 6 : 0;
                slot.style.backgroundColor = Dark(0.6f);
                Border(slot, PA(0.18f), 1);
                slot.style.alignItems = Align.Center; slot.style.justifyContent = Justify.Center;
                var name = Text("", Sans, 12, ParchDim, FontStyle.Bold);
                var state = Text("", Sans, 12, PA(0.65f));
                name.style.whiteSpace = WhiteSpace.NoWrap; state.style.whiteSpace = WhiteSpace.NoWrap;
                state.style.marginTop = 3;
                slot.Add(name);
                slot.Add(state);
                _spellSlots.Add((slot, name, state));
                spells.Add(slot);
            }
            bottom.Add(spells);

            // buttons I / C / M / J / K + DM
            var buttons = Row(); buttons.style.flexShrink = 0; buttons.style.marginLeft = 24;
            buttons.style.alignItems = Align.FlexEnd;
            foreach (var screen in new[] { "inventory", "character", "worldmap", "journal", "colony" })
            {
                var s = screen;
                var b = new Button(() => OnOpenScreen?.Invoke(s)) { text = Inputs.EmberKeys.Name(s) };
                ResetButton(b);
                b.style.minWidth = 34; b.style.height = 34; Radius(b, 7);
                b.style.paddingLeft = 6; b.style.paddingRight = 6;
                b.style.marginRight = 6;
                b.style.backgroundColor = Dark(0.72f); Border(b, PA(0.18f), 1);
                b.style.fontSize = Px(13); b.style.color = PA(0.80f); ApplyFont(b, Sans);
                b.style.unityFontStyleAndWeight = FontStyle.Bold;
                buttons.Add(b);
            }
            // What the town hears, and what only the one at the table hears.
            foreach (var (text, click) in new (string, Action)[] { (Inputs.EmberKeys.Name("say") + " · SAY", () => OnOpenScreen?.Invoke("say")), (Inputs.EmberKeys.Name("consul") + " · DM", () => OnConsulDm?.Invoke()) })
            {
                var words = Chip(text, click, 13);
                words.style.height = 34;
                words.style.marginLeft = buttons.childCount > 5 ? 6 : 0;
                buttons.Add(words);
            }
            bottom.Add(buttons);

            canvas.Add(bottom);
            canvas.Add(eventWrap);
        }

        private static Button Chip(string text, Action click, int size)
        {
            var chip = new Button(click) { text = text };
            ResetButton(chip);
            Radius(chip, 7);
            chip.style.paddingLeft = 10; chip.style.paddingRight = 10;
            chip.style.backgroundColor = C(10, 9, 8, 0.72f); Border(chip, Amber, 1);
            chip.style.fontSize = Px(size); chip.style.color = Gold; ApplyFont(chip, Sans);
            chip.style.unityFontStyleAndWeight = FontStyle.Bold; chip.style.letterSpacing = 1f;
            return chip;
        }

        // A centred line on a dark backing. The label's parent is the full-width row that places it.
        private static Label Banner(VisualElement canvas, int size, Color color)
        {
            var row = Row();
            row.pickingMode = PickingMode.Ignore;
            row.style.position = Position.Absolute; row.style.left = 0; row.style.right = 0;
            row.style.justifyContent = Justify.Center;
            var label = Text("", Sans, size, color);
            label.pickingMode = PickingMode.Ignore;
            label.style.maxWidth = 900;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.backgroundColor = Alpha(VoidWarm, 0.78f);
            Radius(label, 8);
            label.style.paddingLeft = 14; label.style.paddingRight = 14;
            label.style.paddingTop = 6; label.style.paddingBottom = 6;
            label.style.display = DisplayStyle.None;
            row.Add(label);
            canvas.Add(row);
            return label;
        }

        // Words as well as sounds, so that a fight can be read with the sound off.
        private void RefreshBlows(in WorldHudData d)
        {
            float now = Time.unscaledTime;
            if (_myBlowSeen != WorldCombatFeedbackFeed.MyBlowStamp)
            {
                _myBlowSeen = WorldCombatFeedbackFeed.MyBlowStamp;
                _myBlowUntil = now + 0.9f;
            }
            if (_foeBlowSeen != WorldCombatFeedbackFeed.FoeBlowStamp)
            {
                _foeBlowSeen = WorldCombatFeedbackFeed.FoeBlowStamp;
                _foeBlowUntil = now + 0.9f;
            }

            var mine = WorldCombatFeedbackFeed.MyBlow;
            SetLine(_myBlow, d.ScreenOpen || now > _myBlowUntil ? null
                : mine == Blow.Hit ? "HIT  " + WorldCombatFeedbackFeed.MyBlowDamage
                : mine == Blow.Miss ? "MISS" : mine == Blow.OutOfReach ? "OUT OF REACH" : mine == Blow.Fizzled ? "IT FIZZLES" : "HIT · THE ARMOUR TAKES IT");
            _myBlow.style.color = mine == Blow.Hit ? Gold : ParchDim;

            var foe = WorldCombatFeedbackFeed.FoeBlow;
            string word = null;
            var color = ParchDim;
            if (now <= _foeBlowUntil)
            {
                word = foe == Blow.Hit ? "YOU ARE HIT  -" + WorldCombatFeedbackFeed.FoeBlowDamage : foe == Blow.Blocked ? "BLOCKED"
                    : foe == Blow.Warded ? "WARDED" : foe == Blow.Miss ? "IT MISSES YOU" : "YOU STEPPED CLEAR";
                color = foe == Blow.Hit ? EmberGlow : foe == Blow.Blocked || foe == Blow.Warded ? Gold : ParchDim;
            }
            else if (WorldCombatFeedbackFeed.WindupId != 0UL) { word = EmberCrpg.Presentation.Ember.Views.BeastAttackPose.Warning(WorldCombatFeedbackFeed.Attack); color = Amber; }
            else if (d.Guarding) word = "GUARD UP";
            SetLine(_foeBlow, d.ScreenOpen ? null : word);
            _foeBlow.style.color = color;
        }

        private static void SetLine(Label label, string text)
        {
            label.text = text ?? string.Empty;
            label.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private Label _compassStrip;
        private UnityEngine.Camera _compassCam;
        private int _compassCamProbe;
        private float _smoothedMs;

        // Development builds only. Measured frame time on the compass strip, exponentially smoothed so it
        // reads steady; >33ms sustained = the stutter is real and this tells us exactly how bad.
        private string FrameMsSuffix()
        {
            float ms = UnityEngine.Time.unscaledDeltaTime * 1000f;
            _smoothedMs = _smoothedMs <= 0f ? ms : (_smoothedMs * 0.95f) + (ms * 0.05f);
            return "      " + _smoothedMs.ToString("0.0") + " ms";
        }
        private static readonly string[] Winds = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        // Five 45° windows centred on the heading, e.g. "W | NW | · N · | NE | E". World convention:
        // +Z = north (WorldSpaceProjection), and Unity yaw 0 faces +Z, so yaw IS the map heading.
        private void RefreshCompass()
        {
            if (_compassStrip == null) return;
            if (_compassCam == null || !_compassCam.isActiveAndEnabled)
            {
                if (--_compassCamProbe > 0) return;
                _compassCamProbe = 30; // the rig camera is not tagged MainCamera; re-probe cheaply
                _compassCam = UnityEngine.Camera.main;
                if (_compassCam == null)
                {
                    var cams = UnityEngine.Camera.allCameras;
                    if (cams != null && cams.Length > 0) _compassCam = cams[0];
                }
                if (_compassCam == null) return;
            }

            float yaw = ((_compassCam.transform.eulerAngles.y % 360f) + 360f) % 360f;
            int centre = (int)Math.Round(yaw / 45f) % 8;
            var sb = new System.Text.StringBuilder(48);
            for (int i = -2; i <= 2; i++)
            {
                int w = (((centre + i) % 8) + 8) % 8;
                if (i != -2) sb.Append("   |   ");
                sb.Append(i == 0 ? "· " + Winds[w] + " ·" : Winds[w]);
            }
            if (Debug.isDebugBuild) sb.Append(FrameMsSuffix());
            _compassStrip.text = sb.ToString();
        }

        public void Refresh(in WorldHudData d)
        {
            RefreshCompass();
            if (!string.IsNullOrEmpty(d.Location)) _location.text = d.Location;
            SetLine(_compassLine, d.CompassLine);
            SetLine(_sideLine, d.SideLine);
            SetLine(_eventLine, d.EventLine);
            _questBlock.style.visibility = string.IsNullOrEmpty(d.CompassLine) && string.IsNullOrEmpty(d.SideLine)
                && string.IsNullOrEmpty(d.EventLine) ? Visibility.Hidden : Visibility.Visible;
            SetLine(_notice, d.Notice);
            SetLine(_prompt, d.ScreenOpen ? null : d.Prompt);
            _crosshair.style.display = d.ScreenOpen ? DisplayStyle.None : DisplayStyle.Flex;
            RefreshBlows(d);
            bool inCombat = !string.IsNullOrEmpty(d.EnemyName);
            _enemyPanel.style.display = inCombat ? DisplayStyle.Flex : DisplayStyle.None;
            if (inCombat)
            {
                _enemyName.text = "⚔ " + d.EnemyName + "  " + d.EnemyHp + "/" + d.EnemyHpMax;
                _enemyBarFill.style.width = Length.Percent(d.EnemyHpMax > 0 ? Mathf.Clamp01(d.EnemyHp / (float)d.EnemyHpMax) * 100f : 0f);
            }
            _gold.text = d.Gold + " gold";
            _level.text = "Level " + d.Level + (string.IsNullOrEmpty(d.ClassName) ? "" : " " + d.ClassName);
            _hp.Set(d.Hp, d.HpMax); _fat.Set(d.Fatigue, d.FatigueMax); _mp.Set(d.Mana, d.ManaMax);
            for (int i = 0; i < _spellSlots.Count; i++)
            {
                var status = d.Spells != null && i < d.Spells.Count ? d.Spells[i] : default;
                var (slot, name, state) = _spellSlots[i];
                name.text = status.Spell == null ? (i + 1).ToString() : (i + 1) + " " + status.Spell.DisplayName;
                name.style.color = status.CanCast ? Parch : ParchDim;
                state.text = SpellText.Slot(status);
                state.style.color = status.WorksFor > 0 ? Amber : status.Spell != null && !status.Affordable ? EmberGlow : PA(0.65f);
                Border(slot, status.WorksFor > 0 ? Amber : PA(0.18f), 1);
            }
        }

        /// <summary>A labelled vital bar (HP/FAT/MP): coloured fill + "LABEL n/m" centred.</summary>
        private sealed class VitalBar
        {
            public readonly VisualElement Root;
            private readonly VisualElement _fill;
            private readonly Label _text;
            private readonly string _label;

            public VitalBar(string label, Color color)
            {
                _label = label;
                Root = new VisualElement();
                Root.style.flexGrow = 1; Root.style.height = 24; Radius(Root, 6);
                Root.style.backgroundColor = C(0, 0, 0, 0.45f);
                _fill = new VisualElement();
                _fill.style.position = Position.Absolute; _fill.style.left = 2; _fill.style.top = 2; _fill.style.bottom = 2;
                _fill.style.backgroundColor = color; Radius(_fill, 6);
                Root.Add(_fill);
                _text = Text(label, Sans, 13, Bone, FontStyle.Bold);
                _text.style.letterSpacing = 0.8f;
                _text.style.position = Position.Absolute; _text.style.left = 0; _text.style.right = 0; _text.style.top = 0; _text.style.bottom = 0;
                _text.style.unityTextAlign = TextAnchor.MiddleCenter;
                Root.Add(_text);
            }

            public void Set(int val, int max)
            {
                float pct = max > 0 ? Mathf.Clamp01((float)val / max) : 0f;
                _fill.style.width = Length.Percent(pct * 100f);
                _text.text = max > 0 ? $"{_label} {val}/{max}" : _label;
            }
        }
    }
}
