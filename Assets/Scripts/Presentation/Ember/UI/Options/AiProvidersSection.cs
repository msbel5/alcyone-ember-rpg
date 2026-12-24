using System;
using System.Collections;
using EmberCrpg.Infrastructure.AiDm;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmberCrpg.Presentation.Ember.UI.Options
{
    [UnityEngine.Scripting.Preserve]
    public sealed class AiProvidersSection : IOptionsSection
    {
        public string Title => "AI providers";
        public int Order => 25;

        public void Build(Transform mount)
        {
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            var bootstrap = UnityEngine.Object.FindFirstObjectByType<ForgeBootstrap>();
            var session = bootstrap.Online;
            var title = Label(mount, "AI providers", EmberPalette.Gold, 24);
            Place(title.rectTransform, 0, .08f, 0, 1);
            var info = Label(mount,
                "Local uses the models on this computer and costs nothing. OpenRouter is an online service that you pay yourself, with your own key.\n" +
                "Text goes to " + OpenRouterSession.TextModel + ": what you say or ask, your character's name and story, and what the person you talk to or the Dungeon Master knows about it. " +
                "Moods after an event are requests too. You can switch them off under Settings, Dungeon Master moods.\n" +
                "Pictures go to " + OpenRouterSession.PortraitModel + ": a description of a face, of an important thing or of the end of your story, with your character's look.\n" +
                "Your saves, files and folders are never sent. The key stays in memory until you disconnect or quit.",
                EmberPalette.Parchment);
            Place(info.rectTransform, .09f, .40f, 0, 1);

            int[] limits = { 0, 5, 10, 25, 50, 100 };
            var estimate = Label(mount, "", EmberPalette.Gold);
            Place(estimate.rectTransform, .50f, .57f, 0, 1);
            ChannelSelection texts = null, images = null;
            void Estimate() => estimate.text = (texts?.Count ?? 0) + (images?.Count ?? 0) == 0
                ? "Both channels are local. Nothing is sent."
                : $"At most {texts?.Count ?? 0} text requests ({OpenRouterSession.MaxPromptCharacters} characters each, answers up to {OpenRouterSession.MaxAnswerTokens} tokens) " +
                  $"and {images?.Count ?? 0} pictures. OpenRouter lists what each model costs today.";
            texts = Channel(mount, "Text", .41f, 0, .49f, limits, Estimate);
            images = Channel(mount, "Pictures", .41f, .51f, 1, limits, Estimate);

            var help = Label(mount, "Make a key just for this game, with a small credit limit that includes BYOK. The numbers above are the game's own brake: a request counts when it is sent, even if it fails. " +
                "The real bill is on OpenRouter's page and can differ, for example when a request was called off.", EmberPalette.ParchmentDim);
            Place(help.rectTransform, .57f, .67f, 0, 1);
            var key = KeyBox(mount);
            var settings = ActionButton(mount, "Manage keys", .68f, .76f, .72f, 1, out _);
            settings.onClick.AddListener(() => Application.OpenURL("https://openrouter.ai/settings/keys"));

            var status = Label(mount, "", EmberPalette.Gold);
            Place(status.rectTransform, .87f, 1, 0, 1);
            var connect = ActionButton(mount, "", .78f, .86f, 0, 1, out var caption);

            void Refresh()
            {
                session = bootstrap.Online;
                var online = session != null;
                key.interactable = !online;
                texts.Button.interactable = images.Button.interactable = !online;
                caption.text = online ? "Disconnect and return to local" : "I agree to share the selected data and pay for requests";
                status.text = online
                    ? $"{session.Status}   |   Key limit \u0024{session.CreditLimit:0.##}   |   this session: {session.TextsRemaining} texts and {session.PortraitsRemaining} pictures left"
                    : "Local mode. Select a channel, then paste a key for this session.";
                if (!online) return;
                texts.ShowActive(session.TextEnabled);
                images.ShowActive(session.ImagesEnabled);
            }

            connect.onClick.AddListener(async () =>
            {
                if (bootstrap.Online != null)
                {
                    bootstrap.SelectSession(null);
                    texts.Reset();
                    images.Reset();
                    Refresh();
                    return;
                }
                OpenRouterSession candidate;
                try
                {
                    candidate = new OpenRouterSession(key.text.Trim(), true, texts.Count, images.Count);
                }
                catch (ArgumentException e)
                {
                    status.text = e.Message;
                    return;
                }
                key.text = "";
                key.interactable = connect.interactable = texts.Button.interactable = images.Button.interactable = false;
                status.text = "Checking your OpenRouter credit limit...";
                var approved = await candidate.ConnectAsync(bootstrap.destroyCancellationToken);
                if (!connect || !bootstrap || !mount || !mount.gameObject.activeInHierarchy ||
                    !mount.GetComponentInParent<CanvasGroup>().interactable || bootstrap.Online != null)
                {
                    candidate.Dispose();
                    if (connect && bootstrap) { connect.interactable = true; Refresh(); }
                    return;
                }
                connect.interactable = true;
                if (approved) bootstrap.SelectSession(candidate);
                else candidate.Dispose();
                Refresh();
                if (!approved) status.text = candidate.Status;
            });
            Refresh();

            IEnumerator KeepCurrent()
            {
                while (true)
                {
                    yield return new WaitForSecondsRealtime(.5f);
                    if (bootstrap.Online != null) Refresh(); // requests go on while this page is open
                }
            }
            status.StartCoroutine(KeepCurrent());
        }

        private sealed class ChannelSelection
        {
            public Button Button;
            public int Count;
            public Action<bool> ShowActive;
            public Action Reset;
        }

        private static ChannelSelection Channel(Transform parent, string name, float y, float left, float right, int[] limits, Action changed)
        {
            var button = ActionButton(parent, "", y, y + .08f, left, right, out var label);
            var selection = new ChannelSelection { Button = button };
            int index = 0;
            void Choose(int next)
            {
                index = next;
                selection.Count = limits[next];
                label.text = name + (next == 0 ? "   Local" : $"   OpenRouter x {limits[next]}");
                changed();
            }
            selection.ShowActive = remote => label.text = name + (remote ? "   OpenRouter" : "   Local");
            selection.Reset = () => Choose(0);
            button.onClick.AddListener(() => Choose((index + 1) % limits.Length));
            Choose(0);
            return selection;
        }

        private static TMP_InputField KeyBox(Transform mount)
        {
            var rect = Box(mount, "Session key");
            Place(rect, .68f, .76f, 0, .7f);
            var text = Label(rect, "", EmberPalette.Parchment);
            var hint = Label(rect, "OpenRouter API key", EmberPalette.ParchmentDim);
            Place(text.rectTransform, 0, 1, 0, 1);
            Place(hint.rectTransform, 0, 1, 0, 1);
            var field = rect.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = rect.GetComponent<Image>();
            field.textViewport = rect;
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = 256;
            field.contentType = TMP_InputField.ContentType.Password;
            field.asteriskChar = '*';
            field.ForceLabelUpdate();
            return field;
        }

        private static Button ActionButton(Transform parent, string text, float top, float bottom, float left, float right, out TextMeshProUGUI label)
        {
            var rect = Box(parent, "Button");
            Place(rect, top, bottom, left, right);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            label = Label(rect, text, EmberPalette.Parchment, 19);
            label.alignment = TextAlignmentOptions.Center;
            Place(label.rectTransform, 0, 1, 0, 1);
            return button;
        }

        private static RectTransform Box(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = EmberPalette.PanelBrownHi;
            return (RectTransform)go.transform;
        }

        private static TextMeshProUGUI Label(Transform parent, string text, Color color, int size = 18)
        {
            var rect = new GameObject("Label", typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            var sample = parent.GetComponentInParent<OptionsScreen>().GetComponentInChildren<TextMeshProUGUI>();
            if (sample != null && sample.font != null) label.font = sample.font;
            label.text = text;
            label.richText = false;
            label.fontSizeMax = size;
            label.fontSizeMin = 12;
            label.enableAutoSizing = true;
            label.color = color;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            return label;
        }

        private static void Place(RectTransform rect, float top, float bottom, float left, float right)
        {
            rect.anchorMin = new Vector2(left, 1f - bottom);
            rect.anchorMax = new Vector2(right, 1f - top);
            rect.offsetMin = new Vector2(12, 0);
            rect.offsetMax = new Vector2(-12, 0);
        }
    }
}
