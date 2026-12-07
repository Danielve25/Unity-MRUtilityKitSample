// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.MRUtilityKit;
using Meta.XR.Samples;

using System;
using System.Collections;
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
    /// A rule can spawn a prefab, one of the built-in primitives, a single picture or a gallery
    /// of pictures, so the sample works without any extra art assets. Assign your own pictures to
    /// <see cref="FigureRule.image"/> or to the spawner's Image and Gallery lists; the reserved QR
    /// words are "image", "imagen", "galeria de imagenes" and "gallery".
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
            /// <summary>A flat picture, from the rule's image or the spawner's default image.</summary>
            Image,
            /// <summary>A grid of pictures, from the spawner's gallery list.</summary>
            Gallery,
        }

        enum FigureLayout
        {
            None,
            Image,
            Gallery,
        }

        [Serializable]
        public sealed class FigureRule
        {
            [Tooltip("Text to look for in the QR code payload (for example \"cube\" or a URL fragment).")]
            public string payload;

            [Tooltip("How the payload is compared against the text above.")]
            public MatchMode matchMode = MatchMode.Exact;

            [Tooltip("Optional picture (PNG/JPG texture). When set, it is shown instead of the prefab or primitive.")]
            public Texture2D image;

            [Tooltip("Optional prefab to spawn instead of a primitive. When set, Size scales the prefab (1 = authored size).")]
            public GameObject prefab;

            [Tooltip("Primitive to spawn when no prefab or image is assigned.")]
            public FigureShape shape = FigureShape.Cube;

            [Tooltip("Tint of the built-in primitive. Prefabs keep their own materials.")]
            public Color color = Color.white;

            [Tooltip("Size in meters. Uniform for figures; for images it is the longest side. 0.06 = 6 cm.")]
            [Min(0.001f)]
            public float size = 0.06f;

            [Tooltip("Offset from the QR code center, in trackable-local space. Z points out of the code.")]
            public Vector3 offset = new(0f, 0f, 0.06f);

            [Tooltip("Rotation of the figure. (90, 0, 0) stands the figure up on the QR code; images lie flat on it with (0, 180, 0).")]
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

        [Header("Image")]
        [SerializeField]
        [Tooltip("Picture shown when the QR code says \"image\" (or \"imagen\"). Drag any PNG/JPG texture here.")]
        Texture2D _image;

        [SerializeField]
        [Tooltip("Optional material template for pictures. An unlit, double-sided material is used when empty.")]
        Material _imageMaterial;

        [Header("Gallery")]
        [SerializeField]
        [Tooltip("Pictures shown when the QR code says \"galeria de imagenes\" (or \"gallery\"). Order is left to right, top to bottom.")]
        List<Texture2D> _gallery = new();

        [SerializeField]
        [Min(1)]
        [Tooltip("Number of pictures per row in the gallery.")]
        int _galleryColumns = 3;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Gap between gallery pictures in meters.")]
        float _gallerySpacing = 0.015f;

        [Header("Animation")]
        [SerializeField]
        [Tooltip("Degrees per second around the QR code normal. 0 disables the spin.")]
        float _spinDegreesPerSecond = 30f;

        //
        // Non-serialized fields

        static readonly int s_baseColorProperty = Shader.PropertyToID("_BaseColor");
        static readonly int s_colorProperty = Shader.PropertyToID("_Color");
        static readonly int s_baseMapProperty = Shader.PropertyToID("_BaseMap");
        static readonly int s_mainTexProperty = Shader.PropertyToID("_MainTex");
        static readonly int s_cullProperty = Shader.PropertyToID("_Cull");
        static readonly int s_surfaceProperty = Shader.PropertyToID("_Surface");

        static Texture2D s_placeholderTexture;
        static bool s_loggedMissingImage;
        static bool s_loggedMissingGallery;

        readonly List<Material> _imageMaterialInstances = new();

        GameObject _figure;
        MRUKTrackable _trackable;
        bool _figureIsImage;

        //
        // Public interface

        /// <summary>
        /// Picture shown for image rules that have no picture of their own.
        /// Assign it in the Inspector (recommended) or before QR codes are detected.
        /// </summary>
        public Texture2D Image
        {
            get => _image;
            set => _image = value;
        }

        /// <summary>
        /// Spawns the figure that matches <paramref name="payload"/>.
        /// </summary>
        /// <param name="payload">The QR code's payload text, or null when it has none.</param>
        /// <param name="trackable">The tracked QR code, used to center the figure on the code.</param>
        public void Show(string payload, MRUKTrackable trackable)
        {
            Clear();

            if (TryShowModel(payload, trackable))
            {
                return;
            }

            var rule = FindRule(payload);
            if (rule == null)
            {
                return;
            }

            var figure = CreateFigure(rule, out var figureLayout, out var imageAspect);
            if (!figure)
            {
                return;
            }

            PlaceFigure(figure, trackable, rule, figureLayout, imageAspect);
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
            _figureIsImage = false;

            foreach (var material in _imageMaterialInstances)
            {
                if (!material)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(material);
                }
                else
                {
                    DestroyImmediate(material);
                }
            }

            _imageMaterialInstances.Clear();
        }

        //
        // MonoBehaviour messages

        void Update()
        {
            UpdateVisibility();

            if (!_figure || !_figure.activeSelf || _figureIsImage || _spinDegreesPerSecond == 0f)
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

        bool TryShowModel(string payload, MRUKTrackable trackable)
        {
            if (string.IsNullOrWhiteSpace(payload))
            {
                return false;
            }

            var library = QRCodeModelLibrary.Instance;
            if (!library.TryGetEntry(payload, _ignoreCase, out var entry))
            {
                return false;
            }

            // The model is still being imported; show a placeholder and swap it when ready.
            if (!entry.template)
            {
                library.EnsureLoaded(entry);

                var placeholder = CreatePrimitive(FigureShape.Cube);
                if (!placeholder)
                {
                    return true;
                }

                if (placeholder.TryGetComponent<Collider>(out var collider))
                {
                    Destroy(collider);
                }

                if (_figureMaterial && placeholder.TryGetComponent<Renderer>(out var renderer))
                {
                    renderer.sharedMaterial = _figureMaterial;

                    var block = new MaterialPropertyBlock();
                    var color = new Color(0.3f, 0.55f, 0.9f);
                    block.SetColor(s_baseColorProperty, color);
                    block.SetColor(s_colorProperty, color);
                    renderer.SetPropertyBlock(block);
                }

                PlaceFigure(placeholder, trackable, CreateModelRule(entry, payload), FigureLayout.None, 0f);

                if (!entry.failed)
                {
                    StartCoroutine(ShowWhenLoaded(entry, payload, trackable));
                }

                return true;
            }

            var model = Instantiate(entry.template);
            model.name = $"QRCodeModel[{entry.payload}]";
            PlaceFigure(model, trackable, CreateModelRule(entry, payload), FigureLayout.None, 0f);
            return true;
        }

        static FigureRule CreateModelRule(QRCodeModelLibrary.ModelEntry entry, string payload)
        {
            return new FigureRule
            {
                payload = payload,
                matchMode = MatchMode.Exact,
                size = entry.size,
                offset = new Vector3(0f, 0f, 0.06f),
                eulerAngles = new Vector3(90f, 0f, 0f),
            };
        }

        IEnumerator ShowWhenLoaded(QRCodeModelLibrary.ModelEntry entry, string payload, MRUKTrackable trackable)
        {
            while (entry != null && !entry.template && !entry.failed)
            {
                yield return null;
            }

            if (entry == null || !entry.template || !trackable)
            {
                yield break;
            }

            Show(payload, trackable);
        }

        void PlaceFigure(GameObject figure, MRUKTrackable trackable, FigureRule rule, FigureLayout figureLayout, float imageAspect)
        {
            var center = Vector2.zero;
            if (trackable && trackable.PlaneRect is { } rect)
            {
                center = rect.center;
            }

            // Pictures lie flat over the code (and galleries face out of it) by default; the
            // value below is the rotation new rules get for primitives. Explicit rotations are respected.
            var usesPictures = figureLayout != FigureLayout.None;
            var eulerAngles = usesPictures && rule.eulerAngles == new Vector3(90f, 0f, 0f)
                ? new Vector3(0f, 180f, 0f)
                : rule.eulerAngles;

            var t = figure.transform;
            t.SetParent(transform, false);
            t.localPosition = new Vector3(center.x + rule.offset.x, center.y + rule.offset.y, rule.offset.z);
            t.localRotation = Quaternion.Euler(eulerAngles);

            var scale = figureLayout switch
            {
                FigureLayout.Image => GetImageScale(rule.size, imageAspect),
                FigureLayout.Gallery => Vector3.one,
                _ => Vector3.one * rule.size,
            };

            // Keep a single picture within the detected code bounds when the code is smaller than Size.
            if (figureLayout == FigureLayout.Image && trackable && trackable.PlaneRect is { } imageRect
                && imageRect.width > 0f && imageRect.height > 0f)
            {
                var fit = Mathf.Min(imageRect.width / scale.x, imageRect.height / scale.y);
                if (fit < 1f)
                {
                    scale *= fit;
                }
            }

            t.localScale = scale;

            _figure = figure;
            _trackable = trackable;
            _figureIsImage = usesPictures;
            UpdateVisibility();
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

        GameObject CreateFigure(FigureRule rule, out FigureLayout layout, out float imageAspect)
        {
            layout = FigureLayout.None;
            imageAspect = 0f;

            if (rule.shape == FigureShape.Gallery)
            {
                var gallery = CreateGalleryFigure(rule);
                if (gallery)
                {
                    layout = FigureLayout.Gallery;
                    return gallery;
                }
            }

            if (rule.image || rule.shape == FigureShape.Image)
            {
                var imageFigure = CreateImageFigure(rule.image, out imageAspect);
                if (imageFigure)
                {
                    layout = FigureLayout.Image;
                    return imageFigure;
                }

                imageAspect = 0f;
            }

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

        GameObject CreateGalleryFigure(FigureRule rule)
        {
            var textures = new List<Texture2D>();
            foreach (var texture in _gallery)
            {
                if (texture)
                {
                    textures.Add(texture);
                }
            }

            if (textures.Count == 0)
            {
                textures.Add(_image ? _image : GetPlaceholderTexture());

                if (!s_loggedMissingGallery)
                {
                    s_loggedMissingGallery = true;
                    Debug.LogWarning(
                        $"{nameof(QRCodeFigureSpawner)}: no pictures are assigned for the \"galeria de imagenes\" QR code. " +
                        $"Add textures to the Gallery list of {nameof(QRCodeFigureSpawner)} on the QRCodePrefab.",
                        this);
                }
            }

            var parent = new GameObject("QRCodeGallery");
            var size = Mathf.Max(0.001f, rule.size);
            var columns = Mathf.Clamp(_galleryColumns, 1, textures.Count);
            var rows = Mathf.CeilToInt(textures.Count / (float)columns);
            var spacing = Mathf.Max(0f, _gallerySpacing);

            var scales = new Vector3[textures.Count];
            var cellWidth = 0f;
            var cellHeight = 0f;

            for (var i = 0; i < textures.Count; ++i)
            {
                var texture = textures[i];
                var textureAspect = texture.height > 0 ? (float)texture.width / texture.height : 1f;
                var cellScale = GetImageScale(size, textureAspect);
                scales[i] = cellScale;
                cellWidth = Mathf.Max(cellWidth, cellScale.x);
                cellHeight = Mathf.Max(cellHeight, cellScale.y);
            }

            var totalHeight = rows * cellHeight + (rows - 1) * spacing;

            for (var i = 0; i < textures.Count; ++i)
            {
                var column = i % columns;
                var row = i / columns;
                var itemsInRow = Mathf.Min(columns, textures.Count - row * columns);
                var rowWidth = itemsInRow * cellWidth + (itemsInRow - 1) * spacing;

                var x = rowWidth * -0.5f + cellWidth * 0.5f + column * (cellWidth + spacing);
                var y = totalHeight * 0.5f - cellHeight * 0.5f - row * (cellHeight + spacing);

                var picture = CreateImageQuad(textures[i], "QRCodeGalleryImage", out _);
                picture.transform.SetParent(parent.transform, false);
                picture.transform.localPosition = new Vector3(x, y, 0f);
                picture.transform.localRotation = Quaternion.identity;
                picture.transform.localScale = scales[i];
            }

            return parent;
        }

        GameObject CreateImageFigure(Texture2D texture, out float aspect)
        {
            if (!texture)
            {
                texture = _image;
            }

            if (!texture)
            {
                texture = GetPlaceholderTexture();

                if (!s_loggedMissingImage)
                {
                    s_loggedMissingImage = true;
                    Debug.LogWarning(
                        $"{nameof(QRCodeFigureSpawner)}: no picture is assigned for the \"image\" QR code. " +
                        $"Drag a PNG/JPG texture into the Image field of {nameof(QRCodeFigureSpawner)} " +
                        $"on the QRCodePrefab.",
                        this);
                }
            }

            return CreateImageQuad(texture, "QRCodeImage", out aspect);
        }

        GameObject CreateImageQuad(Texture2D texture, string name, out float aspect)
        {
            aspect = texture.height > 0 ? (float)texture.width / texture.height : 1f;

            var figure = GameObject.CreatePrimitive(PrimitiveType.Quad);
            figure.name = name;

            // The picture is visual only; a collider would block UI raycasts and physics.
            if (figure.TryGetComponent<Collider>(out var collider))
            {
                Destroy(collider);
            }

            if (figure.TryGetComponent<MeshRenderer>(out var renderer))
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterial = CreateImageMaterial(texture);
            }

            return figure;
        }

        Material CreateImageMaterial(Texture2D texture)
        {
            Material material;

            if (_imageMaterial)
            {
                material = new Material(_imageMaterial);
            }
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader)
                {
                    shader = Shader.Find("Unlit/Texture");
                }
                if (!shader)
                {
                    shader = Shader.Find("Sprites/Default");
                }

                material = shader ? new Material(shader) : null;
            }

            if (!material)
            {
                return null;
            }

            material.name = "QRCodeImage (Instance)";
            material.mainTexture = texture;
            material.SetTexture(s_baseMapProperty, texture);
            material.SetTexture(s_mainTexProperty, texture);

            if (material.HasProperty(s_baseColorProperty))
            {
                material.SetColor(s_baseColorProperty, Color.white);
            }

            if (material.HasProperty(s_colorProperty))
            {
                material.SetColor(s_colorProperty, Color.white);
            }

            // Keep the picture visible from both sides of the QR code.
            if (material.HasProperty(s_cullProperty))
            {
                material.SetFloat(s_cullProperty, 0f);
            }

            if (material.HasProperty(s_surfaceProperty))
            {
                material.SetFloat(s_surfaceProperty, 0f);
            }

            _imageMaterialInstances.Add(material);
            return material;
        }

        static Vector3 GetImageScale(float size, float aspect)
        {
            var longest = Mathf.Max(0.001f, size);

            return aspect >= 1f
                ? new Vector3(longest, longest / aspect, 1f)
                : new Vector3(longest * aspect, longest, 1f);
        }

        static Texture2D GetPlaceholderTexture()
        {
            if (s_placeholderTexture)
            {
                return s_placeholderTexture;
            }

            const int size = 256;
            const int cell = 32;

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "QRCodeImagePlaceholder",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            var light = new Color(0.82f, 0.84f, 0.88f);
            var dark = new Color(0.62f, 0.65f, 0.72f);
            var border = new Color(0.25f, 0.28f, 0.35f);

            var pixels = new Color32[size * size];
            for (var y = 0; y < size; ++y)
            {
                for (var x = 0; x < size; ++x)
                {
                    var isBorder = x < 12 || y < 12 || x >= size - 12 || y >= size - 12;
                    var isChecker = ((x / cell + y / cell) & 1) == 0;
                    pixels[y * size + x] = isBorder ? border : isChecker ? light : dark;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            s_placeholderTexture = texture;
            return texture;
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
                    size = entry.Size,
                    offset = entry.Shape switch
                    {
                        FigureShape.Image => new Vector3(0f, 0f, 0.005f),
                        FigureShape.Gallery => new Vector3(0f, 0f, 0.08f),
                        _ => new Vector3(0f, 0f, 0.06f),
                    },
                    eulerAngles = entry.Shape == FigureShape.Image || entry.Shape == FigureShape.Gallery
                        ? new Vector3(0f, 180f, 0f)
                        : new Vector3(90f, 0f, 0f),
                });
            }

            return rules;
        }
    }
}
