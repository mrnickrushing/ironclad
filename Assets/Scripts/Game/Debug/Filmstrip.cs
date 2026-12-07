#if UNITY_EDITOR
using System.IO;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// Editor only: films Play mode as numbered PNG frames for social clips. Game time steps exactly 1/fps per
    /// rendered frame (Time.captureFramerate), so the footage plays smoothly however slowly the frames are written.
    /// <c>Filmstrip.Begin("/abs/dir", 30, 2, 900)</c> in Play mode; it stops itself after the frame count, or <c>Filmstrip.End()</c>.
    /// Join with ffmpeg: <c>ffmpeg -framerate 30 -i dir/%05d.png -c:v libx264 -crf 14 -pix_fmt yuv420p clip.mp4</c>.
    /// </summary>
    public sealed class Filmstrip : MonoBehaviour
    {
        public static Filmstrip Instance;
        public static int Frames;
        string _dir; int _size, _max;

        public static string Begin(string dir, int fps, int superSize, int maxFrames)
        {
            End();
            Directory.CreateDirectory(dir);
            Instance = new GameObject("Filmstrip").AddComponent<Filmstrip>();
            Instance._dir = dir; Instance._size = Mathf.Max(1, superSize); Instance._max = maxFrames;
            Frames = 0;
            Time.captureFramerate = fps;
            return "filming to " + dir;
        }

        public static void End()
        {
            Time.captureFramerate = 0;
            if (Instance != null) Destroy(Instance.gameObject);
            Instance = null;
        }

        void Update()
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, Frames.ToString("00000") + ".png"), _size);
            if (++Frames >= _max) End();
        }
    }
}
#endif
