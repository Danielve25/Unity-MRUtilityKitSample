// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;

using System;

using UnityEngine;


namespace Meta.XR.MRUtilityKitSamples.QRCodeDetection
{
    /// <summary>
    /// Opens the platform file picker and returns a local path to the chosen model.
    /// On Android this calls a small Java plug-in that uses the system document picker
    /// and copies the file into the app's storage; in the Editor it uses a file panel.
    /// </summary>
    [MetaCodeSample("MRUKSample-QRCodeDetection")]
    public static class QRCodeModelPicker
    {
        static Action<string> s_callback;
        static GameObject s_bridge;

        /// <summary>
        /// Whether a file picker is available in this build.
        /// </summary>
        public static bool IsSupported
#if UNITY_EDITOR || UNITY_ANDROID
            => true;
#else
            => false;
#endif

        /// <summary>
        /// Opens the file picker. The callback receives a local path, or null when the
        /// user cancels or no picker is available.
        /// </summary>
        public static void Pick(Action<string> onPicked)
        {
            if (onPicked == null)
            {
                return;
            }

            s_callback = onPicked;

#if UNITY_EDITOR
            var path = UnityEditor.EditorUtility.OpenFilePanelWithFilters(
                "Choose a 3D model", string.Empty, new[] { "glTF models", "glb,gltf" });
            Complete(path);
#elif UNITY_ANDROID
            if (!s_bridge)
            {
                s_bridge = new GameObject(nameof(QRCodeModelPicker));
                UnityEngine.Object.DontDestroyOnLoad(s_bridge);
                s_bridge.AddComponent<QRCodeModelPickerBridge>();
            }

            try
            {
                using var picker = new AndroidJavaClass("com.meta.mruksample.qrcode.QRCodeModelPicker");
                picker.CallStatic(
                    "pick",
                    s_bridge.name,
                    nameof(QRCodeModelPickerBridge.OnPicked),
                    Application.persistentDataPath);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Complete(null);
            }
#else
            Complete(null);
#endif
        }

        internal static void Complete(string path)
        {
            var callback = s_callback;
            s_callback = null;
            callback?.Invoke(string.IsNullOrEmpty(path) ? null : path);
        }
    }

    sealed class QRCodeModelPickerBridge : MonoBehaviour
    {
        // Called from Java through UnitySendMessage.
        public void OnPicked(string path) => QRCodeModelPicker.Complete(path);
    }
}
