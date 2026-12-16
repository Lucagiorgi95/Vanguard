using System;
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace Game.Presentation.Bootstrap
{
    /// <summary>
    /// Development switches read from the command line (used by automated checks):
    ///   -startScene &lt;name&gt;           Boot goes straight to that scene instead of the main menu.
    ///   -captureScreenshot &lt;file.png&gt; Saves a screenshot after -captureDelay seconds (default 8), then quits.
    ///   -captureDelay &lt;seconds&gt;
    /// </summary>
    public static class DevCommandLine
    {
        public const string StartSceneArg = "-startScene";
        public const string CaptureScreenshotArg = "-captureScreenshot";
        public const string CaptureDelayArg = "-captureDelay";

        public static bool TryGetValue(string name, out string value)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    value = args[i + 1];
                    return true;
                }
            }

            value = null;
            return false;
        }

        public static bool TryGetFloat(string name, out float value)
        {
            value = 0f;
            return TryGetValue(name, out var text)
                   && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }

    /// <summary>Takes the screenshot requested on the command line, then quits the player.</summary>
    public sealed class DevScreenshotCapture : MonoBehaviour
    {
        private const float DefaultDelaySeconds = 8f;

        // Leaves time for the end-of-frame capture to reach the disk before quitting.
        private const float FlushSeconds = 1f;

        private string _path;
        private float _delay;

        public static void AttachIfRequested(GameObject host)
        {
            if (!DevCommandLine.TryGetValue(DevCommandLine.CaptureScreenshotArg, out var path))
            {
                return;
            }

            var capture = host.AddComponent<DevScreenshotCapture>();
            capture._path = path;
            capture._delay = DevCommandLine.TryGetFloat(DevCommandLine.CaptureDelayArg, out var delay) ? delay : DefaultDelaySeconds;
        }

        private IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(_delay);
            ScreenCapture.CaptureScreenshot(_path);
            Debug.Log($"[Dev] Screenshot requested: {_path}");
            yield return new WaitForSecondsRealtime(FlushSeconds);
            Application.Quit();
        }
    }
}
