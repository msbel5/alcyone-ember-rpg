using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using EmberCrpg.Presentation.Ember.UI.InGame;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public sealed class DeathView
    {
        private readonly VisualElement _overlay;
        private readonly Label _message;

        /// <param name="terms">What waking up costs. The player reads it before choosing.</param>
        public DeathView(VisualElement stageCanvas, string terms = null, Action onAwaken = null,
            Action onLoadLastSave = null, Action onMainMenu = null)
        {
            _overlay = new VisualElement();
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0;
            _overlay.style.right = 0;
            _overlay.style.top = 0;
            _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = C(2, 1, 1, 0.97f);
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.Center;
            _overlay.pickingMode = PickingMode.Position;

            var wrap = new VisualElement();
            wrap.style.maxWidth = 900;
            wrap.style.paddingLeft = 40;
            wrap.style.paddingRight = 40;
            wrap.style.alignItems = Align.Center;
            _overlay.Add(wrap);

            var top = Text("YOU HAVE FALLEN.", Serif, 20, Health, FontStyle.Bold);
            top.style.letterSpacing = 8f;
            top.style.unityTextAlign = TextAnchor.MiddleCenter;
            top.style.marginBottom = 28;
            wrap.Add(top);

            var p1 = Text(IgMockData.Player.Name + " lies still.", Serif, 24, PA(0.80f), FontStyle.Italic);
            p1.style.whiteSpace = WhiteSpace.Normal;
            p1.style.unityTextAlign = TextAnchor.MiddleCenter;
            wrap.Add(p1);

            var p2 = Text(terms, Serif, 18, Parch);
            p2.style.whiteSpace = WhiteSpace.Normal;
            p2.style.unityTextAlign = TextAnchor.MiddleCenter;
            p2.style.marginTop = 14;
            p2.style.marginBottom = 34;
            wrap.Add(p2);

            var actions = Row();

            // F15 ölüm+respawn: the PRIMARY path, no save needed. The adapter takes the price in the terms line.
            if (onAwaken != null)
            {
                var awaken = new Button(() => onAwaken.Invoke()) { text = "AWAKEN AT THE LAST SETTLEMENT" };
                ResetButton(awaken);
                awaken.style.height = 46;
                awaken.style.paddingLeft = 32;
                awaken.style.paddingRight = 32;
                awaken.style.backgroundColor = Health;
                awaken.style.color = Ink;
                awaken.style.fontSize = Px(13);
                awaken.style.letterSpacing = 1.2f;
                awaken.style.unityFontStyleAndWeight = FontStyle.Bold;
                ApplyFont(awaken, Sans);
                Radius(awaken, 10);
                awaken.style.marginRight = 14;
                actions.Add(awaken);
            }

            var load = new Button(() => onLoadLastSave?.Invoke()) { text = "LOAD LAST SAVE" };
            ResetButton(load);
            load.style.height = 46;
            load.style.paddingLeft = 32;
            load.style.paddingRight = 32;
            load.style.backgroundColor = Gold;
            load.style.color = Ink;
            load.style.fontSize = Px(13);
            load.style.letterSpacing = 1.2f;
            load.style.unityFontStyleAndWeight = FontStyle.Bold;
            ApplyFont(load, Sans);
            Radius(load, 10);
            load.style.marginRight = 14;
            actions.Add(load);

            var menu = new Button(() => onMainMenu?.Invoke()) { text = "MAIN MENU" };
            ResetButton(menu);
            menu.style.height = 46;
            menu.style.paddingLeft = 32;
            menu.style.paddingRight = 32;
            menu.style.backgroundColor = Alpha(InputBg, 0.70f);
            menu.style.color = PA(0.80f);
            menu.style.fontSize = Px(13);
            menu.style.letterSpacing = 1f;
            ApplyFont(menu, Sans);
            Border(menu, PA(0.18f), 1);
            Radius(menu, 10);
            actions.Add(menu);
            wrap.Add(actions);

            _message = Text(string.Empty, Sans, 15, Amber);
            _message.style.whiteSpace = WhiteSpace.Normal;
            _message.style.marginTop = 20;
            wrap.Add(_message);

            stageCanvas.Add(_overlay);
        }

        /// <summary>Says why the last choice did not work. The screen stays open.</summary>
        public void ShowMessage(string text) => _message.text = text;

        public void Close() { _overlay?.RemoveFromHierarchy(); }
    }
}
