using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmberCrpg.Presentation.Ember.UI.Options
{
    /// <summary>Labels, buttons and sliders the option tabs share. Positions are measured from the tab's top left.</summary>
    internal static class OptionsWidgets
    {
        public static TextMeshProUGUI Label(Transform parent, string text, Vector2 pos, float width, Color color, float size = 18f)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var label = go.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            Place(go.GetComponent<RectTransform>(), pos, new Vector2(width, 32f));
            return label;
        }

        /// <summary>Returns the caption, so a toggle can rewrite it.</summary>
        public static TextMeshProUGUI Button(Transform parent, string text, Vector2 pos, float width, Action onClick)
        {
            var go = new GameObject(text + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = EmberPalette.PanelBrownHi;
            Place(go.GetComponent<RectTransform>(), pos, new Vector2(width, 32f));
            var label = Label(go.transform, text, Vector2.zero, width, EmberPalette.Parchment, 16f);
            label.alignment = TextAlignmentOptions.Center;
            StretchFull(label.rectTransform);
            go.GetComponent<Button>().onClick.AddListener(() => onClick());
            return label;
        }

        public static void Toggle(Transform parent, string title, float y, bool value, Action<bool> onChanged)
        {
            Label(parent, title, new Vector2(24f, y), 300f, EmberPalette.Parchment);
            TextMeshProUGUI caption = null;
            caption = Button(parent, value ? "ON" : "OFF", new Vector2(340f, y), 120f, () =>
            {
                value = !value;
                caption.text = value ? "ON" : "OFF";
                onChanged(value);
            });
        }

        public static void Slider(Transform parent, string title, float y, float min, float max, float value,
            string format, Action<float> onChanged)
        {
            Label(parent, title, new Vector2(24f, y), 300f, EmberPalette.Parchment);
            var valueLabel = Label(parent, value.ToString(format), new Vector2(720f, y), 120f, EmberPalette.Gold);

            var sliderGo = new GameObject(title + "Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            Place(sliderGo.GetComponent<RectTransform>(), new Vector2(340f, y - 5f), new Vector2(360f, 22f));

            var background = Fill("Background", sliderGo.transform, EmberPalette.PanelBrownHi);
            StretchFull(background);
            var fill = Fill("Fill", sliderGo.transform, new Color(1f, 0.62f, 0.25f, 0.9f));
            StretchFull(fill);
            var handle = Fill("Handle", sliderGo.transform, EmberPalette.Parchment);
            handle.sizeDelta = new Vector2(14f, 4f);

            var slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.onValueChanged.AddListener(v =>
            {
                valueLabel.text = v.ToString(format);
                onChanged(v);
            });
        }

        private static RectTransform Fill(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go.GetComponent<RectTransform>();
        }

        private static void Place(RectTransform rect, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
