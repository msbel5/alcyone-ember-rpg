using System;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Simulation.Inventory;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public sealed class LootView
    {
        private readonly VisualElement _overlay;

        public LootView(VisualElement stageCanvas, Action onClose, RuntimeChestView chest)
        {
            _overlay = new VisualElement();
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0;
            _overlay.style.right = 0;
            _overlay.style.top = 0;
            _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = C(4, 3, 2, 0.58f);
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.FlexEnd;
            _overlay.style.paddingBottom = Length.Percent(5);
            _overlay.pickingMode = PickingMode.Position;

            var sheet = new VisualElement();
            sheet.style.width = Length.Percent(70);
            sheet.style.maxWidth = 900;
            sheet.style.backgroundColor = Alpha(VoidWarm, 0.95f);
            Border(sheet, PA(0.22f), 1);
            Radius(sheet, 18);
            sheet.style.paddingTop = 22;
            sheet.style.paddingBottom = 22;
            sheet.style.paddingLeft = 26;
            sheet.style.paddingRight = 26;
            _overlay.Add(sheet);

            var top = Row();
            top.style.alignItems = Align.Center;
            top.style.paddingBottom = 12;
            top.style.marginBottom = 18;
            top.style.borderBottomWidth = 1;
            top.style.borderBottomColor = PA(0.10f);
            top.Add(Text("Loot", Serif, 16, Parch));
            var close = new Button(() => { Close(); onClose?.Invoke(); }) { text = "✕" };
            ResetButton(close);
            close.style.marginLeft = StyleKeyword.Auto;
            close.style.fontSize = Px(16);
            close.style.color = PA(0.35f);
            ApplyFont(close, Sans);
            top.Add(close);
            sheet.Add(top);

            var rows = new VisualElement();
            sheet.Add(rows);
            var said = Text("", Sans, 14, Gold);
            said.style.whiteSpace = WhiteSpace.Normal;
            said.style.marginTop = 12;
            sheet.Add(said);
            var take = new Button { text = "TAKE ALL" };
            ResetButton(take);
            take.style.marginTop = 16;
            take.style.height = 38;
            take.style.color = Ink;
            take.style.backgroundColor = Gold;
            Radius(take, 6);
            sheet.Add(take);

            // What is still in there, also after a take that left something behind.
            void Show()
            {
                rows.Clear();
                var items = chest != null ? chest.Contents() : default;
                if (items.Inscription) rows.Add(Text("A strip of copper with writing on it", Sans, 15, Parch));
                if (items.Sword)
                {
                    var sword = WorldItemCatalog.CreateWornIronSword(default);
                    rows.Add(Text($"{sword.DisplayName}    +{sword.AccuracyBonus} accuracy    +{sword.DamageBonus} damage", Sans, 15, Parch));
                }
                bool empty = !items.Sword && !items.Inscription;
                if (empty) rows.Add(Text(chest == null ? "Approach a chest to search it." : "The chest is empty.", Sans, 14, ParchDim));
                take.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
            }

            take.clicked += () =>
            {
                said.text = chest.TakeAll();
                Show();
            };
            Show();

            stageCanvas.Add(_overlay);
        }

        public void Close() { _overlay?.RemoveFromHierarchy(); }
    }
}
