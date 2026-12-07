// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;

using System;

using TMPro;

using UnityEngine;
using UnityEngine.UI;


namespace Meta.XR.MRUtilityKitSamples.QRCodeDetection
{
    /// <summary>
    /// Look and feel for the panels this sample builds at runtime.
    /// </summary>
    /// <remarks>
    /// The font, sprites and colors are copied from the sample's authored UI prefab so the
    /// runtime panels match it without having to edit the prefab by hand.
    /// </remarks>
    [MetaCodeSample("MRUKSample-QRCodeDetection")]
    sealed class QRCodeUiTheme
    {
        /// <summary>Unity's built-in UI layer, used by the sample's canvas.</summary>
        public const int Layer = 5;

        public QRCodeUiTheme(
            TMP_FontAsset font,
            Sprite panelSprite,
            Sprite buttonSprite,
            ColorBlock buttonColors)
        {
            Font = font;
            PanelSprite = panelSprite ? panelSprite : buttonSprite;
            ButtonSprite = buttonSprite ? buttonSprite : panelSprite;
            ButtonColors = buttonColors;

            if (!PanelSprite)
            {
                Debug.LogWarning($"{nameof(QRCodeUiTheme)}: no panel sprite found, runtime panels use flat colors.");
            }
        }

        public TMP_FontAsset Font { get; }
        public Sprite PanelSprite { get; }
        public Sprite ButtonSprite { get; }
        public ColorBlock ButtonColors { get; }

        public Color HintColor { get; } = new(1f, 1f, 1f, 0.62f);
        public Color LabelColor { get; } = new(1f, 1f, 1f, 0.88f);
        public Color ValueColor { get; } = Color.white;
        public Color GoodColor { get; } = new(0.55f, 0.92f, 0.55f, 1f);
        public Color ErrorColor { get; } = new(1f, 0.42f, 0.42f, 1f);
        public Color PanelColor { get; } = new(0f, 0f, 0.396f, 0.5f);
        public Color FieldColor { get; } = new(0f, 0f, 0f, 0.45f);

        //
        // Factory

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = Layer };
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            return rect;
        }

        public TMP_Text CreateText(
            string name,
            Transform parent,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI))
            {
                layer = Layer,
            };

            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;

            var text = go.GetComponent<TextMeshProUGUI>();
            if (Font)
            {
                text.font = Font;
            }

            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            return text;
        }

        public Image CreateField(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
            {
                layer = Layer,
            };

            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;

            var image = go.GetComponent<Image>();
            if (PanelSprite)
            {
                image.sprite = PanelSprite;
                image.type = Image.Type.Sliced;
            }

            image.color = FieldColor;
            return image;
        }

        public Button CreateButton(
            string name,
            Transform parent,
            string label,
            Action onClick,
            float height,
            float width = -1f,
            float fontSize = 13f)
        {
            var go = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button))
            {
                layer = Layer,
            };

            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;

            var image = go.GetComponent<Image>();
            if (ButtonSprite)
            {
                image.sprite = ButtonSprite;
                image.type = Image.Type.Sliced;
            }

            image.color = Color.white;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.colors = ButtonColors;
            button.onClick.AddListener(() => onClick?.Invoke());

            var text = CreateText("Label", rect, fontSize, Color.white, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            text.text = label;

            AddLayout(go, height, width);
            return button;
        }

        public RectTransform CreateRow(string name, Transform parent, float height, float spacing = 6f)
        {
            var row = CreateRect(name, parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            layout.childScaleWidth = false;
            layout.childScaleHeight = false;
            AddLayout(row.gameObject, height);
            return row;
        }

        public TMP_Text CreateFieldLabel(string name, Transform field, float fontSize = 13f)
        {
            var text = CreateText(name, field, fontSize, ValueColor, TextAlignmentOptions.Left);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(8f, 3f);
            text.rectTransform.offsetMax = new Vector2(-8f, -3f);
            text.enableWordWrapping = false;
            return text;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        public static void AddLayout(GameObject go, float height, float width = -1f)
        {
            var element = go.GetComponent<LayoutElement>();
            if (!element)
            {
                element = go.AddComponent<LayoutElement>();
            }

            if (height > 0f)
            {
                element.minHeight = height;
                element.preferredHeight = height;
            }

            if (width > 0f)
            {
                element.minWidth = width;
                element.preferredWidth = width;
            }
        }

        public static void MakeFlexible(GameObject go, float width = 1f)
        {
            var element = go.GetComponent<LayoutElement>();
            if (!element)
            {
                element = go.AddComponent<LayoutElement>();
            }

            element.flexibleWidth = width;
        }
    }
}
