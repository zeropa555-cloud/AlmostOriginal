// ============================================================================
// Almost Original: Fake & Flip Simulator · ProtoUi.cs
// Mekanik: Prototip arayüzleri için ortak gri kutu parçalar (panel, yazı, düğme).
// Neden:   Mekanikleri önce gri kutuyla test etmek; gerçek arayüz playtest sonrası gelecek.
// ============================================================================

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace AlmostOriginal.Repair
{
    /// <summary>
    /// Prototip arayüzleri için ortak gri kutu parçalar (panel, yazı, düğme).
    /// Gerçek arayüz tasarımı playtest aşamasında bunların yerini alacak.
    /// </summary>
    public static class ProtoUi
    {
        private static Font _font;

        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static GameObject Panel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.AddComponent<Image>().color = color;
            return go;
        }

        public static Text Label(Transform parent, int size, FontStyle style, TextAnchor anchor)
        {
            var go = new GameObject("Yazi", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = anchor;
            text.color = Color.white;
            text.supportRichText = true;
            text.raycastTarget = false;
            return text;
        }

        public static Button Button(Transform parent, string label, Color color, UnityAction onClick)
        {
            var go = new GameObject("Buton_" + label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            Text text = Label(go.transform, 20, FontStyle.Bold, TextAnchor.MiddleCenter);
            text.text = label;
            Anchor(text.rectTransform, 0f, 0f, 1f, 1f, 4f, 2f, -4f, -2f);
            return button;
        }

        /// <summary>Tek satırlık yazı kutusu (gri zemin, yer tutucu yazı).</summary>
        public static InputField Input(Transform parent, string placeholder, int maxLength)
        {
            var go = new GameObject("YaziKutusu", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.16f, 0.17f, 0.2f);
            var input = go.AddComponent<InputField>();
            input.targetGraphic = image;
            input.characterLimit = maxLength;
            input.lineType = InputField.LineType.SingleLine;

            Text hint = Label(go.transform, 20, FontStyle.Italic, TextAnchor.MiddleLeft);
            hint.text = placeholder;
            hint.color = new Color(1f, 1f, 1f, 0.35f);
            Anchor(hint.rectTransform, 0f, 0f, 1f, 1f, 10f, 2f, -10f, -2f);

            Text text = Label(go.transform, 20, FontStyle.Normal, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            Anchor(text.rectTransform, 0f, 0f, 1f, 1f, 10f, 2f, -10f, -2f);

            input.textComponent = text;
            input.placeholder = hint;
            return input;
        }

        public static void Anchor(RectTransform rt, float minX, float minY, float maxX, float maxY,
            float left, float bottom, float right, float top)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
        }
    }
}
