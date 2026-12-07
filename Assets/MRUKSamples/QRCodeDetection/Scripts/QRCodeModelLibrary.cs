// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;

using GLTFast;

using UnityEngine;


namespace Meta.XR.MRUtilityKitSamples.QRCodeDetection
{
    /// <summary>
    /// Stores the QR payloads that the user associates with 3D models imported on the
    /// headset, and loads those models at runtime with glTFast.
    /// </summary>
    /// <remarks>
    /// Mappings are saved to <c>Application.persistentDataPath/QRCodeModels/models.json</c>.
    /// Model files live in the same folder, so they survive app restarts and are easy to
    /// copy to the headset with <c>adb push</c> for testing.
    /// </remarks>
    [MetaCodeSample("MRUKSample-QRCodeDetection")]
    public sealed class QRCodeModelLibrary : MonoBehaviour
    {
        public const string FolderName = "QRCodeModels";
        public const float DefaultSize = 0.12f;
        public const float MinSize = 0.03f;
        public const float MaxSize = 0.60f;

        [Serializable]
        public sealed class ModelEntry
        {
            [Tooltip("Text written in the QR code.")]
            public string payload;

            [Tooltip("Model file, relative to the QRCodeModels folder.")]
            public string file;

            [Tooltip("Original file name, shown in the on-device list.")]
            public string displayName;

            [Tooltip("Longest side of the model, in meters.")]
            public float size = DefaultSize;

            [NonSerialized] public GameObject template;
            [NonSerialized] public GltfImport import;
            [NonSerialized] public bool isLoading;
            [NonSerialized] public bool failed;

            public bool IsReady => template;

            public string Status =>
                template ? "ready" :
                isLoading ? "loading" :
                failed ? "failed" :
                "not loaded";
        }

        [Serializable]
        sealed class StoredModels
        {
            public List<ModelEntry> models = new();
        }

        static QRCodeModelLibrary s_instance;

        readonly List<ModelEntry> _entries = new();

        string _directory;
        string _jsonPath;

        /// <summary>
        /// Shared instance, created on demand.
        /// </summary>
        public static QRCodeModelLibrary Instance
        {
            get
            {
                if (s_instance)
                {
                    return s_instance;
                }

                var go = new GameObject(nameof(QRCodeModelLibrary));
                DontDestroyOnLoad(go);
                return go.AddComponent<QRCodeModelLibrary>();
            }
        }

        public IReadOnlyList<ModelEntry> Entries => _entries;

        public string Directory => _directory;

        public event Action Changed;

        //
        // MonoBehaviour messages

        void Awake()
        {
            if (s_instance && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;

            _directory = Path.Combine(Application.persistentDataPath, FolderName);
            _jsonPath = Path.Combine(_directory, "models.json");

            try
            {
                System.IO.Directory.CreateDirectory(_directory);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }

            Load();
        }

        void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }

            foreach (var entry in _entries)
            {
                Release(entry);
            }

            _entries.Clear();
            Changed = null;
        }

        //
        // Public interface

        /// <summary>
        /// Finds the model associated with <paramref name="payload"/>.
        /// </summary>
        public bool TryGetEntry(string payload, bool ignoreCase, out ModelEntry entry)
        {
            entry = FindEntry(payload, ignoreCase);
            return entry != null;
        }

        /// <summary>
        /// Adds or replaces a mapping and starts loading the model.
        /// </summary>
        /// <param name="payload">Text written in the QR code.</param>
        /// <param name="sourcePath">Local path of a .glb or .gltf file.</param>
        /// <param name="size">Longest side in meters.</param>
        /// <param name="error">Reason the mapping could not be added.</param>
        public bool AddModel(string payload, string sourcePath, float size, out string error)
        {
            error = null;
            payload = payload?.Trim();

            if (string.IsNullOrEmpty(payload))
            {
                error = "Write the text that will go in the QR code first.";
                return false;
            }

            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
            {
                error = "The selected model file could not be found.";
                return false;
            }

            var extension = Path.GetExtension(sourcePath);
            if (!string.Equals(extension, ".glb", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".gltf", StringComparison.OrdinalIgnoreCase))
            {
                error = "Only .glb and .gltf models are supported.";
                return false;
            }

            string relativeFile;
            if (!TryGetRelativePath(sourcePath, out relativeFile))
            {
                // The Editor file picker returns a path outside the app folder; copy it in.
                var modelsDirectory = Path.Combine(_directory, "models");

                try
                {
                    System.IO.Directory.CreateDirectory(modelsDirectory);
                    relativeFile = Path.Combine("models", $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}");
                    File.Copy(sourcePath, Path.Combine(_directory, relativeFile), true);
                }
                catch (Exception e)
                {
                    Debug.LogException(e, this);
                    error = "The model could not be copied into the app folder.";
                    return false;
                }
            }

            var previous = FindEntry(payload, true);
            if (previous != null)
            {
                _entries.Remove(previous);
                Release(previous);
                DeleteFileIfUnused(previous, relativeFile);
            }

            var entry = new ModelEntry
            {
                payload = payload,
                file = relativeFile,
                displayName = GetDisplayName(sourcePath),
                size = Mathf.Clamp(size, MinSize, MaxSize),
            };

            _entries.Add(entry);
            Save();
            EnsureLoaded(entry);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Removes a mapping and deletes its model file when no other mapping uses it.
        /// </summary>
        public bool Remove(ModelEntry entry)
        {
            if (entry == null || !_entries.Remove(entry))
            {
                return false;
            }

            Release(entry);
            DeleteFileIfUnused(entry, null);
            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Changes the displayed size of an existing mapping.
        /// </summary>
        public void UpdateSize(ModelEntry entry, float size)
        {
            if (entry == null)
            {
                return;
            }

            entry.size = Mathf.Clamp(size, MinSize, MaxSize);
            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Starts loading every saved model in the background.
        /// </summary>
        public void PreloadAll()
        {
            foreach (var entry in _entries)
            {
                EnsureLoaded(entry);
            }
        }

        /// <summary>
        /// Starts loading a model if it is not loaded yet.
        /// </summary>
        public void EnsureLoaded(ModelEntry entry)
        {
            if (entry == null || entry.template || entry.isLoading)
            {
                return;
            }

            entry.failed = false;
            StartCoroutine(LoadModel(entry));
        }

        //
        // Picker bridge

        Action<string> _pickCallback;

        /// <summary>
        /// Opens a file picker and returns the local path of the chosen model, or null.
        /// </summary>
        public void PickModel(Action<string> onPicked)
        {
            _pickCallback = onPicked;
            QRCodeModelPicker.Pick(OnModelPicked);
        }

        void OnModelPicked(string path)
        {
            var callback = _pickCallback;
            _pickCallback = null;
            callback?.Invoke(path);
        }

        //
        // Loading

        IEnumerator LoadModel(ModelEntry entry)
        {
            entry.isLoading = true;
            entry.failed = false;
            Changed?.Invoke();

            var path = GetFullPath(entry);
            if (!File.Exists(path))
            {
                Fail(entry, $"Model file not found: {path}");
                yield break;
            }

            var gltf = new GltfImport();
            entry.import = gltf;

            var load = gltf.LoadFile(path);
            while (!load.IsCompleted)
            {
                yield return null;
            }

            if (load.IsFaulted || !load.Result)
            {
                if (load.IsFaulted)
                {
                    Debug.LogException(load.Exception, this);
                }

                Fail(entry, $"Could not load \"{entry.displayName}\".");
                yield break;
            }

            var scene = new GameObject($"QRCodeModel[{entry.payload}]");
            scene.transform.SetParent(transform, false);

            var instantiate = gltf.InstantiateMainSceneAsync(scene.transform);
            while (!instantiate.IsCompleted)
            {
                yield return null;
            }

            if (instantiate.IsFaulted || !instantiate.Result)
            {
                if (instantiate.IsFaulted)
                {
                    Debug.LogException(instantiate.Exception, this);
                }

                Destroy(scene);
                Fail(entry, $"Could not instantiate \"{entry.displayName}\".");
                yield break;
            }

            entry.template = CreateTemplate(scene);
            entry.isLoading = false;
            entry.failed = false;
            Changed?.Invoke();
        }

        void Fail(ModelEntry entry, string message)
        {
            if (entry.import != null)
            {
                entry.import.Dispose();
                entry.import = null;
            }

            entry.isLoading = false;
            entry.failed = true;

            Debug.LogError($"{nameof(QRCodeModelLibrary)}: {message}", this);
            Changed?.Invoke();
        }

        static GameObject CreateTemplate(GameObject scene)
        {
            var template = new GameObject("QRCodeModelTemplate");

            // Make the template unit-sized and centered on its pivot, so the spawner can
            // treat Size as the longest side just like it does for the built-in figures.
            // Bounds are measured while the model is still active.
            scene.transform.SetParent(template.transform, false);

            var bounds = new Bounds();
            var hasBounds = false;

            foreach (var renderer in template.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer)
                {
                    continue;
                }

                var rendererBounds = renderer.bounds;
                if (rendererBounds.size.sqrMagnitude <= 0f)
                {
                    continue;
                }

                if (hasBounds)
                {
                    bounds.Encapsulate(rendererBounds);
                }
                else
                {
                    bounds = rendererBounds;
                    hasBounds = true;
                }
            }

            if (hasBounds)
            {
                var longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (longest > 0.0001f)
                {
                    var scale = 1f / longest;
                    scene.transform.localScale = Vector3.one * scale;
                    scene.transform.localPosition = -bounds.center * scale;
                }
            }

            template.SetActive(false);

            // Imported cameras, lights and colliders should not affect the scene.
            foreach (var camera in template.GetComponentsInChildren<Camera>(true))
            {
                Destroy(camera);
            }

            foreach (var light in template.GetComponentsInChildren<Light>(true))
            {
                Destroy(light);
            }

            foreach (var listener in template.GetComponentsInChildren<AudioListener>(true))
            {
                Destroy(listener);
            }

            foreach (var collider in template.GetComponentsInChildren<Collider>(true))
            {
                Destroy(collider);
            }

            return template;
        }

        //
        // Persistence

        void Load()
        {
            _entries.Clear();

            if (!File.Exists(_jsonPath))
            {
                return;
            }

            try
            {
                var stored = JsonUtility.FromJson<StoredModels>(File.ReadAllText(_jsonPath));
                if (stored?.models == null)
                {
                    return;
                }

                foreach (var entry in stored.models)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.payload) || string.IsNullOrWhiteSpace(entry.file))
                    {
                        continue;
                    }

                    entry.payload = entry.payload.Trim();
                    entry.size = Mathf.Clamp(entry.size <= 0f ? DefaultSize : entry.size, MinSize, MaxSize);
                    if (string.IsNullOrWhiteSpace(entry.displayName))
                    {
                        entry.displayName = Path.GetFileName(entry.file);
                    }

                    _entries.Add(entry);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
        }

        void Save()
        {
            try
            {
                var json = JsonUtility.ToJson(new StoredModels { models = _entries }, true);
                var temp = _jsonPath + ".tmp";
                File.WriteAllText(temp, json);
                File.Copy(temp, _jsonPath, true);
                File.Delete(temp);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
        }

        /// <summary>
        /// Friendly name for a model file. Android imports are stored as
        /// <c>model_&lt;timestamp&gt;_&lt;original name&gt;.glb</c>; hide that prefix.
        /// </summary>
        static string GetDisplayName(string path)
        {
            var fileName = Path.GetFileName(path);
            var name = Path.GetFileNameWithoutExtension(fileName);
            var extension = Path.GetExtension(fileName);

            if (name.StartsWith("model_", StringComparison.Ordinal))
            {
                var separator = name.IndexOf('_', "model_".Length);
                if (separator >= 0 && separator + 1 < name.Length)
                {
                    name = name.Substring(separator + 1);
                }
            }

            return string.IsNullOrEmpty(name) ? fileName : name + extension.ToLowerInvariant();
        }

        ModelEntry FindEntry(string payload, bool ignoreCase)
        {
            if (string.IsNullOrWhiteSpace(payload))
            {
                return null;
            }

            var text = payload.Trim();
            var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

            foreach (var entry in _entries)
            {
                if (entry != null && !string.IsNullOrWhiteSpace(entry.payload)
                    && string.Equals(entry.payload.Trim(), text, comparison))
                {
                    return entry;
                }
            }

            return null;
        }

        string GetFullPath(ModelEntry entry)
        {
            return Path.Combine(_directory, entry.file.Replace('/', Path.DirectorySeparatorChar));
        }

        bool TryGetRelativePath(string path, out string relative)
        {
            relative = null;

            try
            {
                var root = Path.GetFullPath(_directory)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                var full = Path.GetFullPath(path);

                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                relative = full.Substring(root.Length).Replace('\\', '/');
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        void DeleteFileIfUnused(ModelEntry entry, string keepRelativeFile)
        {
            if (entry == null || string.IsNullOrEmpty(entry.file))
            {
                return;
            }

            if (!string.IsNullOrEmpty(keepRelativeFile)
                && string.Equals(entry.file, keepRelativeFile, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            foreach (var other in _entries)
            {
                if (other != null && string.Equals(other.file, entry.file, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            try
            {
                var path = GetFullPath(entry);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
        }

        static void Release(ModelEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            if (entry.template)
            {
                Destroy(entry.template);
            }

            entry.template = null;

            if (entry.import != null)
            {
                entry.import.Dispose();
                entry.import = null;
            }

            entry.isLoading = false;
        }
    }
}
