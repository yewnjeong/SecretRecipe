using UnityEngine;

namespace BreadPrototype
{
    // 덜컹상회, laid out in the UI layout editor (UI_Editor/layout.json, screen "덜컹상회").
    // The four cards on the left are the goods; choosing one shows it on the right-hand card, where it can be bought.
    // Items 0-1 (scarf, planter) aren't made yet, so their cards say "Coming soon!" on a slant.
    public sealed partial class BreadAdventure
    {
        private const int ShopTreat = 2, ShopBait = 3;
        private const string ShopScreen = "shop";
        private static readonly Color ShopCream = C("#FFF2DA"), ShopSoon = C("#2E6B2E");

        // The four card spaces painted on the shop panel (top-left, bottom-left, top-right, bottom-right).
        private static readonly Rect[] ShopCards =
        {
            new(270, 241, 232, 129), new(270, 384, 232, 134), new(522, 241, 243, 129), new(522, 384, 243, 134),
        };

        // The card an item's picture sits on is its click area, so goods can be moved between cards freely.
        private static Rect ShopCardAt(Rect art)
        {
            Rect best = ShopCards[0];
            foreach (Rect card in ShopCards)
                if ((card.center - art.center).sqrMagnitude < (best.center - art.center).sqrMagnitude) best = card;
            return best;
        }

        [System.NonSerialized] private GUIStyle shopTitle, shopStat, shopSoon, shopName, shopNote, shopCaption, shopCaptionHover, shopBuy, shopBuyHover;
        private int shopSelected = -1; // the card shown on the right; -1 = nothing chosen yet

        private void SetupShopStyles()
        {
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            shopTitle = HudStyle(bold, 36, TextAnchor.MiddleCenter, HudInk);
            shopStat = HudStyle(bold, 28, TextAnchor.MiddleCenter, ShopCream);
            shopSoon = HudStyle(bold, 32, TextAnchor.MiddleCenter, ShopSoon);
            shopName = HudStyle(bold, 26, TextAnchor.MiddleCenter, HudInk);
            shopNote = HudStyle(regular, 18, TextAnchor.MiddleCenter, HudInk);
            shopCaption = HudStyle(bold, 20, TextAnchor.MiddleCenter, HudInk);
            shopCaptionHover = HudStyle(bold, 20, TextAnchor.MiddleCenter, ContinueInk);
            shopBuy = HudStyle(bold, 22, TextAnchor.MiddleCenter, HudInk);
            shopBuyHover = HudStyle(bold, 22, TextAnchor.MiddleCenter, ContinueInk);
        }

        private string ShopItemName(int item) => item == ShopTreat ? "펫 간식" : "빵 미끼 접시";
        private string ShopItemArt(int item) => item == ShopTreat ? "shop_pet_treat" : "shop_bait_plate";
        // 펫 간식 opens as soon as a plant friend has come home.
        private bool ShopLocked(int item) => item == ShopTreat && progress.pets == 0;
        private bool ShopOwned(int item) => item != ShopTreat && item != ShopBait && (progress.purchases & (1 << item)) != 0;

        private void DrawVillageShop()
        {
            if (shopTitle == null) SetupShopStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            Art("shop_panel", new Rect(192, 70, 897, 593));
            FitText(new Rect(498, 103, 287, 46), "덜컹상회", shopTitle);
            // Coins and 호감도 in the dark slot, placed in the UI editor's "덜컹상회" screen (each icon with its number).
            ScreenArt(ShopScreen, "imwxo2cqmn7r", "hud_coin", new Rect(862, 120, 27, 27));
            ScreenLabel(ShopScreen, "t37", new Rect(893, 112, 50, 46), Coins.ToString(), shopStat);
            ScreenArt(ShopScreen, "imwxo2ruxvqf", "hud_heart", new Rect(950, 120, 27, 27));
            ScreenLabel(ShopScreen, "tmwxo3cw73e7", new Rect(981, 112, 50, 46), Goodwill.ToString(), shopStat);

            SlantedLabel(new Rect(275, 270, 220, 70), "Coming soon!", -45, shopSoon);
            SlantedLabel(new Rect(535, 415, 220, 70), "Coming soon!", -45, shopSoon);
            ShopCard(ShopTreat, new Rect(585, 258, 116, 56), new Rect(573, 322, 145, 35), 20);
            ShopCard(ShopBait, new Rect(340, 394, 90, 60), new Rect(311, 465, 147, 34), 18);

            DrawShopDetail();

            Rect close = new(855, 549, 171, 48);
            bool closeHovered = close.Contains(pointer);
            FitText(new Rect(864, 556, 153, 34), "닫기", closeHovered ? shopBuyHover : shopBuy);
            if (Clicked(close, closeHovered)) CloseOverlay();
        }

        // One of the goods on the left: its picture over the little wooden name plate. Click anywhere on the card to look at it.
        private void ShopCard(int item, Rect art, Rect caption, int size)
        {
            Rect card = ShopCardAt(art);
            bool hovered = card.Contains(pointer), chosen = shopSelected == item;
            float bob = chosen ? Mathf.Sin(Now * 4) * 3 - 2 : hovered ? -2 : 0;
            Art(ShopItemArt(item), new Rect(art.x, art.y + bob, art.width, art.height));
            GUIStyle style = hovered || chosen ? shopCaptionHover : shopCaption;
            int previous = style.fontSize;
            style.fontSize = size;
            FitText(caption, ShopItemName(item), style);
            style.fontSize = previous;
            if (Clicked(card, hovered)) shopSelected = item;
        }

        // The single card on the right: the chosen item's name, picture, a short note and the buy button.
        private void DrawShopDetail()
        {
            if (shopSelected is not (ShopTreat or ShopBait))
            {
                FitText(new Rect(808, 300, 200, 90), "왼쪽에서\n물건을 골라 보세요.", shopNote);
                return;
            }
            int item = shopSelected, price = ShopPrices[item], heartPrice = GoodwillPrice(item);
            bool owned = ShopOwned(item), locked = ShopLocked(item);
            bool affordable = Coins >= price, heartAffordable = Goodwill >= heartPrice;
            FitLabel(new Rect(808, 256, 200, 36), ShopItemName(item), shopName, 18);
            Art(ShopItemArt(item), item == ShopTreat ? new Rect(840, 296, 136, 66) : new Rect(853, 292, 110, 73));

            string note = item == ShopTreat
                ? locked ? "펫과 만난 뒤 해금" : $"가진 간식 {progress.treats}개"
                : $"가진 접시 {progress.baitDishes}개 · 식물 친구 앞에서 E로 놓아요";
            if (!owned && !locked && !affordable && !heartAffordable) note = $"코인 {price - Coins}개나 호감도 {heartPrice - Goodwill}이 모자라요";
            FitLabel(new Rect(812, 366, 192, 30), note, shopNote, 13);

            // Two ways to pay: 호감도 on a copy of the card's plate above, coins on the card's own plate.
            if (ShopBuyButton(new Rect(821, 394, 180, 51), owned ? "구매 완료" : $"호감도 {heartPrice}로 구매", !locked && heartAffordable, true))
                BuyVillageItem(item, true);
            if (ShopBuyButton(new Rect(822, 448, 179, 52), owned ? "구매 완료" : $"{price}코인에 구매", !locked && affordable, false))
                BuyVillageItem(item);
        }

        // A buy button; the 호감도 one draws the plate cut from the card (shop_buy_plate), the coin one is painted on it.
        private bool ShopBuyButton(Rect plate, string caption, bool enabled, bool ownPlate)
        {
            bool hovered = enabled && plate.Contains(pointer);
            Color previous = GUI.color;
            if (!enabled) GUI.color = new Color(1, 1, 1, .45f);
            if (ownPlate) Art("shop_buy_plate", plate);
            FitLabel(new Rect(plate.x + 6, plate.y + 5, plate.width - 12, plate.height - 10), caption, hovered ? shopBuyHover : shopBuy, 14);
            GUI.color = previous;
            return enabled && Clicked(plate, hovered);
        }

        // Text turned around its own centre (negative degrees lean it up to the right), drawn in canvas space.
        private static void SlantedLabel(Rect rect, string text, float degrees, GUIStyle style)
        {
            Matrix4x4 previous = GUI.matrix;
            Vector3 pivot = rect.center;
            GUI.matrix = previous * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, degrees), Vector3.one) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
            FitText(rect, text, style);
            GUI.matrix = previous;
        }
    }
}
