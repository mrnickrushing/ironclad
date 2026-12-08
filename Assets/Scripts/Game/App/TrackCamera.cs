using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// The camera on the lineside: high and to one side of the train, wide enough to watch raiders come in on both
    /// banks. It backs off far enough to fit the whole train on any screen; a drag slides along the track and a pinch
    /// zooms, and a few seconds later it eases back to the train by itself. Hits shake it and big moments punch it in.
    /// </summary>
    public sealed class TrackCamera : MonoBehaviour
    {
        public static TrackCamera Instance { get; private set; }
        public Camera Cam { get; private set; }

        const float Tilt = 40f, Turn = 9f, Lens = 24f;
        const float Nearest = 50f, Farthest = 190f;
        const float DragHold = 4f, PinchHold = 8f;

        Vector3 _look = new Vector3(-6, 0, 0), _home = new Vector3(-6, 0, 0);
        float _range = 86f, _drawnRange = 86f, _trainLength;
        float _dragTimer, _pinchTimer, _shake, _punch;

        public static TrackCamera Create()
        {
            var go = new GameObject("Track camera") { tag = "MainCamera" };
            var rig = go.AddComponent<TrackCamera>();
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = Lens;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 1400f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.86f, 0.8f, 0.68f);
            go.AddComponent<AudioListener>();
            rig.Cam = cam;
            rig.Aim();
            Instance = rig;
            return rig;
        }

        /// <summary>Where the camera rests: the middle of a train this long (a touch toward the viewer, since the
        /// wagon buttons cover the bottom of the screen). Drops any pinch.</summary>
        public void Centre(float x, float length = 0)
        {
            _home = new Vector3(x, 0, -5);
            _trainLength = length;
            _pinchTimer = 0;
        }

        /// <summary>The range that fits: close enough for raiders to read on a phone, never so close a train end is
        /// cut off. Worked out from the live aspect, since the screen size can be wrong in the first frames.</summary>
        float FittedRange()
        {
            float aspect = Cam.aspect > 0.1f ? Cam.aspect : 1.78f;
            float halfWidthPerMetre = Mathf.Tan(0.5f * Lens * Mathf.Deg2Rad) * aspect;
            float toSeeTrain = (_trainLength + 26f) / (2f * halfWidthPerMetre);
            float comfortable = Mathf.Clamp(74f * Mathf.Max(1f, 1.75f / aspect), 74f, 120f);
            return Mathf.Clamp(Mathf.Max(comfortable, toSeeTrain), Nearest, Farthest);
        }

        /// <summary>Slides the view so the ground follows the finger (pixels on screen).</summary>
        public void Pan(Vector2 pixels)
        {
            float metresPerPixel = 2f * _range * Mathf.Tan(0.5f * Lens * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
            var turn = Quaternion.Euler(0, Turn, 0);
            Vector3 across = turn * Vector3.right, away = turn * Vector3.forward;
            _look -= metresPerPixel * (across * pixels.x + away * pixels.y / Mathf.Sin(Tilt * Mathf.Deg2Rad));
            _look.x = Mathf.Clamp(_look.x, -70, 30);
            _look.z = Mathf.Clamp(_look.z, -30, 30);
            _dragTimer = DragHold;
        }

        /// <summary>Zooms by a factor; above 1 comes closer.</summary>
        public void Zoom(float factor)
        {
            _range = Mathf.Clamp(_range / Mathf.Max(0.01f, factor), Nearest, Farthest);
            _pinchTimer = PinchHold;
        }

        public void Shake(float amount) { if (amount > _shake) _shake = amount; }

        /// <summary>A quick lunge in toward the fight (0.1 = a tenth closer) that eases back by itself.</summary>
        public void Punch(float amount) { _punch = Mathf.Clamp(Mathf.Max(_punch, amount), 0f, 0.3f); }

        static float Ease(float rate, float dt) { return 1f - Mathf.Exp(-rate * dt); }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            _pinchTimer -= dt;
            _dragTimer -= dt;
            if (_pinchTimer <= 0) _range = Mathf.Lerp(_range, FittedRange(), Ease(4f, dt));
            if (_dragTimer <= 0) _look = Vector3.Lerp(_look, _home, Ease(2.5f, dt));
            _drawnRange = Mathf.Lerp(_drawnRange, _range, Ease(12f, dt));
            _shake = Mathf.Max(0, _shake - 2.5f * dt);
            _punch = Mathf.Max(0, _punch - 0.35f * dt);
            Aim();
        }

        void Aim()
        {
            var facing = Quaternion.Euler(Tilt, Turn, 0);
            Vector3 jitter = Vector3.zero;
            if (_shake > 0)
            {
                float t = Time.unscaledTime;
                jitter = new Vector3(Mathf.PerlinNoise(t * 31f, 0.5f) - 0.5f, Mathf.PerlinNoise(0.5f, t * 29f) - 0.5f, 0) * (2.4f * _shake);
            }
            transform.rotation = facing;
            transform.position = _look - facing * Vector3.forward * (_drawnRange * (1f - _punch)) + facing * jitter;
        }
    }
}
