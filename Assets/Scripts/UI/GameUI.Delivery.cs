using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoIdle
{
    /// <summary>
    /// '배달시키기' 창: 먹을 거 / 마실 거 탭. 시키면 방 바닥 빈 곳에 흰 봉투가 놓이고,
    /// 라코코가 가서 열어 먹어야 배고픔·목마름이 찹니다 (봉투는 한 번에 <see cref="GameManager.MaxDeliveries"/> 개까지).
    /// </summary>
    public partial class GameUI
    {
        GameObject _deliveryPanel;
        RectTransform _deliveryGrid;
        ScrollRect _deliveryScroll;
        Text _deliveryInfo;
        readonly Button[] _deliveryTabs = new Button[2];
        readonly List<ShopCard> _deliveryCards = new List<ShopCard>();
        bool _deliveryDrinks;

        void BuildDeliveryPanel()
        {
            _deliveryPanel = CreateModal("DeliveryPanel", new Vector2(1500, 930), "배달시키기", out var win);

            string[] names = { "먹을 거", "마실 거" };
            for (int i = 0; i < _deliveryTabs.Length; i++)
            {
                bool drinks = i == 1;
                _deliveryTabs[i] = AddButton(win, names[i], 34, () => ShowDeliveryTab(drinks), out _, sfx: Sfx.Tick);
                Place((RectTransform)_deliveryTabs[i].transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i - 0.5f) * 250, -76), new Vector2(230, 92));
            }

            BuildCardArea(win, out _deliveryGrid, out _deliveryScroll);

            _deliveryInfo = AddText(win, "Info", "", 26, TextAnchor.MiddleCenter, TextSoft);
            Place(_deliveryInfo.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(1400, 44));
        }

        void ShowDeliveryTab(bool drinks)
        {
            _deliveryDrinks = drinks;
            for (int i = 0; i < _deliveryTabs.Length; i++) SetButtonPeach(_deliveryTabs[i], (i == 1) == drinks);

            foreach (Transform child in _deliveryGrid) Destroy(child.gameObject);
            _deliveryCards.Clear();
            foreach (var item in ShopCatalog.OfKind(ShopKind.Food))
                if (item.IsDrink == drinks) _deliveryCards.Add(CreateShopCard(item, _deliveryGrid));
            _deliveryGrid.anchoredPosition = new Vector2(0, -10);
            if (_deliveryScroll != null) _deliveryScroll.velocity = Vector2.zero;
            RefreshDelivery();
        }

        void RefreshDelivery()
        {
            if (_deliveryPanel == null || !_deliveryPanel.activeSelf || GM == null) return;
            RefreshCards(_deliveryCards);
            int bags = GM.Data.deliveries.Count;
            _deliveryInfo.text = bags >= GameManager.MaxDeliveries
                ? $"방에 봉투가 {bags}개나 있어요! 라코코가 먹고 나면 더 시킬 수 있어요."
                : bags > 0
                ? $"방에 배달 봉투 {bags}개가 와 있어요. 라코코가 열어서 먹으면 게이지가 차요. (최대 {GameManager.MaxDeliveries}개)"
                : "시키면 방에 흰 봉투가 와요. 라코코가 열어서 먹으면 게이지가 차요. (가득 차면 못 시켜요)";
        }
    }
}
