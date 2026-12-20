using UnityEngine;
using UnityEngine.UI;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Renders the world camera into a low-resolution RenderTexture and displays it
    /// point-filtered full screen, for the retro pixel look. The UI stays crisp above it.
    /// </summary>
    public sealed class PixelStage : MonoBehaviour
    {
        static readonly int[] Heights = { 180, 270, 405 };

        Camera _camera;
        RawImage _display;
        RenderTexture _texture;
        int _level = -1;
        int _screenWidth;
        int _screenHeight;

        public RenderTexture CurrentTexture => _texture;

        public static PixelStage Create(Camera camera)
        {
            var go = new GameObject("PixelStage", typeof(Canvas), typeof(RawImage));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var stage = go.AddComponent<PixelStage>();
            stage.Bind(camera, go.GetComponent<RawImage>());
            stage.SetLevel(1);
            return stage;
        }

        public void Bind(Camera camera, RawImage display)
        {
            if (_camera != null && _camera != camera && _camera.targetTexture == _texture)
                _camera.targetTexture = null;

            _camera = camera;
            _display = display;

            // The pixel stage is a full-screen visual layer: it must never eat UI clicks.
            if (_display != null)
            {
                _display.raycastTarget = false;
                _display.texture = _texture;
            }
            if (_camera != null && _texture != null) _camera.targetTexture = _texture;
        }

        public void SetLevel(int level)
        {
            level = Mathf.Clamp(level, 0, Heights.Length - 1);
            if (level == _level) return;
            _level = level;
            Refresh();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (Screen.width == _screenWidth && Screen.height == _screenHeight) return;
            Refresh();
        }

        void OnDestroy()
        {
            ReleaseTexture();
        }

        void Refresh()
        {
            _screenWidth = Screen.width;
            _screenHeight = Screen.height;
            if (_level < 0) return;
            Rebuild();
        }

        void Rebuild()
        {
            ReleaseTexture();

            int height = Heights[_level];
            int width = Mathf.Max(64, Mathf.RoundToInt(height * ((float)Screen.width / Mathf.Max(1, Screen.height))));
            _texture = new RenderTexture(width, height, 24)
            {
                filterMode = FilterMode.Point,
                name = "PixelRT"
            };
            if (_camera != null) _camera.targetTexture = _texture;
            if (_display != null) _display.texture = _texture;
        }

        void ReleaseTexture()
        {
            if (_texture == null) return;

            // Detach first so nothing renders into (or samples) the texture while it is freed.
            if (_camera != null && _camera.targetTexture == _texture) _camera.targetTexture = null;
            if (_display != null && _display.texture == _texture) _display.texture = null;

            _texture.Release();
            if (Application.isPlaying) Destroy(_texture);
            else DestroyImmediate(_texture);
            _texture = null;
        }
    }
}
