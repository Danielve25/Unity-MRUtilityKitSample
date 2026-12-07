// Copyright (c) Meta Platforms, Inc. and affiliates.

package com.meta.mruksample.qrcode;

import android.app.Activity;
import android.app.Fragment;
import android.app.FragmentManager;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.OpenableColumns;
import android.util.Log;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.util.Locale;

/**
 * Opens the Android document picker from Unity and copies the chosen .glb/.gltf file into
 * the app's persistent data folder, so the C# side can load it with glTFast.
 *
 * <p>The result is delivered with {@code UnityPlayer.UnitySendMessage}. An empty path means
 * the user cancelled or the picker is not available.</p>
 */
public final class QRCodeModelPicker
{
    private static final String TAG = "QRCodeModelPicker";
    private static final String FRAGMENT_TAG = "QRCodeModelPickerFragment";
    private static final int REQUEST_CODE = 0x0C0DE;
    private static final long MAX_FILE_BYTES = 256L * 1024L * 1024L;

    private QRCodeModelPicker()
    {
    }

    /**
     * Opens the picker on the UI thread.
     *
     * @param gameObject         Unity GameObject that receives the result.
     * @param callbackMethod     Method on that GameObject receiving a string path.
     * @param persistentDataPath Unity's Application.persistentDataPath.
     */
    public static void pick(final String gameObject, final String callbackMethod, final String persistentDataPath)
    {
        final Activity activity = UnityPlayer.currentActivity;
        if (activity == null)
        {
            Log.e(TAG, "No current Unity activity.");
            send(gameObject, callbackMethod, "");
            return;
        }

        activity.runOnUiThread(new Runnable()
        {
            @Override
            public void run()
            {
                try
                {
                    FragmentManager manager = activity.getFragmentManager();
                    Fragment existing = manager.findFragmentByTag(FRAGMENT_TAG);
                    if (existing != null)
                    {
                        manager.beginTransaction().remove(existing).commitAllowingStateLoss();
                    }

                    PickerFragment fragment = PickerFragment.create(gameObject, callbackMethod, persistentDataPath);
                    manager.beginTransaction().add(fragment, FRAGMENT_TAG).commitAllowingStateLoss();
                    manager.executePendingTransactions();
                    fragment.launch(activity);
                }
                catch (Throwable t)
                {
                    Log.e(TAG, "Unable to open the document picker.", t);
                    send(gameObject, callbackMethod, "");
                }
            }
        });
    }

    private static void send(String gameObject, String callbackMethod, String path)
    {
        try
        {
            UnityPlayer.UnitySendMessage(gameObject, callbackMethod, path == null ? "" : path);
        }
        catch (Throwable t)
        {
            Log.e(TAG, "Unable to send the picker result to Unity.", t);
        }
    }

    /**
     * Headless fragment used to receive onActivityResult without replacing Unity's activity.
     */
    public static final class PickerFragment extends Fragment
    {
        private static final String ARG_GAME_OBJECT = "gameObject";
        private static final String ARG_CALLBACK = "callback";
        private static final String ARG_PATH = "persistentDataPath";

        private String gameObject;
        private String callbackMethod;
        private String persistentDataPath;
        private boolean launched;

        static PickerFragment create(String gameObject, String callbackMethod, String persistentDataPath)
        {
            PickerFragment fragment = new PickerFragment();
            Bundle args = new Bundle();
            args.putString(ARG_GAME_OBJECT, gameObject);
            args.putString(ARG_CALLBACK, callbackMethod);
            args.putString(ARG_PATH, persistentDataPath);
            fragment.setArguments(args);
            return fragment;
        }

        @Override
        public void onCreate(Bundle savedInstanceState)
        {
            super.onCreate(savedInstanceState);

            Bundle args = getArguments();
            if (args != null)
            {
                gameObject = args.getString(ARG_GAME_OBJECT);
                callbackMethod = args.getString(ARG_CALLBACK);
                persistentDataPath = args.getString(ARG_PATH);
            }
        }

        void launch(Activity activity)
        {
            if (launched)
            {
                return;
            }

            launched = true;

            Intent intent = new Intent(Intent.ACTION_OPEN_DOCUMENT);
            intent.addCategory(Intent.CATEGORY_OPENABLE);
            intent.setType("*/*");
            intent.putExtra(Intent.EXTRA_MIME_TYPES, new String[]
            {
                "model/gltf-binary",
                "model/gltf+json",
                "application/octet-stream",
                "application/json",
                "text/plain",
                "*/*"
            });
            intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);

            try
            {
                startActivityForResult(intent, REQUEST_CODE);
            }
            catch (ActivityNotFoundException e)
            {
                Log.e(TAG, "No document picker is available on this device.", e);
                finish("");
            }
            catch (Throwable t)
            {
                Log.e(TAG, "Unable to launch the document picker.", t);
                finish("");
            }
        }

        @Override
        public void onActivityResult(int requestCode, int resultCode, Intent data)
        {
            if (requestCode != REQUEST_CODE)
            {
                super.onActivityResult(requestCode, resultCode, data);
                return;
            }

            String result = "";

            if (resultCode == Activity.RESULT_OK && data != null && data.getData() != null)
            {
                try
                {
                    result = copyToAppStorage(data.getData());
                }
                catch (Throwable t)
                {
                    Log.e(TAG, "Unable to copy the selected model.", t);
                }

                if (result == null)
                {
                    result = "";
                }
            }

            finish(result);
        }

        private String copyToAppStorage(Uri uri) throws IOException
        {
            Activity activity = getActivity();
            if (activity == null)
            {
                return "";
            }

            String displayName = queryDisplayName(activity, uri);
            String extension = extensionOf(displayName);

            if (extension == null)
            {
                String mime = activity.getContentResolver().getType(uri);
                if ("model/gltf-binary".equals(mime))
                {
                    extension = ".glb";
                }
                else if ("model/gltf+json".equals(mime) || "application/json".equals(mime))
                {
                    extension = ".gltf";
                }
                else
                {
                    Log.w(TAG, "The selected file is not a .glb or .gltf model: " + displayName + " (" + mime + ")");
                    return "";
                }
            }

            File root = null;
            if (persistentDataPath != null && persistentDataPath.length() > 0)
            {
                root = new File(persistentDataPath);
            }
            if (root == null)
            {
                root = activity.getExternalFilesDir(null);
            }
            if (root == null)
            {
                root = activity.getFilesDir();
            }

            File directory = new File(root, "QRCodeModels/imports");
            if (!directory.exists() && !directory.mkdirs())
            {
                Log.e(TAG, "Unable to create " + directory);
                return "";
            }

            String base = sanitizeBaseName(displayName, extension);
            File target = new File(directory, "model_" + System.currentTimeMillis() + "_" + base + extension);

            InputStream input = null;
            OutputStream output = null;

            try
            {
                input = activity.getContentResolver().openInputStream(uri);
                if (input == null)
                {
                    Log.e(TAG, "The document provider returned no data.");
                    return "";
                }

                output = new FileOutputStream(target);
                byte[] buffer = new byte[64 * 1024];
                long total = 0;
                int read;

                while ((read = input.read(buffer)) != -1)
                {
                    total += read;
                    if (total > MAX_FILE_BYTES)
                    {
                        Log.e(TAG, "The selected model is larger than 256 MB.");
                        return "";
                    }

                    output.write(buffer, 0, read);
                }

                output.flush();
                return target.getAbsolutePath();
            }
            finally
            {
                closeQuietly(input);

                if (output != null)
                {
                    try
                    {
                        output.close();
                    }
                    catch (Throwable ignored)
                    {
                    }
                }

                if (target.exists() && target.length() == 0)
                {
                    //noinspection ResultOfMethodCallIgnored
                    target.delete();
                }
            }
        }

        private void finish(String result)
        {
            send(gameObject, callbackMethod, result);

            FragmentManager manager = getFragmentManager();
            if (manager != null)
            {
                manager.beginTransaction().remove(this).commitAllowingStateLoss();
            }
        }
    }

    private static String queryDisplayName(Activity activity, Uri uri)
    {
        Cursor cursor = null;
        try
        {
            cursor = activity.getContentResolver().query(
                uri, new String[] { OpenableColumns.DISPLAY_NAME }, null, null, null);
            if (cursor != null && cursor.moveToFirst())
            {
                int index = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME);
                if (index >= 0)
                {
                    String name = cursor.getString(index);
                    if (name != null && name.length() > 0)
                    {
                        return name;
                    }
                }
            }
        }
        catch (Throwable t)
        {
            Log.w(TAG, "Unable to read the document name.", t);
        }
        finally
        {
            if (cursor != null)
            {
                cursor.close();
            }
        }

        String segment = uri.getLastPathSegment();
        return segment != null ? segment : "model";
    }

    private static String extensionOf(String name)
    {
        if (name == null)
        {
            return null;
        }

        String lower = name.toLowerCase(Locale.US);
        if (lower.endsWith(".glb"))
        {
            return ".glb";
        }
        if (lower.endsWith(".gltf"))
        {
            return ".gltf";
        }
        return null;
    }

    private static String sanitizeBaseName(String name, String extension)
    {
        if (name == null)
        {
            return "model";
        }

        int slash = name.lastIndexOf('/');
        if (slash >= 0)
        {
            name = name.substring(slash + 1);
        }

        if (name.toLowerCase(Locale.US).endsWith(extension))
        {
            name = name.substring(0, name.length() - extension.length());
        }

        name = name.replaceAll("[^A-Za-z0-9._-]", "_");
        if (name.length() > 40)
        {
            name = name.substring(0, 40);
        }

        return name.length() == 0 ? "model" : name;
    }

    private static void closeQuietly(InputStream stream)
    {
        if (stream != null)
        {
            try
            {
                stream.close();
            }
            catch (Throwable ignored)
            {
            }
        }
    }
}
