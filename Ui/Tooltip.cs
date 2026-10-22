using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RyLib
{
    internal sealed class HoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float Delay = 0.4f;

        internal string Text;

        private bool _over;
        private bool _shown;
        private float _since;

        public void OnPointerEnter(PointerEventData eventData)
        {
            _over = true;
            _shown = false;
            _since = Time.unscaledTime;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Leave();
        }

        private void OnDisable()
        {
            Leave();
        }

        private void Update()
        {
            if (!_over) return;

            if (_shown)
            {
                Tooltip.Follow(this);
                return;
            }

            if (Time.unscaledTime - _since >= Delay) _shown = Tooltip.Show(this, Text);
        }

        private void Leave()
        {
            _over = false;
            if (_shown) Tooltip.Hide(this);
            _shown = false;
        }
    }

    internal static class Tooltip
    {
        private const float MaxWidth = 380f;
        private const float Padding = 8f;
        private const float FontSize = 15f;
        private const float OffsetX = 16f;
        private const float OffsetY = 20f;

        private static readonly Color Back = new Color(0.05f, 0.05f, 0.06f, 0.94f);
        private static readonly Color Ink = new Color(0.9f, 0.9f, 0.9f, 1f);

        private static RectTransform _root;
        private static TextMeshProUGUI _text;
        private static HoverTip _owner;

        internal static void Attach(GameObject target, string text)
        {
            if (target == null || string.IsNullOrEmpty(text)) return;

            text = text.Trim();
            if (text.Length == 0) return;

            HoverTip tip = target.GetComponent<HoverTip>();
            if (tip == null) tip = target.AddComponent<HoverTip>();
            tip.Text = text;
        }

        internal static string Describe(ConfigEntryBase entry)
        {
            return (entry == null || entry.Description == null) ? null : entry.Description.Description;
        }

        internal static bool Show(HoverTip owner, string text)
        {
            if (string.IsNullOrEmpty(text) || !Ensure()) return false;

            _owner = owner;
            _text.text = text;

            float inner = MaxWidth - Padding * 2f;
            float width = Mathf.Min(_text.GetPreferredValues(text, inner, 0f).x, inner);
            float height = _text.GetPreferredValues(text, width, 0f).y;
            _root.sizeDelta = new Vector2(Mathf.Ceil(width) + Padding * 2f, Mathf.Ceil(height) + Padding * 2f);

            _root.SetAsLastSibling();
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            Follow(owner);
            return true;
        }

        internal static void Follow(HoverTip owner)
        {
            if (owner != _owner || _root == null) return;

            RectTransform canvas = _root.parent as RectTransform;
            if (canvas == null) return;

            Canvas host = Menu.PanelCanvas;
            Camera camera = (host == null || host.renderMode == RenderMode.ScreenSpaceOverlay) ? null : host.worldCamera;

            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, Input.mousePosition, camera, out local)) return;

            Rect bounds = canvas.rect;
            Vector2 size = _root.sizeDelta;
            float x = local.x + OffsetX;
            float y = local.y - OffsetY;
            if (x + size.x > bounds.xMax) x = local.x - size.x - OffsetX * 0.5f;
            if (y - size.y < bounds.yMin) y = local.y + size.y + OffsetY * 0.5f;

            _root.anchoredPosition = new Vector2(x, y);
        }

        internal static void Hide(HoverTip owner)
        {
            if (owner != _owner) return;

            _owner = null;
            if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
        }

        private static bool Ensure()
        {
            if (_root != null) return true;

            Canvas canvas = Menu.PanelCanvas;
            if (canvas == null) return false;

            GameObject host = new GameObject("RyLib Tooltip", typeof(RectTransform));
            host.transform.SetParent(canvas.transform, false);
            _root = (RectTransform)host.transform;
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.pivot = new Vector2(0f, 1f);

            Image back = host.AddComponent<Image>();
            back.color = Back;
            back.raycastTarget = false;

            GameObject label = new GameObject("Text", typeof(RectTransform));
            label.transform.SetParent(host.transform, false);
            RectTransform rect = (RectTransform)label.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(Padding, Padding);
            rect.offsetMax = new Vector2(-Padding, -Padding);

            _text = label.AddComponent<TextMeshProUGUI>();
            if (Menu.FontAsset != null) _text.font = Menu.FontAsset;
            _text.fontSize = FontSize;
            _text.enableAutoSizing = false;
            _text.enableWordWrapping = true;
            _text.alignment = TextAlignmentOptions.TopLeft;
            _text.color = Ink;
            _text.raycastTarget = false;

            host.SetActive(false);
            return true;
        }
    }
}
