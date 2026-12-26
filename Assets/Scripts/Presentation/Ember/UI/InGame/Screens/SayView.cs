using System;
using EmberCrpg.Presentation.Ember.Audio;
using EmberCrpg.Simulation.Living;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    /// <summary>One line at the foot of the screen for what the player says aloud in the world, and how loud. The people about
    /// hear it. What is meant for the Dungeon Master alone is said at the table.</summary>
    public sealed class SayView
    {
        private static Loudness _loud = Loudness.Speak; // as it was chosen last

        private readonly TextField _field = new TextField { name = "SayField", maxLength = 240 };
        private readonly MicButton _mic;
        private readonly Label _note;

        public SayView(VisualElement stage, Action onClose, Action<string, Loudness> onSay)
        {
            var box = new VisualElement { name = "SayBox" };
            box.style.position = Position.Absolute;
            box.style.left = Length.Percent(18);
            box.style.right = Length.Percent(18);
            box.style.bottom = 96;
            box.style.paddingTop = box.style.paddingBottom = 12;
            box.style.paddingLeft = box.style.paddingRight = 16;
            box.style.backgroundColor = C(10, 8, 5, 0.94f);
            Border(box, GA(0.35f), 1);
            Radius(box, 12);

            var head = Row();
            head.style.alignItems = Align.Center;
            head.style.marginBottom = 8;
            head.Add(Text("SAY ALOUD", Sans, 12, Amber, FontStyle.Bold));
            var buttons = new Button[3];
            void Paint()
            {
                for (int i = 0; i < 3; i++)
                {
                    buttons[i].style.backgroundColor = (int)_loud == i ? Gold : Alpha(Panel, 0.5f);
                    buttons[i].style.color = (int)_loud == i ? Ink : ParchDim;
                }
            }
            for (int i = 0; i < 3; i++)
            {
                var loud = (Loudness)i;
                var choice = buttons[i] = new Button(() => { _loud = loud; Paint(); _field.Focus(); }) { text = i == 0 ? "WHISPER" : i == 1 ? "SPEAK" : "CALL OUT" };
                ResetButton(choice);
                choice.style.marginLeft = i == 0 ? 16 : 6;
                choice.style.paddingLeft = choice.style.paddingRight = 12;
                choice.style.height = 26;
                choice.style.fontSize = Px(11);
                Radius(choice, 6);
                ApplyFont(choice, Sans);
                head.Add(choice);
            }
            Paint();
            _note = Text("Whoever is near hears it.", Serif, 12, GA(0.65f), FontStyle.Italic);
            _note.style.marginLeft = 14;
            _note.style.flexShrink = 1;
            _note.style.whiteSpace = WhiteSpace.Normal;
            head.Add(_note);
            box.Add(head);

            var row = Row();
            row.style.alignItems = Align.Center;
            KeepInside(_field);
            _field.style.flexGrow = 1;
            _field.style.height = 40;
            ApplyFont(_field, Serif);
            if (_field.Q("unity-text-input") is { } input)
            {
                input.style.backgroundColor = Alpha(InputBg, 0.9f);
                input.style.color = Bone;
                input.style.fontSize = Px(15);
            }
            void Send()
            {
                string words = (_field.value ?? string.Empty).Trim();
                if (words.Length == 0) { _field.Focus(); return; }
                onSay(words, _loud);
            }
            _field.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter && evt.character != '\n' && evt.character != '\r') return;
                evt.StopPropagation();
                Send();
            }, TrickleDown.TrickleDown);
            row.Add(_field);
            row.Add(_mic = new MicButton(_field, 40f));
            Button Plain(string text, Action click, Color back, Color ink)
            {
                var button = new Button(click) { text = text };
                ResetButton(button);
                button.style.height = 40;
                button.style.marginLeft = 8;
                button.style.paddingLeft = button.style.paddingRight = 18;
                button.style.backgroundColor = back;
                button.style.color = ink;
                button.style.fontSize = Px(12);
                button.style.unityFontStyleAndWeight = FontStyle.Bold;
                Radius(button, 8);
                ApplyFont(button, Sans);
                return button;
            }
            row.Add(Plain("SAY IT", Send, Gold, Ink));
            row.Add(Plain("✕", () => onClose?.Invoke(), Alpha(Panel, 0.5f), ParchDim));
            box.Add(row);
            stage.Add(box);
            box.schedule.Execute(() =>
            {
                string note = VoiceInput.Problem ?? "Whoever is near hears it.";
                if (_note.text != note) _note.text = note;
            }).Every(150);
        }

        public void Focus() => _field.schedule.Execute(() => _field.Focus());

        /// <summary>The key to speak is held down in the world: the line opens listening.</summary>
        public bool Listen() => VoiceInput.Begin(_mic.Take);
    }
}
