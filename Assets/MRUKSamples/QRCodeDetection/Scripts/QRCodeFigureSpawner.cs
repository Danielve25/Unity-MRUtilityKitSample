// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.MRUtilityKit;
using Meta.XR.Samples;

using System;
using System.Collections.Generic;

using UnityEngine;

namespace Meta.XR.MRUtilityKitSamples.QRCodeDetection
{
    /// <summary>
    /// Displays a different 3D figure for each detected QR code, chosen by the code's payload.
    /// </summary>
    /// <remarks>
    /// Add this component next to <see cref="QRCode"/> on the QR code prefab. When a QR code is
    /// detected, its payload text is compared against the inspector rules or, when none are set,
    /// against <see cref="QRCodeFigureCatalog.Entries"/> in order, and the first match is spawned
    /// as a child of this transform, at the center of the QR code's plane.
    /// A rule can spawn a prefab or one of the built-in primitives, so the sample works without
    /// any extra art assets.
    /// </remarks>
    [MetaCodeSample("MRUKSample-QRCodeDetection")]
    public sealed class QRCodeFigureSpawner : MonoBehaviour
    {
        public enum MatchMode
        {
            /// <summary>The payload must equal the rule text.</summary>
            Exact,
            /// <summary>The payload must contain the rule text. Useful for URLs.</summary>
            Contains,
            /// <summary>The payload must start with the rule text.</summary>
            StartsWith,
        }

        public enum FigureShape
        {
            None,
            Cube,
            Sphere,
            Cylinder,
            Capsule,
            Cone,
            Pyramid,
        }

        [Serializable]
        public sealed class FigureRule
        {
            [Tooltip("Text to look for in the QR code payload (for example \"cube\" or a URL fragment).")]
            public string payload;

            [Tooltip("How the payload is compared against the text above.")]
            public MatchMode matchMode = MatchMode.Exact;

            [Tooltip("Optional prefab to spawn instead of a primitive. When set, Size scales the prefab (1 = authored size).")]
            public GameObject prefab;

            [Tooltip("Primitive to spawn when no prefab is assigned.")]
            public FigureShape shape = FigureShape.Cube;

            [Tooltip("Tint of the built-in primitive. Prefabs keep their own materials.")]
            public Color color = Color.white;

            [Tooltip("Uniform scale in meters. 0.06 = 6 cm.")]
            [Min(0.001f)]
            public float size = 0.06f;

            [Tooltip("Offset from the QR code center, in trackable-local space. Z points out of the code.")]
            public Vector3 offset = new(0f, 0f, 0.06f);

            [Tooltip("Rotation of the figure. (90, 0, 0) stands the figure up on the QR code.")]
            public Vector3 eulerAngles = new(90f, 0f, 0f);
        }

        //
        // Serialized fields

        [Header("Rules")]
        [SerializeField]
        [Tooltip("Optional override, checked in order; the first match wins. Leave empty to use QRCodeFigureCatalog.")]
        List<FigureRule> _rules = new();

        [SerializeField]
        [Tooltip("Ignore case when comparing the payload.")]
        bool _ignoreCase = true;

        [Header("Fallback")]
        [SerializeField]
        [Tooltip("Show a default figure when no rule matches.")]
        bool _showFallback = true;

        [SerializeField]
        FigureRule _fallback = new()
        {
            shape = FigureShape.Cube,
            color = new Color(0.55f, 0.55f, 0.55f),
            size = 0.05f,
            offset = new Vector3(0f, 0f, 0.05f),
            eulerAngles = new Vector3(90f, 0f, 0f),
        };

        [Header("Rendering")]
        [SerializeField]
        [Tooltip("Material used by the built-in primitives. Their Color is applied per instance.")]
        Material _figureMaterial;

        [Header("Animation")]
        [SerializeField]
        [Tooltip("Degrees per second around the QR code normal. 0 disables the spin.")]
        float _spinDegreesPerSecond = 30f;

        //
        // Non-serialized fields

        static readonly int s_baseColorProperty = Shader.PropertyToID("_BaseColor");
        static readonly int s_colorProperty = Shader.PropertyToID("_Color");

        GameObject _figure;
        MRUKTrackable _trackable;

        //
        // Public interface

        /// <summary>
        /// Spawns the figure that matches <paramref name="payload"/>.
        /// </summary>
        /// <param name="payload">The QR code's payload text, or null when it has none.</param>
        /// <param name="trackable">The tracked QR code, used to center the figure on the code.</param>
        public void Show(string payload, MRUKTrackable trackable)
        {
            Clear();

            var rule = FindRule(payload);
            if (rule == null)
            {
                return;
            }

            var figure = CreateFigure(rule);
            if (!figure)
            {
                return;
            }

            var center = Vector2.zero;
            if (trackable && trackable.PlaneRect is { } rect)
            {
                center = rect.center;
            }

            var t = figure.transform;
            t.SetParent(transform, false);
            t.localPosition = new Vector3(center.x + rule.offset.x, center.y + rule.offset.y, rule.offset.z);
            t.localRotation = Quaternion.Euler(rule.eulerAngles);
            t.localScale = Vector3.one * rule.size;

            _figure = figure;
            _trackable = trackable;
            UpdateVisibility();
        }

        /// <summary>
        /// Removes the currently displayed figure.
        /// </summary>
        public void Clear()
        {
            if (_figure)
            {
                if (Application.isPlaying)
                {
                    Destroy(_figure);
                }
                else
                {
                    DestroyImmediate(_figure);
                }
            }

            _figure = null;
            _trackable = null;
        }

        //
        // MonoBehaviour messages

        void Update()
        {
            UpdateVisibility();

            if (!_figure || !_figure.activeSelf || _spinDegreesPerSecond == 0f)
            {
                return;
            }

            // Spin around the QR code normal, through the figure's own position.
            _figure.transform.Rotate(transform.forward, _spinDegreesPerSecond * Time.deltaTime, Space.World);
        }

        //
        // Private implementation

        void UpdateVisibility()
        {
            if (!_figure)
            {
                return;
            }

            // MRUK keeps the trackable (and this prefab) alive while the QR code is out of
            // view, so hide the figure whenever the code is not currently tracked.
            var isTracked = _trackable && _trackable.IsTracked;
            if (_figure.activeSelf != isTracked)
            {
                _figure.SetActive(isTracked);
            }
        }

        FigureRule FindRule(string payload)
        {
            var rules = _rules is { Count: > 0 } ? _rules : CreateDefaultRules();

            if (!string.IsNullOrWhiteSpace(payload))
            {
                foreach (var rule in rules)
                {
                    if (rule == null || string.IsNullOrWhiteSpace(rule.payload))
                    {
                        continue;
                    }

                    if (Matches(payload, rule))
                    {
                        return rule;
                    }
                }
            }

            return _showFallback ? _fallback : null;
        }

        bool Matches(string payload, FigureRule rule)
        {
            var comparison = _ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var text = payload.Trim();
            var pattern = rule.payload.Trim();

            return rule.matchMode switch
            {
                MatchMode.Exact => string.Equals(text, pattern, comparison),
                MatchMode.StartsWith => text.StartsWith(pattern, comparison),
                _ => text.IndexOf(pattern, comparison) >= 0,
            };
        }

        GameObject CreateFigure(FigureRule rule)
        {
            if (rule.prefab)
            {
                return Instantiate(rule.prefab);
            }

            var figure = CreatePrimitive(rule.shape);
            if (!figure)
            {
                return null;
            }

            // The figures are visual only; a collider would block UI raycasts and physics.
            if (figure.TryGetComponent<Collider>(out var collider))
            {
                Destroy(collider);
            }

            if (_figureMaterial && figure.TryGetComponent<Renderer>(out var renderer))
            {
                renderer.sharedMaterial = _figureMaterial;

                var block = new MaterialPropertyBlock();
                block.SetColor(s_baseColorProperty, rule.color);
                block.SetColor(s_colorProperty, rule.color);
                renderer.SetPropertyBlock(block);
            }

            return figure;
        }

        static GameObject CreatePrimitive(FigureShape shape)
        {
            switch (shape)
            {
                case FigureShape.Cube:
                    return GameObject.CreatePrimitive(PrimitiveType.Cube);
                case FigureShape.Sphere:
                    return GameObject.CreatePrimitive(PrimitiveType.Sphere);
                case FigureShape.Cylinder:
                    return GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                case FigureShape.Capsule:
                    return GameObject.CreatePrimitive(PrimitiveType.Capsule);
                case FigureShape.Cone:
                    return CreateMeshObject(CreateConeMesh(), "QRCodeCone");
                case FigureShape.Pyramid:
                    return CreateMeshObject(CreatePyramidMesh(), "QRCodePyramid");
                default:
                    return null;
            }
        }

        static GameObject CreateMeshObject(Mesh mesh, string name)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>();
            return go;
        }

        static Mesh CreateConeMesh()
        {
            const int segments = 24;

            var vertices = new Vector3[segments + 2];
            vertices[0] = new Vector3(0f, 1f, 0f); // apex
            for (var i = 0; i < segments; ++i)
            {
                var angle = 2f * Mathf.PI * i / segments;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * 0.5f, 0f, Mathf.Sin(angle) * 0.5f);
            }
            vertices[segments + 1] = Vector3.zero; // base center

            var triangles = new int[segments * 6];
            for (var i = 0; i < segments; ++i)
            {
                var current = i + 1;
                var next = (i + 1) % segments + 1;

                var t = i * 6;
                triangles[t + 0] = 0;
                triangles[t + 1] = next;
                triangles[t + 2] = current;
                triangles[t + 3] = segments + 1;
                triangles[t + 4] = current;
                triangles[t + 5] = next;
            }

            return BuildMesh("QRCodeCone", vertices, triangles);
        }

        static Mesh CreatePyramidMesh()
        {
            var vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3(0.5f, 0f, -0.5f),
                new Vector3(0.5f, 0f, 0.5f),
                new Vector3(-0.5f, 0f, 0.5f),
                new Vector3(0f, 1f, 0f),
            };

            var triangles = new[]
            {
                0, 4, 1,
                1, 4, 2,
                2, 4, 3,
                3, 4, 0,
                0, 1, 2,
                0, 2, 3,
            };

            return BuildMesh("QRCodePyramid", vertices, triangles);
        }

        static Mesh BuildMesh(string name, Vector3[] vertices, int[] triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static List<FigureRule> CreateDefaultRules()
        {
            var rules = new List<FigureRule>();

            foreach (var entry in QRCodeFigureCatalog.Entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Payload))
                {
                    continue;
                }

                rules.Add(new FigureRule
                {
                    payload = entry.Payload,
                    matchMode = MatchMode.Exact,
                    shape = entry.Shape,
                    color = entry.Color,
                });
            }

            return rules;
        }
    }
}
