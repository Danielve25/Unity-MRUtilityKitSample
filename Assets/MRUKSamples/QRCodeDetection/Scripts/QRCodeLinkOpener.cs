// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.MRUtilityKit;
using Meta.XR.Samples;

using System;
using System.Collections.Generic;

using UnityEngine;

namespace Meta.XR.MRUtilityKitSamples.QRCodeDetection
{
    /// <summary>
    /// Opens the link contained in a QR code's payload when the user presses the A button.
    /// </summary>
    /// <remarks>
    /// Add this component next to <see cref="QRCode"/> on the QR code prefab. When the payload is
    /// an http or https link, the QR panel shows a hint and the link is opened only after the user
    /// presses A on the right controller. If several link QR codes are tracked at once, the one
    /// closest to the center of the view is opened.
    /// </remarks>
    [MetaCodeSample("MRUKSample-QRCodeDetection")]
    public sealed class QRCodeLinkOpener : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Hint added to the QR panel when the payload is a link.")]
        string _hint = "Press A to open link";

        [SerializeField]
        [Tooltip("Maximum distance in meters from the user. 0 disables the limit.")]
        float _maxDistance = 5f;

        static readonly List<QRCodeLinkOpener> s_instances = new();

        MRUKTrackable _trackable;
        string _url;

        /// <summary>
        /// True when the last payload passed to <see cref="SetPayload"/> is an http or https link.
        /// </summary>
        public bool HasLink => !string.IsNullOrEmpty(_url);

        /// <summary>
        /// Text shown on the QR panel when the payload is a link.
        /// </summary>
        public string Hint => _hint;

        /// <summary>
        /// Checks whether <paramref name="payload"/> is a link and stores it for later.
        /// </summary>
        /// <param name="payload">The QR code's payload text, or null when it has none.</param>
        /// <param name="trackable">The tracked QR code.</param>
        public void SetPayload(string payload, MRUKTrackable trackable)
        {
            _trackable = trackable;
            _url = TryGetLink(payload, out var url) ? url : null;
        }

        //
        // MonoBehaviour messages

        void OnEnable() => s_instances.Add(this);

        void OnDisable() => s_instances.Remove(this);

        void Update()
        {
            if (!HasLink || _trackable is not { IsTracked: true })
            {
                return;
            }

            if (!OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.RTouch))
            {
                return;
            }

            // Several QR codes can be tracked at once; only the one nearest the view center opens.
            if (FindBestLink() != this)
            {
                return;
            }

            Application.OpenURL(_url);
        }

        //
        // Private implementation

        static QRCodeLinkOpener FindBestLink()
        {
            var camera = Camera.main;
            QRCodeLinkOpener best = null;
            var bestScore = float.MinValue;

            foreach (var instance in s_instances)
            {
                if (!instance.HasLink || instance._trackable is not { IsTracked: true })
                {
                    continue;
                }

                var position = instance.transform.position;
                var score = 0f;

                if (camera)
                {
                    var toCode = position - camera.transform.position;
                    var distance = toCode.magnitude;
                    if (instance._maxDistance > 0f && distance > instance._maxDistance)
                    {
                        continue;
                    }

                    // Prefer the code closest to the center of the view.
                    var facing = Vector3.Dot(camera.transform.forward, toCode.normalized);
                    if (facing <= 0f)
                    {
                        continue;
                    }

                    score = facing - distance * 0.01f;
                }
                else
                {
                    score = -position.sqrMagnitude;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = instance;
                }
            }

            return best;
        }

        static bool TryGetLink(string payload, out string url)
        {
            url = null;

            if (string.IsNullOrWhiteSpace(payload))
            {
                return false;
            }

            var text = payload.Trim();
            if (!text.Contains("://") && text.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            {
                text = "https://" + text;
            }

            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            url = uri.AbsoluteUri;
            return true;
        }
    }
}
