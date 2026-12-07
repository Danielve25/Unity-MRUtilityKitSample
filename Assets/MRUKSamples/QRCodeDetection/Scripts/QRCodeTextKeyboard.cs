// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;

using System;
using System.Collections.Generic;

using TMPro;

using UnityEngine;
using UnityEngine.UI;


namespace Meta.XR.MRUtilityKitSamples.QRCodeDetection
{
    /// <summary>
    /// World-space keyboard used to write the QR code text from inside the headset.
    /// </summary>
    /// <remarks>
    /// The Quest build cannot rely on the Android soft keyboard being visible in VR, so the
    /// sample draws its own keys. The keyboard edits a plain string and reports the result
    /// through a callback; a null value means the user cancelled.
    /// </remarks>
    [MetaCodeSample("MRUKSample-QRCodeDetection")]
    sealed class QRCodeTextKeyboard : MonoBehaviour
    {
        public const int MaxLength = 96;

        const float KeyWidth = 30f;
        const float KeyHeight = 34f;
        const float KeySpacing = 4f;
        const float PanelWidth = 428f;

        static readonly string[] s_rows =
        {
            "1234567890",
            "qwertyuiop",
            "asdfghjkl",
            "zxcvbnm.-_/",
        };

        sealed class Key
        {
            public TMP_Text Label;
            public char Value;
            public bool IsLetter;
        }

        QRCodeUiTheme _theme;

        TMP_Text _display;
        TMP_Text _shiftLabel;
        Button _shiftButton;

        readonly List<Key> _keys = new();

        Action<string> _onDone;
        string _initialText;
        string _text;
        bool _shift;

        //
        // Lifecycle

        internal void Initialize(QRCodeUiTheme theme)
        {
            _theme = theme;
            Build();
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Shows the keyboard with <paramref name="text"/> already written.
        /// </summary>
        public void Show(string text, Action<string> onDone)
        {
            _initialText = text ?? string.Empty;
            _text = _initialText;
            _onDone = onDone;
            _shift = false;

            gameObject.SetActive(true);
            Refresh();
        }

        //
        // Layout

        void Build()
        {
            var background = gameObject.AddComponent<Image>();
            if (_theme.PanelSprite)
            {
                background.sprite = _theme.PanelSprite;
                background.type = Image.Type.Sliced;
            }

            background.color = new Color(0.02f, 0.05f, 0.1f, 0.8f);

            var layout = gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 10, 10);
            layout.spacing = 5f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.childScaleWidth = false;
            layout.childScaleHeight = false;

            var fitter = gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            QRCodeUiTheme.AddLayout(gameObject, 0f, PanelWidth);

            var title = _theme.CreateText("Txt: Title", transform, 15f, Color.white, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.text = "QR text";
            QRCodeUiTheme.AddLayout(title.gameObject, 20f);

            BuildDisplay();

            foreach (var row in s_rows)
            {
                BuildCharacterRow(row);
            }

            BuildActionRow();

            var cancel = _theme.CreateButton("Btn: Cancel", transform, "Cancel", Cancel, 32f);
            var done = _theme.CreateButton("Btn: Done", transform, "Done", Done, 32f);

            var cancelRow = _theme.CreateRow("Row: Confirm", transform, 32f);
            cancel.transform.SetParent(cancelRow, false);
            done.transform.SetParent(cancelRow, false);
            QRCodeUiTheme.MakeFlexible(cancel.gameObject);
            QRCodeUiTheme.MakeFlexible(done.gameObject);
        }

        void BuildDisplay()
        {
            var field = _theme.CreateField("Field: Text", transform);
            QRCodeUiTheme.AddLayout(field.gameObject, 46f);

            _display = _theme.CreateText("Txt: Value", field.transform, 13f, Color.white, TextAlignmentOptions.TopLeft);
            QRCodeUiTheme.Stretch(_display.rectTransform);
            _display.rectTransform.offsetMin = new Vector2(8f, 4f);
            _display.rectTransform.offsetMax = new Vector2(-8f, -4f);
            _display.enableWordWrapping = true;
            _display.overflowMode = TextOverflowModes.Truncate;
            _display.richText = false;
        }

        void BuildCharacterRow(string characters)
        {
            var row = _theme.CreateRow("Row: Keys", transform, KeyHeight, KeySpacing);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;

            foreach (var character in characters)
            {
                var value = character;
                var button = _theme.CreateButton(
                    $"Btn: {value}",
                    row,
                    value.ToString(),
                    () => Type(value),
                    KeyHeight,
                    KeyWidth,
                    13f);

                var text = button.GetComponentInChildren<TMP_Text>();
                var isLetter = value is >= 'a' and <= 'z';

                _keys.Add(new Key { Label = text, Value = value, IsLetter = isLetter });
            }
        }

        void BuildActionRow()
        {
            var row = _theme.CreateRow("Row: Actions", transform, KeyHeight, KeySpacing);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;

            _shiftButton = _theme.CreateButton("Btn: Shift", row, "ABC", ToggleShift, KeyHeight, 58f, 12f);
            _shiftLabel = _shiftButton.GetComponentInChildren<TMP_Text>();

            _theme.CreateButton("Btn: Space", row, "Space", () => Type(' '), KeyHeight, 150f, 12f);
            _theme.CreateButton("Btn: Del", row, "Del", Backspace, KeyHeight, 54f, 12f);
            _theme.CreateButton("Btn: Clear", row, "Clear", Clear, KeyHeight, 58f, 12f);
        }

        //
        // Editing

        void Type(char character)
        {
            if (_text.Length >= MaxLength)
            {
                return;
            }

            _text += _shift && character is >= 'a' and <= 'z'
                ? char.ToUpperInvariant(character)
                : character;
            Refresh();
        }

        void Backspace()
        {
            if (_text.Length > 0)
            {
                _text = _text.Substring(0, _text.Length - 1);
                Refresh();
            }
        }

        void Clear()
        {
            _text = string.Empty;
            Refresh();
        }

        void ToggleShift()
        {
            _shift = !_shift;
            Refresh();
        }

        void Done()
        {
            var callback = _onDone;
            _onDone = null;
            gameObject.SetActive(false);
            callback?.Invoke(_text);
        }

        void Cancel()
        {
            var callback = _onDone;
            _onDone = null;
            gameObject.SetActive(false);
            callback?.Invoke(_initialText);
        }

        void Refresh()
        {
            if (_display)
            {
                _display.text = _text + "|";
            }

            foreach (var key in _keys)
            {
                if (!key.IsLetter || !key.Label)
                {
                    continue;
                }

                key.Label.text = _shift
                    ? char.ToUpperInvariant(key.Value).ToString()
                    : key.Value.ToString();
            }

            if (_shiftLabel)
            {
                _shiftLabel.text = _shift ? "abc" : "ABC";
            }

            if (_shiftButton && _shiftButton.targetGraphic)
            {
                _shiftButton.targetGraphic.color = _shift
                    ? new Color(0.45f, 0.75f, 1f)
                    : Color.white;
            }
        }
    }
}
