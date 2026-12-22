using System.Collections.Generic;
using RiftSurvivors.Fx;
using RiftSurvivors.Visuals;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Top-right radar: a 220x220 RawImage backed by a small procedural texture.
    /// Terrain contours scroll with the player, blips are drawn in world XZ and the
    /// arrow at the center rotates with the camera yaw.
    /// </summary>
    public sealed class MinimapView
    {
        const int TexSize = 110;
        const int PatternSize = 128;
        const float UpdateInterval = 1f / 12f;
        static readonly Vector3 OverviewLight = new Vector3(-0.5f, 0.75f, -0.4f).normalized;

        static readonly Color32 Background = new Color32(14, 10, 20, 238);
        static readonly Color32 Contour = new Color32(86, 72, 110, 255);
        static readonly Color32 Grid = new Color32(56, 46, 74, 255);
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        GameObject _frameRoot;
        RawImage _image;
        Texture2D _texture;
        Color32[] _pixels;
        Color32[] _pattern;
        Color32[] _overviewTerrain;
        readonly int[] _patternX = new int[TexSize];
        float _nextUpdate;
        Text _legend;
        GameObject _legendChip;
        bool _overview;

        /// <summary>Switches between the local radar and the full-world overview (Hold Tab).</summary>
        public void SetOverview(bool on)
        {
            _overview = on;
            // The overview terrain is a snapshot of the current run's map: rebuild it on
            // each Tab press instead of sampling 12k heights every frame.
            if (on) _overviewTerrain = null;
        }

        public void SetVisible(bool visible)
        {
            if (_frameRoot != null && _frameRoot.activeSelf != visible) _frameRoot.SetActive(visible);
        }

        public void Build(Transform hudRoot, Font font)
        {
            RectTransform frame = MakeRect("Minimap", hudRoot);
            _frameRoot = frame.gameObject;
            Anchor(frame, new Vector2(1, 1), new Vector2(-28, -76), new Vector2(236, 236));
            frame.pivot = new Vector2(1, 1);

            Image frameBg = frame.gameObject.AddComponent<Image>();
            ApplyArt(frameBg, "minimap_frame", Color.white);
            frameBg.raycastTarget = false;

            RectTransform inner = MakeRect("Map", frame);
            Anchor(inner, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(202, 202));
            _image = inner.gameObject.AddComponent<RawImage>();
            _image.raycastTarget = false;

            _texture = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            _pixels = new Color32[TexSize * TexSize];
            _image.texture = _texture;

            BuildPattern();
            for (int i = 0; i < _pixels.Length; i++) _pixels[i] = Background;
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);

            Text north = MakeHeading(frame, "Compass", "N", 16, Palette.A(UiTheme.Accent, 0.95f),
                TextAnchor.MiddleCenter, font);
            Anchor((RectTransform)north.transform, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(24, 20));

            Text east = MakeText(frame, "CompassE", "E", 13, Palette.A(Palette.Cyan, 0.6f), TextAnchor.MiddleCenter, font);
            Anchor((RectTransform)east.transform, new Vector2(1, 0.5f), new Vector2(-13, 0), new Vector2(20, 18));

            Text south = MakeText(frame, "CompassS", "S", 13, Palette.A(Palette.Cyan, 0.6f), TextAnchor.MiddleCenter, font);
            Anchor((RectTransform)south.transform, new Vector2(0.5f, 0), new Vector2(0, 13), new Vector2(20, 18));

            Text west = MakeText(frame, "CompassW", "W", 13, Palette.A(Palette.Cyan, 0.6f), TextAnchor.MiddleCenter, font);
            Anchor((RectTransform)west.transform, new Vector2(0, 0.5f), new Vector2(13, 0), new Vector2(20, 18));

            // Objective-count legend chip under the map; hidden until SetLegend is fed.
            Image chip = MakeSliced(frame, "LegendChip", "panel_dark", new Color(1f, 1f, 1f, 0.82f));
            Place(chip.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(300, 46));
            _legendChip = chip.gameObject;

            _legend = MakeText(chip.transform, "Legend", "", 13, Palette.A(Palette.Cyan, 0.9f),
                TextAnchor.MiddleCenter, font);
            RectTransform legendRt = (RectTransform)_legend.transform;
            Stretch(legendRt);
            legendRt.offsetMin = new Vector2(10, 4);
            legendRt.offsetMax = new Vector2(-10, -4);
            _legend.horizontalOverflow = HorizontalWrapMode.Wrap;
            _legend.verticalOverflow = VerticalWrapMode.Overflow;
            _legendChip.SetActive(false);
        }

        /// <summary>Objective-count legend shown under the map; empty hides it. Supports rich text.</summary>
        public void SetLegend(string text)
        {
            if (_legend == null) return;
            string clean = Sanitize(text);
            bool show = !string.IsNullOrEmpty(clean);
            if (_legendChip != null) _legendChip.SetActive(show);
            if (show) _legend.text = clean;
        }

        /// <summary>Precomputes a tiling contour pattern once; sampling it per frame is cheap.</summary>
        void BuildPattern()
        {
            _pattern = new Color32[PatternSize * PatternSize];
            for (int y = 0; y < PatternSize; y++)
            {
                for (int x = 0; x < PatternSize; x++)
                {
                    float v = Mathf.Sin(x * 0.14f) + Mathf.Cos(y * 0.11f) + Mathf.Sin((x + y) * 0.045f);
                    float band = Mathf.Abs(Mathf.Repeat(v * 0.5f, 1f) - 0.5f);
                    _pattern[y * PatternSize + x] = band < 0.05f ? Contour : Clear;
                }
            }
        }

        /// <summary>
        /// Redraws the radar at 12 Hz. Position is world XZ; yaw is the camera yaw in
        /// degrees. In overview mode the whole 480-unit world is shown; in radar mode
        /// blips outside the local window become edge-clamped direction markers.
        /// </summary>
        public void Update(Vector3 player, float yaw, IReadOnlyList<MinimapBlip> blips)
        {
            if (_pixels == null) return;

            // The radar texture is expensive to rebuild, so cap it at 12 Hz: the same
            // reused _pixels buffer is redrawn and uploaded at most every 1/12 second.
            float now = Time.unscaledTime;
            if (now < _nextUpdate) return;
            _nextUpdate = now + UpdateInterval;
            if (_overview && _overviewTerrain == null) BuildOverviewTerrain();

            const int center = TexSize / 2;
            float scale = _overview ? TexSize / Mathf.Max(1f, TerrainField.WorldSize) : Systems.GameSettings.MinimapPixelsPerUnit;
            float inverseScale = 1f / scale;
            float near = 10f * scale;
            float far = 20f * scale;
            float band = 0.35f * scale;
            float nearMin = (near - band) * (near - band);
            float nearMax = (near + band) * (near + band);
            float farMin = (far - band) * (far - band);
            float farMax = (far + band) * (far + band);

            float originX = _overview ? 0f : player.x;
            for (int x = 0; x < TexSize; x++)
                _patternX[x] = Wrap(Mathf.FloorToInt((originX + (x - center) * inverseScale) * 6f));

            for (int y = 0; y < TexSize; y++)
            {
                float worldZ = (_overview ? 0f : player.z) + (y - center) * inverseScale;
                int row = Wrap(Mathf.FloorToInt(worldZ * 6f)) * PatternSize;
                int rowStart = y * TexSize;
                int dy = y - center;
                int dySqr = dy * dy;

                for (int x = 0; x < TexSize; x++)
                {
                    Color32 color = Background;
                    if (_overview)
                    {
                        color = _overviewTerrain[rowStart + x];
                    }
                    else
                    {
                        Color32 pattern = _pattern[row + _patternX[x]];
                        if (pattern.a > 0) color = pattern;
                    }

                    int dx = x - center;
                    int distanceSqr = dx * dx + dySqr;
                    if (_overview)
                    {
                        if (x == 0 || y == 0 || x == TexSize - 1 || y == TexSize - 1) color = Grid;
                    }
                    else if ((distanceSqr >= nearMin && distanceSqr <= nearMax) ||
                             (distanceSqr >= farMin && distanceSqr <= farMax)) color = Grid;

                    _pixels[rowStart + x] = color;
                }
            }

            if (blips != null)
            {
                int edgeMarkers = 0;
                float radarRadius = center - 3f;
                for (int i = 0; i < blips.Count; i++)
                {
                    MinimapBlip blip = blips[i];
                    float dx = (blip.Position.x - player.x) * scale;
                    float dy = (blip.Position.y - player.z) * scale;
                    int bx = center + Mathf.RoundToInt(_overview ? blip.Position.x * scale : dx);
                    int by = center + Mathf.RoundToInt(_overview ? blip.Position.y * scale : dy);
                    int radius = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0.5f, blip.Size) * scale * 0.5f), 1, 6);

                    if (_overview)
                    {
                        if (bx < 1 || by < 1 || bx >= TexSize - 1 || by >= TexSize - 1) continue;
                        DrawDot(bx, by, radius, blip.Color);
                        continue;
                    }

                    if (dx * dx + dy * dy <= radarRadius * radarRadius)
                    {
                        DrawDot(bx, by, radius, blip.Color);
                    }
                    else if (edgeMarkers < 6)
                    {
                        DrawEdgeMarker(center, center, dx, dy, blip.Color);
                        edgeMarkers++;
                    }
                }
            }

            if (_overview)
                DrawArrow(center + Mathf.RoundToInt(player.x * scale), center + Mathf.RoundToInt(player.z * scale), yaw);
            else
                DrawArrow(center, center, yaw);

            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
        }

        /// <summary>
        /// Snapshot of the whole run map for the Tab overview: shades real terrain heights
        /// by elevation band with a fixed hillshade, and dims the border mountain ring.
        /// </summary>
        void BuildOverviewTerrain()
        {
            _overviewTerrain = new Color32[TexSize * TexSize];
            float worldSize = Mathf.Max(1f, TerrainField.WorldSize);
            float half = worldSize * 0.5f;
            for (int y = 0; y < TexSize; y++)
            {
                float worldZ = ((y + 0.5f) / TexSize - 0.5f) * worldSize;
                for (int x = 0; x < TexSize; x++)
                {
                    float worldX = ((x + 0.5f) / TexSize - 0.5f) * worldSize;
                    float height = TerrainField.SampleHeight(worldX, worldZ);
                    Vector3 normal = TerrainField.SampleNormal(worldX, worldZ);
                    float shade = Mathf.Clamp01(Vector3.Dot(normal, OverviewLight) * 0.7f + 0.55f);

                    Color color;
                    if (height > 14f) color = new Color(0.74f, 0.72f, 0.68f);      // rock peaks
                    else if (height > 6f) color = new Color(0.63f, 0.54f, 0.38f);  // highland
                    else if (height > 1f) color = new Color(0.47f, 0.65f, 0.34f);  // meadow
                    else color = new Color(0.32f, 0.52f, 0.37f);                  // low valley

                    float path = TerrainField.Current.PathInfluence(worldX, worldZ);
                    if (path > 0.15f)
                        color = Color.Lerp(color, new Color(0.76f, 0.58f, 0.33f), Mathf.Clamp01((path - 0.15f) / 0.5f) * 0.9f);

                    float edge = Mathf.Min(half - Mathf.Abs(worldX), half - Mathf.Abs(worldZ));
                    if (edge < 24f)
                        color = Color.Lerp(new Color(0.36f, 0.30f, 0.27f), color, Mathf.Clamp01(edge / 24f));

                    color *= shade;
                    _overviewTerrain[y * TexSize + x] = color;
                }
            }
        }

        /// <summary>Clamps an off-radar blip to the rim as a coloured direction marker.</summary>
        void DrawEdgeMarker(int cx, int cy, float dx, float dy, Color color)
        {
            float length = Mathf.Sqrt(dx * dx + dy * dy);
            if (length < 0.001f) return;
            float radius = TexSize * 0.5f - 5f;
            int x = cx + Mathf.RoundToInt(dx / length * radius);
            int y = cy + Mathf.RoundToInt(dy / length * radius);
            DrawDot(x, y, 2, color);
        }

        static int Wrap(int value)
        {
            int result = value % PatternSize;
            return result < 0 ? result + PatternSize : result;
        }

        void DrawArrow(int cx, int cy, float yaw)
        {
            float rad = yaw * Mathf.Deg2Rad;
            Vector2 forward = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
            Vector2 right = new Vector2(forward.y, -forward.x);

            Vector2 tip = new Vector2(cx, cy) + forward * 7f;
            Vector2 back = new Vector2(cx, cy) - forward * 4f;
            Vector2 left = back - right * 4f;
            Vector2 rightWing = back + right * 4f;

            Color arrow = Palette.Cyan;
            DrawLine(cx, cy, Mathf.RoundToInt(tip.x), Mathf.RoundToInt(tip.y), arrow);
            DrawLine(Mathf.RoundToInt(tip.x), Mathf.RoundToInt(tip.y), Mathf.RoundToInt(left.x), Mathf.RoundToInt(left.y), arrow);
            DrawLine(Mathf.RoundToInt(tip.x), Mathf.RoundToInt(tip.y), Mathf.RoundToInt(rightWing.x), Mathf.RoundToInt(rightWing.y), arrow);
            DrawDot(cx, cy, 1, Color.white);
        }

        void DrawDot(int cx, int cy, int radius, Color color)
        {
            for (int y = -radius - 1; y <= radius + 1; y++)
            {
                for (int x = -radius - 1; x <= radius + 1; x++)
                {
                    int d = x * x + y * y;
                    if (d > (radius + 1) * (radius + 1)) continue;
                    if (d > radius * radius)
                    {
                        Plot(cx + x, cy + y, new Color(0.02f, 0.02f, 0.05f, 1f));
                        continue;
                    }
                    Plot(cx + x, cy + y, color);
                }
            }
        }

        void DrawLine(int x0, int y0, int x1, int y1, Color color)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dy = -Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int error = dx + dy;

            while (true)
            {
                Plot(x0, y0, color);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * error;
                if (e2 >= dy)
                {
                    error += dy;
                    x0 += sx;
                }
                if (e2 <= dx)
                {
                    error += dx;
                    y0 += sy;
                }
            }
        }

        void Plot(int x, int y, Color color)
        {
            if (x < 0 || y < 0 || x >= TexSize || y >= TexSize) return;
            _pixels[y * TexSize + x] = color;
        }
    }
}
