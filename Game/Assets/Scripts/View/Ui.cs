using UnityEngine;
using UnityEngine.UI;

namespace JumpBit
{
    /// <summary>화면 요소를 코드로 만드는 도우미.</summary>
    static class Ui
    {
        public static Image Image(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = Place(name, parent, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static RawImage RawImage(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var image = Place(name, parent, position, size).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        public static Text Text(string name, Transform parent, Vector2 position, Vector2 size, int fontSize,
            Font font, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var text = Place(name, parent, position, size).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static RectTransform Place(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
