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
        static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(320, 180),
            new Vector2Int(480, 270),
            new Vector2Int(720, 405)
        };

        Camera _camera;
        RawImage _display;
        RenderTexture _texture;
        int _level = -1;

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
            stage._camera = camera;
            stage._display = go.GetComponent<RawImage>();
            stage.SetLevel(1);
            return stage;
        }

        public void SetLevel(int level)
        {
            level = Mathf.Clamp(level, 0, Sizes.Length - 1);
            if (level == _level) return;
            _level = level;

            if (_texture != null)
            {
                if (_camera != null && _camera.targetTexture == _texture) _camera.targetTexture = null;
                _texture.Release();
                Destroy(_texture);
            }

            Vector2Int size = Sizes[level];
            _texture = new RenderTexture(size.x, size.y, 24)
            {
                filterMode = FilterMode.Point,
                name = "PixelRT"
            };
            if (_camera != null) _camera.targetTexture = _texture;
            if (_display != null) _display.texture = _texture;
        }
    }
}
