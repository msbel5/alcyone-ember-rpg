namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public static class IgTradeData
    {
        public static readonly TradeScreenData Default = new(
            "Nobody to trade with",
            string.Empty,
            0,
            0,
            "There is nothing for sale here.",
            System.Array.Empty<TradeOfferData>(),
            System.Array.Empty<TradeOfferData>());

        public static TradeScreenData Current = Default;
    }

    public sealed record TradeScreenData(
        string MerchantName,
        string SettlementName,
        int PlayerGold,
        int MerchantGold,
        string StatusLine,
        TradeOfferData[] MerchantOffers,
        TradeOfferData[] PlayerOffers,
        int PackUsed = 0, int PackRoom = 0, int ShelfUsed = 0, int ShelfRoom = 0,
        bool Done = false);

    public sealed record TradeOfferData(
        string TemplateId,
        string Name,
        string Category,
        int Quantity,
        int UnitPrice,
        bool CanAfford,
        bool Equipped,
        EmberCrpg.Presentation.Ember.UI.TradeActionKind ActionKind,
        ulong ItemId = 0UL);
}
