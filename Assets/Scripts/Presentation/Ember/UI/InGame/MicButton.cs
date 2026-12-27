using EmberCrpg.Presentation.Ember.Audio;
using EmberCrpg.Presentation.Ember.Inputs;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame
{
    /// <summary>Held down, it listens. Let go, the words stand in the line beside it, to be read, put right and sent, or not.
    /// It is only there for whoever has switched the microphone on.</summary>
    public sealed class MicButton : VisualElement
    {
        /// <summary>The one on the page that is open, or null.</summary>
        public static MicButton Shown { get; private set; }

        private const int Held = int.MaxValue;
        private readonly Label _label;
        private readonly TextField _field;
        private readonly float _height;
        private int _letters; // that the key to speak has written since it went down
        private int _quietUntil = -1; // the last frame in which it writes none

        public MicButton(TextField field, float height)
        {
            name = "MicButton";
            Shown = this;
            _field = field;
            _height = height;
            style.display = VoiceInput.IsOffered ? DisplayStyle.Flex : DisplayStyle.None;
            style.height = height;
            style.minWidth = 128;
            style.marginLeft = 8;
            style.paddingLeft = style.paddingRight = 12;
            style.justifyContent = Justify.Center;
            style.alignItems = Align.Center;
            Radius(this, 8);
            Add(_label = Text(string.Empty, Sans, 11, Gold, FontStyle.Bold));
            _label.pickingMode = PickingMode.Ignore;
            RegisterCallback<PointerDownEvent>(evt =>
            {
                this.CapturePointer(evt.pointerId);
                VoiceInput.Begin(Take);
                Show();
            });
            RegisterCallback<PointerUpEvent>(evt =>
            {
                this.ReleasePointer(evt.pointerId);
                VoiceInput.End();
                Show();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => // the page is gone, and with it what was half said
            {
                if (Shown == this) Shown = null;
                VoiceInput.Cancel();
            });
            field.RegisterCallback<KeyDownEvent>(KeepItsLetterOut, TrickleDown.TrickleDown);
            schedule.Execute(Show).Every(100);
            Show();
        }

        // Tapped, the key to speak writes its letter like any other. Held down it speaks, and Windows goes on typing it.
        private void KeepItsLetterOut(KeyDownEvent evt)
        {
            string key = EmberKeys.Name("speak");
            if (key.Length != 1 || char.ToUpperInvariant(evt.character) != char.ToUpperInvariant(key[0])) return;
            if (Time.frameCount <= _quietUntil) evt.StopImmediatePropagation();
            else _letters++;
        }

        /// <summary>The key to speak is held down. What it wrote before that was plain goes away again.</summary>
        public void HoldKey()
        {
            if (_quietUntil == Held) return;
            _quietUntil = Held;
            int from = _field.cursorIndex - _letters;
            if (_letters > 0 && from >= 0 && _field.cursorIndex <= _field.value.Length)
            {
                _field.value = _field.value.Remove(from, _letters);
                _field.SelectRange(from, from);
            }
            VoiceInput.Begin(Take);
            Show();
        }

        /// <summary>It is up.</summary>
        public void LetGoOfKey()
        {
            _letters = 0;
            if (_quietUntil != Held) return;
            _quietUntil = Time.frameCount + 2; // one of its letters may still be on the way
            VoiceInput.End();
            Show();
        }

        /// <summary>The words come after what is written already.</summary>
        public void Take(string words)
        {
            string before = (_field.value ?? string.Empty).TrimEnd();
            _field.value = before.Length == 0 ? words : before + " " + words;
            _field.schedule.Execute(() => _field.Focus());
        }

        private void Show()
        {
            var state = VoiceInput.State;
            string text = state == EarState.Listening ? $"● LISTENING {VoiceInput.Seconds:0.0} s" : state == EarState.Working ? "UNDERSTANDING…" : $"HOLD TO SPEAK ({EmberKeys.Name("speak")})";
            if (_label.text != text) _label.text = text;
            Border(this, state == EarState.Listening ? Health : GA(0.45f), state == EarState.Listening ? 2 : 1);
            style.backgroundColor = state == EarState.Listening ? Alpha(Health, 0.25f) : Alpha(Panel, 0.55f);
            tooltip = VoiceInput.Problem;
        }
    }
}
