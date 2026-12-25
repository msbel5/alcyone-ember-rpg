using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using EmberCrpg.Presentation.Ember.UI;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public sealed class TradeView
    {
        private readonly VisualElement _overlay;
        private readonly VisualElement _content;
        private readonly Action<TradeActionRequest> _onTrade;
        private readonly Dictionary<string, int> _amounts = new Dictionary<string, int>();

        private static ulong s_lookedAt;
        private readonly ulong _first;

        /// <summary>The next page begins with this one, because the player was looking at it on the shelf.</summary>
        public static void Look(EmberCrpg.Domain.Core.ItemId item) => s_lookedAt = item.Value;

        public TradeView(VisualElement stageCanvas, Action onClose, Action<TradeActionRequest> onTrade)
        {
            _onTrade = onTrade;
            (_first, s_lookedAt) = (s_lookedAt, 0UL);
            _overlay = IgModal.Build("Trade", false, () => { Close(); onClose?.Invoke(); }, out _content);
            stageCanvas.Add(_overlay);
            Refresh();
        }

        public void Close() { _overlay?.RemoveFromHierarchy(); }

        public void Refresh()
        {
            var places = new List<Vector2>();
            _content.Query<ScrollView>().ForEach(list => places.Add(list.scrollOffset));
            _content.Clear();
            _content.style.flexDirection = FlexDirection.Column;
            var data = IgTradeData.Current ?? IgTradeData.Default;
            _data = data;

            var body = Row();
            body.style.flexGrow = 1;
            body.style.minHeight = 0;
            body.Add(BuildPane(string.IsNullOrEmpty(data.SettlementName) ? data.MerchantName : data.MerchantName + " · " + data.SettlementName,
                "Purse " + data.MerchantGold + " gp" + Room("shelf", data.ShelfUsed, data.ShelfRoom), data.MerchantOffers, first: true));
            body.Add(BuildPane("Your pack", "Purse " + data.PlayerGold + " gp" + Room("pack", data.PackUsed, data.PackRoom), data.PlayerOffers, first: false));
            _content.Add(body);

            var status = Text(data.StatusLine ?? string.Empty, Sans, 14, data.Done ? Success : Parch);
            status.style.whiteSpace = WhiteSpace.Normal;
            status.style.flexShrink = 0;
            status.style.marginTop = 12;
            status.style.marginBottom = 12;
            status.style.marginLeft = 22;
            _content.Add(status);
            int pane = 0;
            _content.Query<ScrollView>().ForEach(list =>
            {
                if (pane >= places.Count) return;
                var place = places[pane++];
                list.contentContainer.RegisterCallbackOnce<GeometryChangedEvent>(_ => list.scrollOffset = place);
            });
        }

        private TradeScreenData _data;

        private static string Room(string what, int used, int room) => room <= 0 ? string.Empty : " · " + what + " " + used + " of " + room + " places";

        private VisualElement BuildPane(string title, string subtitle, TradeOfferData[] offers, bool first)
        {
            var pane = new VisualElement();
            pane.style.flexGrow = 1;
            pane.style.flexBasis = 0; // two equal halves, whatever they hold
            pane.style.minWidth = 0;
            pane.style.paddingTop = 18;
            pane.style.paddingBottom = 18;
            pane.style.paddingLeft = 18;
            pane.style.paddingRight = 18;
            pane.style.borderRightWidth = first ? 1 : 0;
            pane.style.borderRightColor = PA(0.10f);

            pane.Add(Text(title, Sans, 15, Gold, FontStyle.Bold));
            var note = Text(subtitle, Sans, 13, Parch);
            note.style.marginTop = 4;
            note.style.marginBottom = 12;
            pane.Add(note);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;
            StyleScroll(scroll);
            pane.Add(scroll);

            if (offers == null || offers.Length == 0)
            {
                scroll.Add(EmptyState(title, first ? "There is nothing for sale today." : "You carry nothing."));
                return pane;
            }

            foreach (bool looked in new[] { true, false })
                foreach (var offer in offers)
                    if ((first && _first != 0UL && offer.ItemId == _first) == looked) scroll.Add(BuildOffer(offer));
            return pane;
        }

        private VisualElement BuildOffer(TradeOfferData offer)
        {
            var card = new VisualElement();
            card.style.marginBottom = 10;
            card.style.paddingLeft = 14;
            card.style.paddingRight = 14;
            card.style.paddingTop = 12;
            card.style.paddingBottom = 12;
            card.style.backgroundColor = Dark(0.62f);
            Border(card, offer.ActionKind == TradeActionKind.Buy ? Alpha(Amber, 0.30f) : Alpha(Success, 0.30f), 1);
            Radius(card, 10);

            var top = Row();
            top.style.alignItems = Align.Center;
            top.Add(Text(offer.Name, Sans, 14, Parch, FontStyle.Bold));
            var price = Text(offer.UnitPrice > 0 ? offer.UnitPrice + " gp each" : "no price", Sans, 13, Amber, FontStyle.Bold);
            price.style.marginLeft = StyleKeyword.Auto;
            top.Add(price);
            card.Add(top);

            var meta = Text(offer.Category + " · " + offer.Quantity + (offer.ActionKind == TradeActionKind.Buy ? " in stock" : " carried")
                + (offer.Equipped ? " · worn" : string.Empty), Sans, 12, ParchDim);
            meta.style.marginTop = 4;
            card.Add(meta);

            bool buys = offer.ActionKind == TradeActionKind.Buy;
            string key = offer.ActionKind + offer.TemplateId + offer.ItemId;
            _amounts.TryGetValue(key, out int amount);
            amount = Mathf.Clamp(amount, 1, Mathf.Max(1, offer.Quantity));
            _amounts[key] = amount;
            long total = (long)offer.UnitPrice * amount;
            string obstacle = offer.UnitPrice <= 0 ? "Nobody here will buy this"
                : offer.Equipped ? "Take it off first"
                : buys && _data.PlayerGold < total ? "You lack " + (total - _data.PlayerGold) + " gp"
                : !buys && _data.MerchantGold < total ? "They cannot pay that much"
                : null;

            var act = Row();
            act.style.alignItems = Align.Center;
            act.style.marginTop = 10;
            if (offer.Quantity > 1)
            {
                act.Add(Step("-", -1, amount > 1));
                var count = Text(amount.ToString(), Sans, 14, Parch, FontStyle.Bold);
                count.style.minWidth = 34;
                count.style.unityTextAlign = TextAnchor.MiddleCenter;
                act.Add(count);
                act.Add(Step("+", 1, amount < offer.Quantity));
            }
            card.Add(act);

            Button Step(string sign, int by, bool possible)
            {
                var step = new Button(() =>
                {
                    _amounts[key] = amount + by;
                    var list = card.parent; // only this card changes, so the list stays where it is
                    list.Insert(list.IndexOf(card), BuildOffer(offer));
                    card.RemoveFromHierarchy();
                }) { text = sign };
                ResetButton(step);
                step.SetEnabled(possible);
                step.style.width = 32;
                step.style.height = 32;
                step.style.fontSize = Px(16);
                step.style.color = possible ? Parch : PA(0.3f);
                step.style.backgroundColor = Dark(0.8f);
                ApplyFont(step, Sans);
                Border(step, PA(0.25f), 1);
                Radius(step, 7);
                return step;
            }

            var button = new Button(() => _onTrade?.Invoke(new TradeActionRequest(offer.ActionKind, offer.TemplateId, offer.ItemId, amount, offer.UnitPrice)))
            {
                text = obstacle ?? (buys ? "Buy " : "Sell ") + (amount > 1 ? amount + " " : string.Empty) + "for " + total + " gp"
            };
            ResetButton(button);
            button.SetEnabled(obstacle == null);
            button.style.height = 32;
            button.style.flexGrow = 1;
            button.style.marginLeft = offer.Quantity > 1 ? 10 : 0;
            button.style.fontSize = Px(13);
            button.style.backgroundColor = button.enabledSelf ? Gold : Alpha(Panel, 0.62f);
            button.style.color = button.enabledSelf ? Ink : Parch; // it says why not
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            ApplyFont(button, Sans);
            Border(button, button.enabledSelf ? Amber : PA(0.18f), 1);
            Radius(button, 7);
            act.Add(button);
            return card;
        }
    }
}
