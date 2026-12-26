using System;
using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine;
using UnityEngine.UIElements;
using EmberCrpg.Presentation.Ember.UI.InGame;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public sealed class InventoryView
    {
        private readonly VisualElement _overlay;

        private readonly IPlayerPack _source;
        private readonly VisualElement _body;

        public InventoryView(VisualElement stageCanvas, Action onClose, IPlayerPack source)
        {
            _source = source;
            _overlay = IgModal.Build("Inventory", false, onClose, out _body);
            _body.style.flexDirection = FlexDirection.Row;
            _body.style.backgroundColor = VoidWarm;
            Refresh();
            stageCanvas.Add(_overlay);
        }

        public void Close() { _overlay?.RemoveFromHierarchy(); }

        private void Refresh(ulong selectedId = 0, string feedback = null)
        {
            _body.Clear();
            var pack = _source?.ReadPack();
            if (pack == null)
            {
                _body.Add(EmptyState("Pack unavailable", "Your belongings could not be read.", ""));
                return;
            }
            var selected = Array.Find(pack.Items, item => item.Id == selectedId);
            if (selected == null && pack.Items.Length > 0) selected = pack.Items[0];
            _body.Add(BuildEquipmentPane(pack));
            _body.Add(BuildInventoryGrid(pack.Items, selected));
            _body.Add(BuildDetailPane(selected, feedback));
        }

        private VisualElement BuildEquipmentPane(PackSnapshot pack)
        {
            var pane = new VisualElement();
            pane.style.width = 218;
            pane.style.borderRightWidth = 1;
            pane.style.borderRightColor = PA(0.10f);
            pane.style.paddingTop = pane.style.paddingBottom = 20;
            pane.style.paddingLeft = pane.style.paddingRight = 18;
            pane.style.flexShrink = 0;

            var title = Text("MAIN HAND", Sans, 10, Gold, FontStyle.Bold);
            title.style.letterSpacing = 1.8f;
            title.style.marginBottom = 12;
            pane.Add(title);
            var weapon = Array.Find(pack.Items, item => item.Equipped && item.Flame == null);
            if (weapon == null)
                pane.Add(Text("Bare hands", Serif, 16, ParchDim));
            else
            {
                pane.Add(BuildSecondaryButton(weapon.Name, false, () => Refresh(weapon.Id)));
                pane.Add(BuildKeyValue("Accuracy", $"+{weapon.Accuracy}"));
                pane.Add(BuildKeyValue("Damage", $"+{weapon.Damage}"));
            }
            var lantern = Array.Find(pack.Items, item => item.Equipped && item.Flame != null);
            if (lantern != null)
            {
                var left = Text("LEFT HAND", Sans, 10, Gold, FontStyle.Bold);
                left.style.letterSpacing = 1.8f;
                left.style.marginTop = 18;
                left.style.marginBottom = 12;
                pane.Add(left);
                pane.Add(BuildSecondaryButton(lantern.Name, false, () => Refresh(lantern.Id)));
                pane.Add(BuildKeyValue("Flame", lantern.Flame == "Put it out" ? "burning" : "out"));
            }
            var footer = new VisualElement();
            footer.style.marginTop = StyleKeyword.Auto;
            footer.Add(BuildKeyValue("Pack slots", $"{pack.Items.Length} / {pack.Capacity}"));
            footer.Add(BuildKeyValue("Gold", $"{pack.Gold} gp"));
            pane.Add(footer);
            return pane;
        }

        private VisualElement BuildInventoryGrid(PackItem[] items, PackItem selected)
        {
            var pane = new ScrollView();
            pane.style.flexGrow = 1;
            pane.style.paddingTop = 16;
            pane.style.paddingBottom = 16;
            pane.style.paddingLeft = 20;
            pane.style.paddingRight = 20;

            var wrap = new VisualElement();
            wrap.style.flexDirection = FlexDirection.Row;
            wrap.style.flexWrap = Wrap.Wrap;
            pane.Add(wrap);

            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                bool isSelected = item.Id == selected.Id;
                var card = new VisualElement { name = "PackCard" };
                card.style.width = Length.Percent(23.5f);
                card.style.marginRight = Length.Percent((i % 4) == 3 ? 0f : 2f);
                card.style.marginBottom = 8;
                card.style.height = 78;
                card.style.backgroundColor = isSelected ? GA(0.13f) : Dark(0.65f);
                Border(card, isSelected ? Gold : Alpha(ItemTypeColor(item.Type), 0.27f), isSelected ? 2 : 1);
                Radius(card, 10);
                card.style.alignItems = Align.Center;
                card.style.justifyContent = Justify.Center;
                card.style.position = Position.Relative;
                card.style.paddingTop = 4;
                card.style.paddingBottom = 4;
                card.style.paddingLeft = 4;
                card.style.paddingRight = 4;

                var bar = new VisualElement();
                bar.style.position = Position.Absolute;
                bar.style.top = 0;
                bar.style.left = 10;
                bar.style.right = 10;
                bar.style.height = 2;
                bar.style.backgroundColor = Alpha(ItemTypeColor(item.Type), 0.6f);
                Radius(bar, 1);
                card.Add(bar);

                var type = Text(ShortType(item.Type).ToUpperInvariant(), Sans, 9, ItemTypeColor(item.Type));
                type.style.letterSpacing = 0.6f;
                card.Add(type);

                var name = Text(item.Name, Sans, 10, ParchDim);
                name.style.unityTextAlign = TextAnchor.MiddleCenter;
                name.style.whiteSpace = WhiteSpace.Normal;
                name.style.maxHeight = 26;
                card.Add(name);

                if (item.Quantity > 1)
                {
                    var qty = Text("×" + item.Quantity, Sans, 10, Amber, FontStyle.Bold);
                    card.Add(qty);
                }

                if (item.Equipped)
                {
                    var eq = Text("EQP", Sans, 8, Gold);
                    eq.style.letterSpacing = 0.5f;
                    card.Add(eq);
                }

                card.RegisterCallback<ClickEvent>(_ => Refresh(item.Id));
                wrap.Add(card);
            }

            return pane;
        }

        private VisualElement BuildDetailPane(PackItem item, string feedback)
        {
            var pane = new VisualElement();
            pane.style.width = 256;
            pane.style.borderLeftWidth = 1;
            pane.style.borderLeftColor = PA(0.10f);
            pane.style.paddingTop = 18;
            pane.style.paddingBottom = 18;
            pane.style.paddingLeft = 16;
            pane.style.paddingRight = 16;
            pane.style.flexShrink = 0;

            if (!string.IsNullOrEmpty(feedback))
            {
                var status = Text(feedback, Sans, 12, Gold);
                status.style.whiteSpace = WhiteSpace.Normal;
                status.style.marginBottom = 12;
                pane.Add(status);
            }
            if (item == null)
            {
                pane.Add(Text("Your pack is empty.", Serif, 16, ParchDim));
                return pane;
            }
            if (item.Picture != null)
                pane.Add(new PaintedPicture(item.Picture,
                    () => Sprites.NpcPortraitGallery.SketchOf(item.Equipment ? "item_sword" : "item_key"), 160, 160)
                    { style = { marginBottom = 12, alignSelf = Align.Center } });
            var title = Text(item.Name, Serif, 16, Parch);
            title.style.marginBottom = 6;
            pane.Add(title);

            var kind = Text(item.Type.ToUpperInvariant(), Sans, 11, ItemTypeColor(item.Type));
            kind.style.letterSpacing = 0.8f;
            kind.style.marginBottom = 14;
            pane.Add(kind);

            if (item.Weight > 0) pane.Add(BuildDividerValue("Weight", item.Weight.ToString("0.0") + " kg"));
            if (item.Value > 0) pane.Add(BuildDividerValue("Value", item.Value + " gp"));
            pane.Add(BuildDividerValue("Quantity", item.Quantity.ToString()));
            if (item.Equipment && item.Flame == null)
            {
                pane.Add(BuildDividerValue("Accuracy", $"+{item.Accuracy}"));
                pane.Add(BuildDividerValue("Damage", $"+{item.Damage}"));
            }

            string description = item.UseEffect ?? item.Description;
            if (!string.IsNullOrEmpty(description))
            {
                var details = Text(description, Sans, 13, ParchDim);
                details.style.marginTop = 14;
                details.style.whiteSpace = WhiteSpace.Normal;
                pane.Add(details);
            }
            if (item.Equipment || !string.IsNullOrEmpty(item.UseEffect))
            {
                var label = item.Flame != null ? (item.Equipped ? "Put it away" : "Take it in hand") : item.Equipment ? (item.Equipped ? "Unequip" : "Equip") : "Use";
                var button = BuildSecondaryButton(label, true, () => Refresh(item.Id, _source.ApplyPackAction(item)));
                button.style.marginTop = 16;
                pane.Add(button);
            }
            if (item.Flame != null)
            {
                var flame = BuildSecondaryButton(item.Flame, true, () => Refresh(item.Id, _source.SwitchLantern()));
                flame.style.marginTop = 8;
                pane.Add(flame);
            }
            if (item.NotYours) pane.Add(Text("It belongs to somebody else.", Sans, 13, Orange));
            if (!item.Equipped || item.Flame != null)
                foreach (int many in item.Quantity > 1 ? new[] { 1, item.Quantity } : new[] { 1 })
                {
                    var down = BuildSecondaryButton(many > 1 ? "Put all down" : item.Quantity > 1 ? "Put one down" : "Put down", true, () => Refresh(item.Id, _source.PutDown(item, many)));
                    down.style.marginTop = 8;
                    pane.Add(down);
                }
            return pane;
        }

        private static VisualElement BuildKeyValue(string key, string value)
        {
            var row = Row();
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.paddingTop = 4;
            row.style.paddingBottom = 4;
            var k = Text(key, Sans, 12, PA(0.38f));
            var v = Text(value, Sans, 12, Parch, FontStyle.Bold);
            row.Add(k);
            row.Add(v);
            return row;
        }

        private static VisualElement BuildDividerValue(string key, string value)
        {
            var row = BuildKeyValue(key, value);
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = PA(0.07f);
            row.style.paddingTop = 5;
            row.style.paddingBottom = 5;
            return row;
        }

        private static Button BuildSecondaryButton(string text, bool active, Action onClick)
        {
            var button = new Button(() => onClick?.Invoke()) { text = text.ToUpperInvariant() };
            ResetButton(button);
            button.style.height = 36;
            button.style.fontSize = Px(12);
            button.style.letterSpacing = 0.8f;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            ApplyFont(button, Sans);
            button.style.color = active ? Ink : PA(0.55f);
            button.style.backgroundColor = active ? Gold : Alpha(Panel, 0.62f);
            Border(button, active ? Amber : PA(0.18f), 1);
            Radius(button, 7);
            return button;
        }

        private static Color ItemTypeColor(string type)
        {
            switch (type)
            {
                case "Weapon": return Health;
                case "Armor": return Success;
                case "Potion": return Mana;
                case "Scroll": return Violet;
                case "Tool": return Amber;
                case "Food": return Orange;
                case "Currency": return Gold;
                default: return Parch;
            }
        }

        private static string ShortType(string type) => string.IsNullOrEmpty(type) ? string.Empty : type.Substring(0, Mathf.Min(4, type.Length));
    }
}
