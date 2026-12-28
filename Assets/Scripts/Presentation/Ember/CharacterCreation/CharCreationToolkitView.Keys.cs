using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace EmberCrpg.Presentation.Ember.CharacterCreation
{
    public sealed partial class CharCreationToolkitView
    {
        // UI Toolkit may queue a synthetic submit after the focused control has been removed.
        // Pointer and keyboard share one delegate, with no second submit to land on a new page.
        private sealed class StepButton : Button
        {
            public readonly System.Action Choose;
            public StepButton(System.Action choose) : base(choose) => Choose = choose;
        }

        private bool _heldEnter, _heldEscape;
        private int _submitted = -1;
        private Button _keyboardButton;
        private StyleColor _oldTint;

        private void FitOnResize(GeometryChangedEvent evt) => FitStage();

        private void ReleaseKey(KeyUpEvent key)
        {
            if (key.keyCode is KeyCode.Return or KeyCode.KeypadEnter) _heldEnter = false;
            if (key.keyCode == KeyCode.Escape) _heldEscape = false;
        }

        private void FilterSubmit(NavigationSubmitEvent evt)
        {
            // The input system may also deliver a submit event for the same physical key.
            if (_heldEnter || _submitted == Time.frameCount) evt.StopImmediatePropagation();
        }

        private void ReadKey(KeyDownEvent e)
        {
            if (_root.panel == null || e.ctrlKey || e.altKey || e.commandKey) return;
            var code = e.keyCode;
            var current = _root.focusController?.focusedElement as VisualElement;
            if (current != null && current != _root && !_container.Contains(current)) return;
            bool editing = current is TextField || current?.GetFirstAncestorOfType<TextField>() != null;
            if (editing && (code is KeyCode.LeftArrow or KeyCode.RightArrow or KeyCode.UpArrow or KeyCode.DownArrow ||
                UnityEngine.InputSystem.Keyboard.current?.imeSelected.isPressed == true)) return;
            if (code == KeyCode.Escape)
            {
                e.StopImmediatePropagation();
                if (_heldEscape) return;
                _heldEscape = true;
                OnBack?.Invoke();
                return;
            }
            if (code is KeyCode.Return or KeyCode.KeypadEnter)
            {
                e.StopImmediatePropagation();
                if (_heldEnter || _submitted == Time.frameCount) return;
                _heldEnter = true;
                _submitted = Time.frameCount;
                var target = current as StepButton ?? current?.GetFirstAncestorOfType<StepButton>();
                if (target != null)
                {
                    if (Usable(target)) target.Choose();
                }
                else if (_footer.style.display.value != DisplayStyle.None && _nextBtn.enabledInHierarchy)
                    _primaryAction?.Invoke();
                else if (_footer.style.display.value == DisplayStyle.None || _stepTitle.text == "Trials of Character")
                    _body.Query<StepButton>().Where(Usable).First()?.Choose();
                return;
            }
            bool previous = code is KeyCode.LeftArrow or KeyCode.UpArrow || code == KeyCode.Tab && e.shiftKey;
            if (!previous && code is not (KeyCode.RightArrow or KeyCode.DownArrow or KeyCode.Tab)) return;
            e.StopImmediatePropagation();
            var items = new List<VisualElement>();
            _container.Query<VisualElement>().ForEach(element =>
            {
                if (element is Button or TextField && Usable(element)) items.Add(element);
            });
            if (items.Count == 0) return;
            int at = items.FindIndex(item => item == current || current != null && item.Contains(current));
            int next = at < 0 ? (previous ? items.Count - 1 : 0) : (at + (previous ? -1 : 1) + items.Count) % items.Count;
            var focus = items[next];
            if (_keyboardButton != null) _keyboardButton.style.backgroundColor = _oldTint;
            _keyboardButton = focus as Button;
            if (_keyboardButton != null)
            {
                _oldTint = _keyboardButton.style.backgroundColor;
                _keyboardButton.style.backgroundColor = new Color(.49f, .34f, .08f);
            }
            focus.Focus();
            focus.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(focus);
        }

        private static bool Usable(VisualElement item) => item.enabledInHierarchy &&
            item.resolvedStyle.visibility == Visibility.Visible && item.worldBound.width > 0 && item.worldBound.height > 0;
    }
}
