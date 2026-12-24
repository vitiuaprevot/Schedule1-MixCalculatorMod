using System;
using System.Collections.Generic;
using S1API.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace MixCalculator
{
    /// <summary>Builds screen parts from the fonts, shapes and colors the game's own phone apps use.</summary>
    internal sealed class GameStyle
    {
        public static readonly Color Back = Rgb(0x323232), Panel = Rgb(0x3C3C3C), Header = Rgb(0x235C3C), Dark = Rgb(0x282828);
        public static readonly Color Frame = Rgb(0x505050), Muted = Rgb(0xA0A0A0), Blue = Rgb(0x5DBAFF), Green = Rgb(0x63CD37), Red = Rgb(0xFF645C);

        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        private readonly Font? _bold, _normal;

        /// <param name="apps">The object that holds all phone apps.</param>
        public GameStyle(Transform apps)
        {
            foreach (Text text in apps.GetComponentsInChildren<Text>(true))
            {
                Font font = text.font;
                if (font == null) continue;
                if (_bold == null && font.name == "OpenSans-Bold") _bold = font;
                if (_normal == null && font.name == "OpenSans-SemiBold") _normal = font;
                if (_bold != null && _normal != null) break;
            }
            // Not every version of the game has them in its apps.
            if (_bold == null || _normal == null)
                foreach (Font font in Resources.FindObjectsOfTypeAll<Font>())
                {
                    if (_bold == null && font.name == "OpenSans-Bold") _bold = font;
                    if (_normal == null && font.name == "OpenSans-SemiBold") _normal = font;
                }
            foreach (Image image in apps.GetComponentsInChildren<Image>(true))
            {
                Sprite sprite = image.sprite;
                if (sprite != null) _sprites.TryAdd(sprite.name, sprite);
            }
        }

        public static Color Rgb(int hex, float alpha = 1) =>
            new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, alpha);

        // Positions are in pixels from the parent's top left corner, like the game's own layouts.
        public static RectTransform Area(string name, Transform parent, float x, float y, float width, float height)
        {
            var rt = new GameObject(name).AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
            return rt;
        }

        public static RectTransform Fill(string name, Transform parent, float inset = 0)
        {
            var rt = new GameObject(name).AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public Image Paint(RectTransform rt, Color color, string? sprite = null, float roundness = 0, bool clickable = false)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = clickable;
            if (sprite != null && _sprites.TryGetValue(sprite, out Sprite? found)) image.sprite = found;
            if (roundness > 0 && image.sprite != null)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = roundness;
            }
            return image;
        }

        public Image Rounded(RectTransform rt, Color color, float roundness = 20, bool clickable = false) =>
            Paint(rt, color, "Rectangle_RoundedEdges", roundness, clickable);

        public Text Write(RectTransform rt, string content, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false, int minSize = 0)
        {
            var text = rt.gameObject.AddComponent<Text>();
            Font? font = bold && _bold != null ? _bold : _normal;
            if (bold && _bold == null) text.fontStyle = FontStyle.Bold;
            text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            if (minSize > 0)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = minSize;
                text.resizeTextMaxSize = size;
                text.verticalOverflow = VerticalWrapMode.Truncate;
            }
            return text;
        }

        public static Button Click(GameObject go, Image target, Color normal, Color hover, Color pressed, Action click)
        {
            var button = go.AddComponent<Button>();
            button.targetGraphic = target;
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = colors.selectedColor = normal;
            colors.highlightedColor = hover;
            colors.pressedColor = pressed;
            button.colors = colors;
            ButtonUtils.AddListener(button, click);
            return button;
        }

        /// <summary>Dark see-through hover, as on the game's tiles and plus/minus buttons.</summary>
        public Button SoftButton(RectTransform rt, float roundness, Action click)
        {
            Image shade = Rounded(rt, Color.white, roundness, true);
            return Click(rt.gameObject, shade, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.27f), new Color(0, 0, 0, 0.47f), click);
        }

        /// <summary>A 100x100 picture tile like the ones in the Products app. Returns its selection outline.</summary>
        public GameObject Tile(Transform parent, Sprite? icon, string name, string price, Action click)
        {
            RectTransform cell = Area("Tile", parent, 0, 0, 100, 136);
            RectTransform box = Area("Box", cell, 0, 0, 100, 100);
            SoftButton(Fill("Shade", box, 2), 20, click);
            Picture(Area("Icon", box, 14, 6, 72, 72), icon);
            Paint(Fill("Frame", box), Frame, "ProductSlotBackground");
            Write(Area("Price", box, 6, 74, 86, 20), price, 14, Color.white, TextAnchor.MiddleRight, true);
            RectTransform outline = Fill("Outline", box, -4);
            Paint(outline, Color.white, "Outline_RoundedEdges 1", 14.5f);
            outline.gameObject.SetActive(false);
            Write(Area("Name", cell, -3, 101, 106, 35), name, 13, Color.white, TextAnchor.UpperCenter, false, 9);
            return outline.gameObject;
        }

        public Image Picture(RectTransform rt, Sprite? icon)
        {
            Image image = Paint(rt, Color.white);
            SetPicture(image, icon);
            return image;
        }

        public static void SetPicture(Image image, Sprite? icon)
        {
            image.sprite = icon;
            image.preserveAspect = true;
            image.enabled = icon != null;
        }

        public RectTransform ScrollList(RectTransform area)
        {
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = Fill("Viewport", area);
            Paint(viewport, Color.white, null, 0, true);
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            RectTransform content = Fill("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1);
            // Zero means exactly as wide as the list. The old lists were 100 wider, which cut off the text.
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12;
            layout.padding = new RectOffset(20, 20, 14, 24);
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform bar = Area("Scrollbar", area, area.sizeDelta.x - 9, 5, 5, area.sizeDelta.y - 10);
            RectTransform handle = Fill("Handle", bar);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.targetGraphic = Rounded(handle, Rgb(0x6A6A6A), 100, true);
            scrollbar.handleRect = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        /// <summary>A colored heading with a grid of tiles under it. Returns the grid.</summary>
        public Transform Section(Transform list, string title, Color color)
        {
            RectTransform heading = Area("Heading", list, 0, 0, 100, 32);
            Write(heading, title, 24, color, TextAnchor.MiddleLeft, true);
            var size = heading.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = 32;
            RectTransform tiles = Area("Tiles", list, 0, 0, 100, 100);
            var grid = tiles.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(100, 136);
            grid.spacing = new Vector2(10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 7;
            return tiles;
        }

        public static void Empty(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false); // Destroy waits until the end of the frame
                UnityEngine.Object.Destroy(child);
            }
        }
    }
}
