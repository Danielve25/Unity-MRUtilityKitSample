// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;

using System;
using System.Collections;
using System.Collections.Generic;

using TMPro;

using UnityEngine;
using UnityEngine.UI;


namespace Meta.XR.MRUtilityKitSamples.QRCodeDetection
{
    [MetaCodeSample("MRUKSample-QRCodeDetection")]
    class QRCodeSampleUI : MonoBehaviour
    {
        //
        // Public interface

        public void Log(object log, LogType type = LogType.Log)
        {
            if (_logLines++ > 0)
            {
                _logBuilder.Append('\n');
            }

            _logBuilder.Append(_logLines);

            string c = null;
            switch (type)
            {
                case LogType.Error:
                case LogType.Assert:
                case LogType.Exception:
                    c = "<color=red>";
                    break;
                case LogType.Warning:
                    c = "<color=yellow>";
                    break;
            }

            _logBuilder.Append($"{c} | {log}");

            if (c is not null)
            {
                _logBuilder.Append("</color>");
            }

            Debug.LogFormat(
                logType: type,
                logOptions: LogOption.None,
                context: this,
                format: "{0}: {1}", nameof(QRCodeSampleUI), log
            );
        }


        //
        // Serialized fields

        [Header("Config")]
        [SerializeField, Range(0f, 7f)]
        float _updateIntervalSeconds = 0.5f;

        [Header("Scene References")]
        [SerializeField]
        Image _icoTrackingSupported;
        [SerializeField]
        Image _icoTrackingNotSupported;

        [SerializeField]
        Image _icoHasPermissions;
        [SerializeField]
        Image _icoNoPermissions;
        [SerializeField]
        Button _btnRequestPermissions;

        [SerializeField]
        Toggle _togTrackingEnabled;

        [SerializeField]
        TMP_Text _txtNumActive;

        [SerializeField]
        TMP_Text _txtLogs;

        // non-serialized fields

        readonly System.Text.StringBuilder _logBuilder = new();

        readonly List<GameObject> _mainContent = new();

        QRCodeUiTheme _theme;
        QRCodeModelPanel _modelPanel;
        QRCodeTextKeyboard _keyboard;
        Transform _panelHost;

        int _logLines;


        //
        // Runtime panels

        void Start()
        {
            BuildRuntimePanels();
        }

        void BuildRuntimePanels()
        {
            if (!_txtLogs || !_btnRequestPermissions)
            {
                return;
            }

            _theme = CreateTheme();

            var graphic = _btnRequestPermissions.targetGraphic;
            var canvas = graphic ? graphic.canvas : GetComponentInChildren<Canvas>();
            _panelHost = canvas ? canvas.transform : transform;

            // Remember the authored content so the custom model panel can take over the
            // canvas without touching the prefab.
            _mainContent.Clear();
            foreach (Transform child in _panelHost)
            {
                _mainContent.Add(child.gameObject);
            }

            var row = _btnRequestPermissions.transform.parent;
            var controls = row ? row.parent : null;

            if (controls)
            {
                var button = _theme.CreateButton(
                    "Btn: CustomModels",
                    controls,
                    "Custom 3D models",
                    OpenCustomModels,
                    30f);

                ((RectTransform)button.transform).sizeDelta = new Vector2(0f, 30f);
            }
        }

        QRCodeUiTheme CreateTheme()
        {
            var panelImage = _txtLogs.transform.parent
                ? _txtLogs.transform.parent.GetComponent<Image>()
                : null;

            var buttonImage = _btnRequestPermissions.targetGraphic as Image;
            var buttonSprite = buttonImage ? buttonImage.sprite : null;

            return new QRCodeUiTheme(
                _txtLogs.font,
                panelImage ? panelImage.sprite : null,
                buttonSprite,
                _btnRequestPermissions.colors);
        }

        void OpenCustomModels()
        {
            if (!_modelPanel)
            {
                BuildPanels();
            }

            if (!_modelPanel)
            {
                return;
            }

            if (_keyboard)
            {
                _keyboard.gameObject.SetActive(false);
            }

            SetMainContentActive(false);
            _modelPanel.Show();
        }

        void BuildPanels()
        {
            if (!_panelHost || _theme == null)
            {
                return;
            }

            var panel = QRCodeUiTheme.CreateRect("Panel: CustomModels", _panelHost);
            _modelPanel = panel.gameObject.AddComponent<QRCodeModelPanel>();
            _modelPanel.Initialize(this, _theme, OpenKeyboard, ClosePanels);
            panel.gameObject.SetActive(false);

            var keyboard = QRCodeUiTheme.CreateRect("Panel: Keyboard", _panelHost);
            _keyboard = keyboard.gameObject.AddComponent<QRCodeTextKeyboard>();
            _keyboard.Initialize(_theme);
        }

        void OpenKeyboard(string initialText, Action<string> onDone)
        {
            if (!_keyboard)
            {
                return;
            }

            if (_modelPanel)
            {
                _modelPanel.gameObject.SetActive(false);
            }

            _keyboard.Show(initialText, onDone);
        }

        void ClosePanels()
        {
            if (_modelPanel)
            {
                _modelPanel.gameObject.SetActive(false);
            }

            if (_keyboard)
            {
                _keyboard.gameObject.SetActive(false);
            }

            SetMainContentActive(true);
        }

        void SetMainContentActive(bool active)
        {
            foreach (var go in _mainContent)
            {
                if (go)
                {
                    go.SetActive(active);
                }
            }

            if (active && _panelHost is RectTransform host)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(host);
            }
        }


        //
        // UnityEvent listeners

        public void Tog_TrackingEnabled(bool value)
        {
            Log($"{nameof(Tog_TrackingEnabled)}({value})");

            QRCodeManager.TrackingEnabled = value;
        }

        public void Btn_RequestPermissions()
        {
            Log(nameof(Btn_RequestPermissions));

            QRCodeManager.RequestRequiredPermissions(hasPerms =>
            {
                _icoHasPermissions.enabled = hasPerms;
                _icoNoPermissions.enabled = !hasPerms;
            });
        }


        //
        // private impl.

        void OnValidate()
        {
            var raycaster = GetComponentInChildren<OVRRaycaster>();
            if (raycaster && !raycaster.pointer)
            {
                raycaster.pointer = GameObject.Find("RightHandAnchor");
            }
        }

        void UpdateUI()
        {
            // QRCodeTrackingSupported?
            bool isSupported = QRCodeManager.IsSupported;
            _icoTrackingSupported.enabled = isSupported;
            _icoTrackingNotSupported.enabled = !isSupported;

            // HasPermissions?
            bool hasPerms = QRCodeManager.HasPermissions;
            _icoHasPermissions.enabled = hasPerms;
            _icoNoPermissions.enabled = !hasPerms;

            // QRCodeTrackingEnabled?
            bool trackingEnabled = QRCodeManager.TrackingEnabled;
            _togTrackingEnabled.SetIsOnWithoutNotify(trackingEnabled);

            // # Active MRUKTrackers:
            int nActive = QRCodeManager.ActiveTrackedCount;
            _txtNumActive.text = $"{nActive}";

            // Info Panel - Logs
            _txtLogs.SetText(_logBuilder);
            _txtLogs.pageToDisplay = _txtLogs.textInfo?.pageCount ?? 1;
        }

        void OnEnable()
        {
            UpdateUI();

            _ = StartCoroutine(coroutine());

            return;

            IEnumerator coroutine()
            {
                var interval = new WaitForSecondsRealtime(_updateIntervalSeconds);
                var lateUpdate = new WaitForEndOfFrame();
                while (this)
                {
                    yield return interval;
                    yield return lateUpdate;
                    UpdateUI();
                }
            }
        }

    } // end class QRCodeSampleUI
}
