// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;

using System;

using TMPro;

using UnityEngine;
using UnityEngine.UI;


namespace Meta.XR.MRUtilityKitSamples.QRCodeDetection
{
    /// <summary>
    /// Panel that lets the user associate a QR code payload with a 3D model imported
    /// on the headset, without using the Unity Inspector.
    /// </summary>
    /// <remarks>
    /// The panel is built at runtime by <see cref="QRCodeSampleUI"/> so it can reuse the
    /// font, sprites and colors of the sample's authored prefab.
    /// </remarks>
    [MetaCodeSample("MRUKSample-QRCodeDetection")]
    sealed class QRCodeModelPanel : MonoBehaviour
    {
        const int PageSize = 3;
        const float PanelWidth = 428f;

        QRCodeSampleUI _sampleUI;
        QRCodeModelLibrary _library;
        QRCodeUiTheme _theme;

        Action _onClose;
        Action<string, Action<string>> _openKeyboard;

        TMP_Text _payloadLabel;
        TMP_Text _fileLabel;
        TMP_Text _sizeLabel;
        TMP_Text _statusLabel;
        TMP_Text _savedHeader;
        TMP_Text _pageLabel;

        RectTransform _list;
        Button _importButton;
        Button _previousButton;
        Button _nextButton;
        GameObject _paginationRow;

        string _payload = string.Empty;
        string _pickedPath;
        float _pendingSize = QRCodeModelLibrary.DefaultSize;
        bool _picking;
        int _page;

        internal void Initialize(
            QRCodeSampleUI sampleUI,
            QRCodeUiTheme theme,
            Action<string, Action<string>> openKeyboard,
            Action onClose)
        {
            _sampleUI = sampleUI;
            _theme = theme;
            _openKeyboard = openKeyboard;
            _onClose = onClose;
            _library = QRCodeModelLibrary.Instance;

            Build();

            _library.Changed += RebuildList;
            _library.PreloadAll();
            RefreshPayload();
        }

        void OnDestroy()
        {
            if (_library)
            {
                _library.Changed -= RebuildList;
            }
        }

        /// <summary>
        /// Shows the panel and refreshes its content.
        /// </summary>
        public void Show()
        {
            gameObject.SetActive(true);
            RefreshPayload();
            RebuildList();

            if (transform.parent is RectTransform parent)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
            }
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

            background.color = _theme.PanelColor;

            var layout = gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 10, 10);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.UpperLeft;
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

            BuildHeader();

            var hint = _theme.CreateText("Txt: Hint", transform, 11f, _theme.HintColor, TextAlignmentOptions.TopLeft);
            hint.enableWordWrapping = true;
            hint.text = "Write the QR text, import a .glb from the headset, then save.";
            QRCodeUiTheme.AddLayout(hint.gameObject, 28f);

            var label = _theme.CreateText("Txt: Payload Label", transform, 11f, _theme.LabelColor, TextAlignmentOptions.Left);
            label.text = "QR text";
            QRCodeUiTheme.AddLayout(label.gameObject, 18f);

            BuildPayloadRow();
            BuildImportRow();
            BuildSizeRow();

            _theme.CreateButton("Btn: Save", transform, "Save mapping", Save, 34f);

            _statusLabel = _theme.CreateText("Txt: Status", transform, 11f, _theme.HintColor, TextAlignmentOptions.TopLeft);
            _statusLabel.enableWordWrapping = true;
            _statusLabel.text = "Pick a model to add it to the QR code list.";
            QRCodeUiTheme.AddLayout(_statusLabel.gameObject, 30f);

            _savedHeader = _theme.CreateText("Txt: Saved", transform, 12f, Color.white, TextAlignmentOptions.Left);
            _savedHeader.fontStyle = FontStyles.Bold;
            _savedHeader.text = "Saved models (0)";
            QRCodeUiTheme.AddLayout(_savedHeader.gameObject, 20f);

            _list = QRCodeUiTheme.CreateRect("List: Models", transform);
            var listLayout = _list.gameObject.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 4f;
            listLayout.childAlignment = TextAnchor.UpperLeft;
            listLayout.childControlWidth = true;
            listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;
            listLayout.childScaleWidth = false;
            listLayout.childScaleHeight = false;

            BuildPaginationRow();
        }

        void BuildHeader()
        {
            var row = _theme.CreateRow("Row: Header", transform, 24f);

            var title = _theme.CreateText("Txt: Title", row, 16f, Color.white, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.text = "Custom 3D Models";
            QRCodeUiTheme.MakeFlexible(title.gameObject);

            _theme.CreateButton("Btn: Close", row, "X", () => _onClose?.Invoke(), 22f, 26f);
        }

        void BuildPayloadRow()
        {
            var row = _theme.CreateRow("Row: Payload", transform, 30f);

            var field = _theme.CreateField("Field: Payload", row);
            QRCodeUiTheme.MakeFlexible(field.gameObject);
            QRCodeUiTheme.AddLayout(field.gameObject, 30f);

            _payloadLabel = _theme.CreateFieldLabel("Txt: Payload", field.transform);
            _payloadLabel.overflowMode = TextOverflowModes.Ellipsis;

            _theme.CreateButton("Btn: Edit", row, "Edit", EditPayload, 30f, 44f, 12f);
        }

        void BuildImportRow()
        {
            var row = _theme.CreateRow("Row: Import", transform, 32f);

            _importButton = _theme.CreateButton("Btn: Import", row, "Import .glb", Import, 32f, 104f, 12f);

            _fileLabel = _theme.CreateText("Txt: File", row, 11f, _theme.HintColor, TextAlignmentOptions.Left);
            _fileLabel.overflowMode = TextOverflowModes.Ellipsis;
            _fileLabel.text = "No model selected";
            QRCodeUiTheme.MakeFlexible(_fileLabel.gameObject);
        }

        void BuildSizeRow()
        {
            var row = _theme.CreateRow("Row: Size", transform, 28f);

            var label = _theme.CreateText("Txt: Size Label", row, 11f, _theme.LabelColor, TextAlignmentOptions.Left);
            label.text = "Size";
            QRCodeUiTheme.AddLayout(label.gameObject, 28f, 32f);

            _theme.CreateButton("Btn: Size Down", row, "-", () => ChangeSize(-0.01f), 26f, 28f);
            _theme.CreateButton("Btn: Size Up", row, "+", () => ChangeSize(0.01f), 26f, 28f);

            _sizeLabel = _theme.CreateText("Txt: Size Value", row, 12f, Color.white, TextAlignmentOptions.Center);
            QRCodeUiTheme.AddLayout(_sizeLabel.gameObject, 26f, 58f);
            UpdateSizeLabel();
        }

        void BuildPaginationRow()
        {
            var row = _theme.CreateRow("Row: Pages", transform, 26f);
            _paginationRow = row.gameObject;

            _previousButton = _theme.CreateButton("Btn: Previous", row, "<", () => Page(-1), 24f, 34f);
            _pageLabel = _theme.CreateText("Txt: Page", row, 11f, _theme.HintColor, TextAlignmentOptions.Center);
            QRCodeUiTheme.MakeFlexible(_pageLabel.gameObject);
            _nextButton = _theme.CreateButton("Btn: Next", row, ">", () => Page(1), 24f, 34f);

            _paginationRow.SetActive(false);
        }

        //
        // Actions

        void EditPayload()
        {
            gameObject.SetActive(false);

            _openKeyboard?.Invoke(_payload, text =>
            {
                if (!this)
                {
                    return;
                }

                if (text != null)
                {
                    _payload = text.Trim();
                    _pickedPath = null;
                    SetStatus("Text updated.", false);
                }

                Show();
            });
        }

        void Import()
        {
            if (_picking)
            {
                return;
            }

            if (!QRCodeModelPicker.IsSupported)
            {
                SetStatus("The file picker is only available in the Android build.", true);
                return;
            }

            _picking = true;
            if (_importButton)
            {
                _importButton.interactable = false;
            }

            SetStatus("Opening the file picker...", false);

            _library.PickModel(OnPicked);
        }

        void OnPicked(string path)
        {
            if (!this)
            {
                return;
            }

            _picking = false;
            if (_importButton)
            {
                _importButton.interactable = true;
            }

            if (string.IsNullOrEmpty(path))
            {
                SetStatus("No model was selected.", true);
                UpdateFileLabel();
                return;
            }

            _pickedPath = path;
            UpdateFileLabel();
            SetStatus("Model selected. Write the QR text and press Save mapping.", false);
        }

        void Save()
        {
            var payload = _payload?.Trim();
            if (string.IsNullOrEmpty(payload))
            {
                SetStatus("Write the text that will go in the QR code first.", true);
                return;
            }

            if (!string.IsNullOrEmpty(_pickedPath))
            {
                if (!_library.AddModel(payload, _pickedPath, _pendingSize, out var error))
                {
                    SetStatus(error, true);
                    return;
                }

                _payload = payload;
                _pickedPath = null;
                _page = 0;

                UpdateFileLabel();
                _sampleUI?.Log($"Saved 3D model for \"{payload}\" ({_pendingSize * 100f:0} cm).");
                SetStatus($"Saved. A QR code with \"{payload}\" now shows the model.", false);
                return;
            }

            if (_library.TryGetEntry(payload, true, out var entry))
            {
                _library.UpdateSize(entry, _pendingSize);
                _sampleUI?.Log($"Updated \"{payload}\" to {_pendingSize * 100f:0} cm.");
                SetStatus("Size updated.", false);
                return;
            }

            SetStatus("Press Import .glb and choose a model first.", true);
        }

        void ChangeSize(float delta)
        {
            _pendingSize = Mathf.Clamp(
                Mathf.Round((_pendingSize + delta) * 100f) / 100f,
                QRCodeModelLibrary.MinSize,
                QRCodeModelLibrary.MaxSize);
            UpdateSizeLabel();
            SetStatus(string.Empty, false);
        }

        void Page(int delta)
        {
            _page += delta;
            RebuildList();
        }

        //
        // Content

        void RefreshPayload()
        {
            if (_payloadLabel)
            {
                _payloadLabel.text = string.IsNullOrEmpty(_payload) ? "Write QR text..." : _payload;
                _payloadLabel.color = string.IsNullOrEmpty(_payload) ? _theme.HintColor : Color.white;
            }

            if (_library.TryGetEntry(_payload, true, out var entry))
            {
                _pendingSize = entry.size;
                UpdateSizeLabel();
            }

            UpdateFileLabel();
        }

        void UpdateFileLabel()
        {
            if (!_fileLabel)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_pickedPath))
            {
                _fileLabel.text = $"Selected: {System.IO.Path.GetFileName(_pickedPath)}";
                _fileLabel.color = _theme.ValueColor;
                return;
            }

            if (_library.TryGetEntry(_payload, true, out var entry))
            {
                _fileLabel.text = $"Saved: {entry.displayName} ({entry.Status})";
                _fileLabel.color = _theme.HintColor;
                return;
            }

            _fileLabel.text = "No model selected";
            _fileLabel.color = _theme.HintColor;
        }

        void UpdateSizeLabel()
        {
            if (_sizeLabel)
            {
                _sizeLabel.text = $"{_pendingSize * 100f:0} cm";
            }
        }

        void SetStatus(string message, bool error)
        {
            if (!_statusLabel)
            {
                return;
            }

            _statusLabel.text = message;
            _statusLabel.color = error ? _theme.ErrorColor : _theme.GoodColor;
            RefreshLayout();
        }

        void RebuildList()
        {
            if (!_list)
            {
                return;
            }

            for (var i = _list.childCount - 1; i >= 0; --i)
            {
                var child = _list.GetChild(i);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }

            var entries = _library.Entries;
            var pageCount = Mathf.Max(1, Mathf.CeilToInt(entries.Count / (float)PageSize));
            _page = Mathf.Clamp(_page, 0, pageCount - 1);

            _savedHeader.text = $"Saved models ({entries.Count})";

            if (entries.Count == 0)
            {
                var empty = _theme.CreateText("Txt: Empty", _list, 11f, _theme.HintColor, TextAlignmentOptions.Left);
                empty.text = "No models saved yet.";
                QRCodeUiTheme.AddLayout(empty.gameObject, 20f);
            }
            else
            {
                var start = _page * PageSize;
                var end = Mathf.Min(start + PageSize, entries.Count);

                for (var i = start; i < end; ++i)
                {
                    BuildModelRow(entries[i]);
                }
            }

            if (_paginationRow)
            {
                _paginationRow.SetActive(pageCount > 1);
            }

            if (_pageLabel)
            {
                _pageLabel.text = $"{_page + 1} / {pageCount}";
            }

            if (_previousButton)
            {
                _previousButton.interactable = _page > 0;
            }

            if (_nextButton)
            {
                _nextButton.interactable = _page + 1 < pageCount;
            }

            UpdateFileLabel();
            RefreshLayout();
        }

        void BuildModelRow(QRCodeModelLibrary.ModelEntry entry)
        {
            var row = _theme.CreateRow($"Row: {entry.payload}", _list, 24f);

            var label = _theme.CreateText("Txt: Payload", row, 11f, Color.white, TextAlignmentOptions.Left);
            label.text = entry.payload;
            label.overflowMode = TextOverflowModes.Ellipsis;
            QRCodeUiTheme.MakeFlexible(label.gameObject);

            var size = _theme.CreateText("Txt: Size", row, 11f, _theme.HintColor, TextAlignmentOptions.Right);
            size.text = $"{entry.size * 100f:0} cm";
            QRCodeUiTheme.AddLayout(size.gameObject, 24f, 42f);

            _theme.CreateButton("Btn: Delete", row, "X", () =>
            {
                var payload = entry.payload;
                if (_library.Remove(entry))
                {
                    _sampleUI?.Log($"Deleted the model for \"{payload}\".");
                    SetStatus($"Deleted \"{payload}\".", false);
                }
            }, 22f, 26f);
        }

        void RefreshLayout()
        {
            if (!this)
            {
                return;
            }

            if (isActiveAndEnabled)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
            }

            if (transform.parent is RectTransform parent)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
            }
        }
    }
}
