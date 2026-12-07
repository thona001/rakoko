using System;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoIdle
{
    /// <summary>옮겨 놓은 가구 위에 뜨는 작은 버튼: [회전] [완료].</summary>
    public partial class GameUI
    {
        RectTransform _furnTools;
        string _furnItem;
        Action _furnRotate, _furnDone;

        public void ShowFurnitureTools(string item, Action rotate, Action done)
        {
            _furnItem = item;
            _furnRotate = rotate;
            _furnDone = done;
            if (_furnTools == null) BuildFurnitureTools();
            _furnTools.gameObject.SetActive(true);
            PositionFurnitureTools();
        }

        public void HideFurnitureTools()
        {
            _furnItem = null;
            if (_furnTools != null) _furnTools.gameObject.SetActive(false);
        }

        void BuildFurnitureTools()
        {
            _furnTools = NewRect("FurnitureTools", _bubbleLayer);
            _furnTools.anchorMin = _furnTools.anchorMax = Vector2.zero;
            _furnTools.pivot = new Vector2(0.5f, 0f);
            _furnTools.sizeDelta = new Vector2(340, 84);

            var rotate = AddButton(_furnTools, "회전", 30, () => _furnRotate?.Invoke(), out _, sfx: null);
            Place((RectTransform)rotate.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-86, 0), new Vector2(164, 80));
            var done = AddButton(_furnTools, "완료", 30, () => _furnDone?.Invoke(), out _, peach: true, sfx: Sfx.Close);
            Place((RectTransform)done.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(86, 0), new Vector2(164, 80));
        }

        /// <summary>LateUpdate 에서: 가구 그림 꼭대기 위에 버튼을 붙입니다 (방을 다시 만들면 새 가구를 찾아감).</summary>
        void PositionFurnitureTools()
        {
            if (_furnTools == null || _furnItem == null || !_furnTools.gameObject.activeSelf) return;
            var f = Furniture.Find(_furnItem);
            var cam = Camera.main;
            if (f == null || cam == null) return;
            Vector3 screen = cam.WorldToScreenPoint(f.TopCenter);
            float top = Screen.height - 230f * _canvas.scaleFactor; // 위쪽 HUD 에 가리지 않게
            screen.y = Mathf.Min(screen.y + 12f * _canvas.scaleFactor, top);
            _furnTools.position = screen;
        }
    }
}
