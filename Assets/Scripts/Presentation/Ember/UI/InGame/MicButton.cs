using EmberCrpg.Presentation.Ember.Audio;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame
{
    /// <summary>Held down, it listens. Let go, the words stand in the line beside it, to be read, put right and sent, or not.
    /// It is only there for whoever has switched the microphone on.</summary>
    public sealed class MicButton : VisualElement
    {
        private readonly Label _label;
        private readonly TextField _field;
        private readonly float _height;

        public MicButton(TextField field, float height)
        {
            name = "MicButton";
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
            RegisterCallback<DetachFromPanelEvent>(_ => VoiceInput.Cancel()); // the page is gone, and with it what was half said
            schedule.Execute(Show).Every(100);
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
            string text = state == EarState.Listening ? $"● LISTENING {VoiceInput.Seconds:0.0} s" : state == EarState.Working ? "UNDERSTANDING…" : "HOLD TO SPEAK";
            if (_label.text != text) _label.text = text;
            Border(this, state == EarState.Listening ? Health : GA(0.45f), state == EarState.Listening ? 2 : 1);
            style.backgroundColor = state == EarState.Listening ? Alpha(Health, 0.25f) : Alpha(Panel, 0.55f);
            tooltip = VoiceInput.Problem;
        }
    }
}
