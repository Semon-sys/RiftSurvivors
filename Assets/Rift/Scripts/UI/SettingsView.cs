using System;
using System.Collections.Generic;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Pointer-driven slider bar with zero Selectable keyboard focus stealing.
    /// Click or drag anywhere along the bar to emit a normalized 0..1 value.
    /// </summary>
    public sealed class UiSliderRelay : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public RectTransform Track;
        public Action<float> OnValueChanged;

        public void OnPointerDown(PointerEventData eventData) => Emit(eventData);
        public void OnDrag(PointerEventData eventData) => Emit(eventData);

        void Emit(PointerEventData eventData)
        {
            RectTransform rt = Track != null ? Track : transform as RectTransform;
            if (rt == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rt, eventData.position, eventData.pressEventCamera, out Vector2 local)) return;
            Rect rect = rt.rect;
            if (rect.width <= 0.001f) return;
            float t = Mathf.Clamp01((local.x - rect.xMin) / rect.width);
            OnValueChanged?.Invoke(t);
        }
    }

    /// <summary>
    /// 4-tab Sunlit Arcade Dungeon Settings suite (100% mouse-driven):
    /// GAMEPLAY, VIDEO, AUDIO, CONTROLS with draggable sliders, mute toggles,
    /// step buttons, and a pinned RESET DEFAULTS (Crimson #D93848) + BACK footer.
    /// </summary>
    public sealed class SettingsView
    {
        public static readonly string[] TabNames = { "GAMEPLAY", "VIDEO", "AUDIO", "CONTROLS" };
        public static readonly string[] ExtraLabels = Array.Empty<string>();

        enum RowKind { Toggle, Stepper, Slider, SliderWithMute }

        sealed class RowDef
        {
            public string Label;
            public RowKind Kind;
            public Func<string> GetValue;
            public Action<int> Step;
            public Func<float> GetNorm;
            public Action<float> SetNorm;
            public Func<bool> GetMuted;
            public Action ToggleMute;
        }

        sealed class RowUi
        {
            public GameObject Root;
            public Text Label;
            public Text Value;
            public Image SliderTrack;
            public Image SliderFill;
            public GameObject MuteBtn;
            public Image MuteBg;
            public Text MuteLabel;
        }

        readonly List<Image> _tabBgs = new List<Image>();
        readonly List<Text> _tabLabels = new List<Text>();
        readonly List<RowDef>[] _tabs = new List<RowDef>[4];
        readonly List<RowUi> _rowUis = new List<RowUi>();

        GameObject _root;
        Transform _rowsRoot;
        Font _font;
        int _activeTab;
        int _selected;

        public int TabCount => TabNames.Length;
        public int ActiveTab => _activeTab;

        public Action<int> RowClicked;
        public Action<int> ExtraClicked;
        public Action Changed;
        public Action ResetClicked;
        public Action BackClicked;

        public void Build(Transform parent, Font font)
        {
            _font = font;
            BuildTabDefs();

            _root = MakeRect("SettingsRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            MakeBackdrop(_root.transform, new Color(0.035f, 0.027f, 0.051f, 0.84f), true);

            Image ribbon = MakeSliced(_root.transform, "SetRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 418), new Vector2(680, 96));

            Text title = MakeHeadingAt(_root.transform, "SetTitle", "SETTINGS", 44, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 422), new Vector2(900, 72));
            AddGlow(title, UiTheme.Accent);

            // Outer obsidian-plum frame (#1B1624 with chunky #09070D border)
            Image outerBorder = MakePanel("SettingsBorder", _root.transform, UiTheme.Ink).GetComponent<Image>();
            Anchor(outerBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -24), new Vector2(1188, 732));
            outerBorder.raycastTarget = false;

            Image panel = MakePanel("SettingsPanel", outerBorder.transform, UiTheme.PanelFace).GetComponent<Image>();
            Stretch(panel.rectTransform);
            panel.rectTransform.offsetMin = new Vector2(3, 3);
            panel.rectTransform.offsetMax = new Vector2(-3, -3);
            panel.raycastTarget = false;

            // 4 mouse-clickable tabs across the top
            const float tabWidth = 276f;
            const float tabGap = 12f;
            float startX = -((TabNames.Length * tabWidth + (TabNames.Length - 1) * tabGap) * 0.5f) + tabWidth * 0.5f;
            for (int i = 0; i < TabNames.Length; i++)
            {
                int tabIndex = i;
                RectTransform tabBorder = MakePanel("Tab" + i + "Border", panel.transform, UiTheme.Ink);
                Anchor(tabBorder, new Vector2(0.5f, 1), new Vector2(startX + i * (tabWidth + tabGap), -44),
                    new Vector2(tabWidth, 56));
                tabBorder.GetComponent<Image>().raycastTarget = false;

                RectTransform tabRt = MakeRect("Tab" + i, tabBorder);
                Stretch(tabRt);
                tabRt.offsetMin = new Vector2(3, 3);
                tabRt.offsetMax = new Vector2(-3, -3);
                Image tabBg = tabRt.gameObject.AddComponent<Image>();
                tabBg.sprite = Square();
                tabBg.color = UiTheme.SecondaryFace;
                MakeClickable(tabBg, () => SelectTab(tabIndex));

                Text tabLabel = MakeText(tabRt, "Label", TabNames[i], 22, UiTheme.Parchment, TextAnchor.MiddleCenter, font);
                Stretch((RectTransform)tabLabel.transform);
                tabLabel.fontStyle = FontStyle.Bold;

                _tabBgs.Add(tabBg);
                _tabLabels.Add(tabLabel);
            }

            // Recessed content well
            RectTransform well = MakePanel("SettingsWell", panel.transform, UiTheme.PanelWell);
            well.anchorMin = new Vector2(0, 0);
            well.anchorMax = new Vector2(1, 1);
            well.offsetMin = new Vector2(28, 96);
            well.offsetMax = new Vector2(-28, -92);
            well.GetComponent<Image>().raycastTarget = false;

            _rowsRoot = well;

            // Pinned footer: RESET DEFAULTS (Crimson #D93848) + BACK
            BuildFooterButton(panel.transform, "ResetDefaults", "RESET DEFAULTS",
                new Vector2(-210, 48), new Vector2(340, 56), UiTheme.Danger, Color.white,
                () => ClickResetDefaults());

            BuildFooterButton(panel.transform, "SettingsBack", "BACK",
                new Vector2(210, 48), new Vector2(280, 56), UiTheme.SecondaryFace, UiTheme.Parchment,
                () => BackClicked?.Invoke());

            MakeTextAt(_root.transform, "SetHint", "CLICK OR DRAG TO ADJUST", 15,
                new Color(UiTheme.Text.r, UiTheme.Text.g, UiTheme.Text.b, 0.72f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -408), new Vector2(600, 24));

            SelectTab(0);
        }

        void BuildFooterButton(Transform parent, string name, string text, Vector2 pos, Vector2 size,
            Color face, Color textColor, Action onClick)
        {
            RectTransform border = MakePanel(name + "Border", parent, UiTheme.Ink);
            Anchor(border, new Vector2(0.5f, 0), pos, size);
            border.GetComponent<Image>().raycastTarget = false;

            RectTransform inner = MakeRect(name, border);
            Stretch(inner);
            inner.offsetMin = new Vector2(3, 3);
            inner.offsetMax = new Vector2(-3, -3);
            Image bg = inner.gameObject.AddComponent<Image>();
            bg.sprite = Square();
            bg.color = face;
            MakeClickable(bg, onClick);
            AddHoverPop(border, bg, 1.04f);

            Text label = MakeText(inner, "Label", text, 22, textColor, TextAnchor.MiddleCenter, _font);
            Stretch((RectTransform)label.transform);
            label.fontStyle = FontStyle.Bold;
            AddDepth(label, UiTheme.Ink, false);
        }

        void BuildTabDefs()
        {
            // Tab 0 — GAMEPLAY
            _tabs[0] = new List<RowDef>
            {
                Toggle("DAMAGE NUMBERS", () => GameSettings.DamageNumbers, v => GameSettings.DamageNumbers = v),
                Toggle("SPEEDOMETER HUD", () => GameSettings.Speedometer, v => GameSettings.Speedometer = v),
                Toggle("FPS COUNTER", () => GameSettings.FpsCounter, v => GameSettings.FpsCounter = v),
                Toggle("SHOW STAGE TIMER", () => GameSettings.ShowStageTimer, v => GameSettings.ShowStageTimer = v),
                Toggle("SHOW MINIMAP", () => GameSettings.ShowMinimap, v => GameSettings.ShowMinimap = v),
                Slider("SCREEN SHAKE", () => GameSettings.ScreenShake,
                    t => GameSettings.ScreenShake = Mathf.Round(t * 20f) / 20f,
                    () => Mathf.RoundToInt(GameSettings.ScreenShake * 100f) + "%",
                    d => GameSettings.ScreenShake = Mathf.Clamp01(GameSettings.ScreenShake + d * 0.1f)),
                Toggle("HIGH-SPEED FOV KICK", () => GameSettings.HighSpeedFovKick, v => GameSettings.HighSpeedFovKick = v),
                Stepper("MINIMAP ZOOM", () => GameSettings.MinimapZoomLabel,
                    d => GameSettings.MinimapZoom = (GameSettings.MinimapZoom + d + 3) % 3)
            };

            // Tab 1 — VIDEO
            _tabs[1] = new List<RowDef>
            {
                Stepper("DISPLAY MODE", () => GameSettings.DisplayModeLabel,
                    d => GameSettings.DisplayMode = (GameSettings.DisplayMode + d + 3) % 3),
                Stepper("RESOLUTION", () => GameSettings.ResolutionLabel,
                    d => GameSettings.ResolutionIndex = (GameSettings.ResolutionIndex + d + GameSettings.Resolutions.Length) % GameSettings.Resolutions.Length),
                Stepper("FPS CAP", () => GameSettings.FpsCapLabel,
                    d =>
                    {
                        int idx = Array.IndexOf(GameSettings.FpsCaps, GameSettings.FpsCap);
                        if (idx < 0) idx = 2;
                        idx = (idx + d + GameSettings.FpsCaps.Length) % GameSettings.FpsCaps.Length;
                        GameSettings.FpsCap = GameSettings.FpsCaps[idx];
                    }),
                Toggle("VSYNC", () => GameSettings.VSync, v => GameSettings.VSync = v),
                Slider("BASE FOV", () => Mathf.InverseLerp(65f, 105f, GameSettings.BaseFov),
                    t => GameSettings.BaseFov = Mathf.Round(Mathf.Lerp(65f, 105f, t)),
                    () => Mathf.RoundToInt(GameSettings.BaseFov) + "\u00B0",
                    d => GameSettings.BaseFov = Mathf.Clamp(GameSettings.BaseFov + d * 5f, 65f, 105f)),
                Stepper("SHADOWS", () => GameSettings.ShadowsLabel,
                    d => GameSettings.Shadows = (GameSettings.Shadows + d + 3) % 3),
                Stepper("UI SCALE", () => GameSettings.UiScaleLabel,
                    d => GameSettings.UiScale = (GameSettings.UiScale + d + 3) % 3)
            };

            // Tab 2 — AUDIO
            _tabs[2] = new List<RowDef>
            {
                SliderMute("MASTER VOLUME",
                    () => GameSettings.Master, t => GameSettings.Master = Mathf.Round(t * 20f) / 20f,
                    () => GameSettings.MasterMuted ? "MUTED" : Mathf.RoundToInt(GameSettings.Master * 100f) + "%",
                    d => GameSettings.Master = Mathf.Clamp01(GameSettings.Master + d * 0.1f),
                    () => GameSettings.MasterMuted, () => GameSettings.MasterMuted = !GameSettings.MasterMuted),
                SliderMute("MUSIC VOLUME",
                    () => GameSettings.Music, t => GameSettings.Music = Mathf.Round(t * 20f) / 20f,
                    () => GameSettings.MusicMuted ? "MUTED" : Mathf.RoundToInt(GameSettings.Music * 100f) + "%",
                    d => GameSettings.Music = Mathf.Clamp01(GameSettings.Music + d * 0.1f),
                    () => GameSettings.MusicMuted, () => GameSettings.MusicMuted = !GameSettings.MusicMuted),
                SliderMute("SFX VOLUME",
                    () => GameSettings.Sfx, t => GameSettings.Sfx = Mathf.Round(t * 20f) / 20f,
                    () => GameSettings.SfxMuted ? "MUTED" : Mathf.RoundToInt(GameSettings.Sfx * 100f) + "%",
                    d => GameSettings.Sfx = Mathf.Clamp01(GameSettings.Sfx + d * 0.1f),
                    () => GameSettings.SfxMuted, () => GameSettings.SfxMuted = !GameSettings.SfxMuted),
                Toggle("UI CLICK SOUNDS", () => GameSettings.UiClickSounds, v => GameSettings.UiClickSounds = v),
                Toggle("MUTE WHEN UNFOCUSED", () => GameSettings.MuteWhenUnfocused, v => GameSettings.MuteWhenUnfocused = v)
            };

            // Tab 3 — CONTROLS
            _tabs[3] = new List<RowDef>
            {
                Slider("MOUSE SENSITIVITY", () => Mathf.InverseLerp(0.2f, 3f, GameSettings.Sensitivity),
                    t => GameSettings.Sensitivity = Mathf.Round(Mathf.Lerp(0.2f, 3f, t) * 10f) / 10f,
                    () => GameSettings.Sensitivity.ToString("0.0") + "x",
                    d => GameSettings.Sensitivity = Mathf.Clamp(Mathf.Round((GameSettings.Sensitivity + d * 0.1f) * 10f) / 10f, 0.2f, 3f)),
                Toggle("INVERT Y-AXIS", () => GameSettings.InvertY, v => GameSettings.InvertY = v),
                Slider("CAMERA DISTANCE", () => Mathf.InverseLerp(4.5f, 12f, GameSettings.CameraDistance),
                    t => GameSettings.CameraDistance = Mathf.Round(Mathf.Lerp(4.5f, 12f, t) * 2f) / 2f,
                    () => GameSettings.CameraDistance.ToString("0.0") + "m",
                    d => GameSettings.CameraDistance = Mathf.Clamp(GameSettings.CameraDistance + d * 0.5f, 4.5f, 12f)),
                Stepper("CROUCH / SLIDE MODE", () => GameSettings.CrouchSlideToggle ? "TOGGLE" : "HOLD",
                    _ => GameSettings.CrouchSlideToggle = !GameSettings.CrouchSlideToggle),
                Toggle("SCROLL-WHEEL B-HOP", () => GameSettings.ScrollWheelBhop, v => GameSettings.ScrollWheelBhop = v)
            };
        }

        static RowDef Toggle(string label, Func<bool> get, Action<bool> set) => new RowDef
        {
            Label = label,
            Kind = RowKind.Toggle,
            GetValue = () => get() ? "ON" : "OFF",
            Step = _ => set(!get())
        };

        static RowDef Stepper(string label, Func<string> value, Action<int> step) => new RowDef
        {
            Label = label,
            Kind = RowKind.Stepper,
            GetValue = value,
            Step = step
        };

        static RowDef Slider(string label, Func<float> getNorm, Action<float> setNorm, Func<string> value, Action<int> step) => new RowDef
        {
            Label = label,
            Kind = RowKind.Slider,
            GetNorm = getNorm,
            SetNorm = setNorm,
            GetValue = value,
            Step = step
        };

        static RowDef SliderMute(string label, Func<float> getNorm, Action<float> setNorm, Func<string> value,
            Action<int> step, Func<bool> getMuted, Action toggleMute) => new RowDef
        {
            Label = label,
            Kind = RowKind.SliderWithMute,
            GetNorm = getNorm,
            SetNorm = setNorm,
            GetValue = value,
            Step = step,
            GetMuted = getMuted,
            ToggleMute = toggleMute
        };

        public void SelectTab(int tabIndex)
        {
            _activeTab = Mathf.Clamp(tabIndex, 0, TabNames.Length - 1);
            _selected = 0;
            RebuildTabRows();
            Render();
        }

        public int CurrentTabRowCount => _tabs[_activeTab] != null ? _tabs[_activeTab].Count : 0;

        public void ClickRow(int rowIndex)
        {
            List<RowDef> defs = _tabs[_activeTab];
            if (defs == null || rowIndex < 0 || rowIndex >= defs.Count) return;
            _selected = rowIndex;
            defs[rowIndex].Step?.Invoke(1);
            NotifyChanged(rowIndex);
        }

        public void ClickResetDefaults()
        {
            GameSettings.ResetToDefaults();
            ResetClicked?.Invoke();
            Changed?.Invoke();
            Render();
        }

        void NotifyChanged(int rowIndex)
        {
            GameSettings.Save();
            Render();
            Changed?.Invoke();
            RowClicked?.Invoke(rowIndex);
        }

        void RebuildTabRows()
        {
            List<RowDef> defs = _tabs[_activeTab];
            while (_rowUis.Count < defs.Count) _rowUis.Add(BuildRowUi(_rowUis.Count));
            for (int i = 0; i < _rowUis.Count; i++)
                _rowUis[i].Root.SetActive(i < defs.Count);
        }

        RowUi BuildRowUi(int index)
        {
            var ui = new RowUi();
            const float rowHeight = 58f;
            const float gap = 8f;
            float y = -20f - index * (rowHeight + gap);

            RectTransform rowBorder = MakePanel("SetRow" + index, _rowsRoot, UiTheme.Ink);
            Place(rowBorder, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1076, rowHeight));
            rowBorder.GetComponent<Image>().raycastTarget = false;
            ui.Root = rowBorder.gameObject;

            RectTransform inner = MakeRect("Inner", rowBorder);
            Stretch(inner);
            inner.offsetMin = new Vector2(3, 3);
            inner.offsetMax = new Vector2(-3, -3);
            Image bg = inner.gameObject.AddComponent<Image>();
            bg.sprite = Square();
            bg.color = UiTheme.SecondaryFace;
            int idx = index;
            MakeClickable(bg, () => ClickRow(idx));

            ui.Label = MakeText(inner, "Label", "", 21, UiTheme.Parchment, TextAnchor.MiddleLeft, _font);
            Place((RectTransform)ui.Label.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(440, 42));
            ui.Label.fontStyle = FontStyle.Bold;

            // Slider track (shown on Slider / SliderWithMute rows)
            RectTransform trackRt = MakeRect("SliderTrack", inner);
            Place(trackRt, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-240, 0), new Vector2(280, 22));
            ui.SliderTrack = trackRt.gameObject.AddComponent<Image>();
            ui.SliderTrack.sprite = Square();
            ui.SliderTrack.color = UiTheme.Ink;
            var relay = trackRt.gameObject.AddComponent<UiSliderRelay>();
            relay.Track = trackRt;
            relay.OnValueChanged = t =>
            {
                List<RowDef> defs = _tabs[_activeTab];
                if (idx >= defs.Count || defs[idx].SetNorm == null) return;
                _selected = idx;
                defs[idx].SetNorm(t);
                NotifyChanged(idx);
            };

            RectTransform fillRt = MakeRect("Fill", trackRt);
            fillRt.anchorMin = new Vector2(0, 0);
            fillRt.anchorMax = new Vector2(1, 1);
            fillRt.offsetMin = new Vector2(2, 2);
            fillRt.offsetMax = new Vector2(-2, -2);
            ui.SliderFill = fillRt.gameObject.AddComponent<Image>();
            ui.SliderFill.sprite = Square();
            ui.SliderFill.color = UiTheme.CtaFace;
            ui.SliderFill.type = Image.Type.Filled;
            ui.SliderFill.fillMethod = Image.FillMethod.Horizontal;
            ui.SliderFill.raycastTarget = false;

            // Mute toggle button (shown on SliderWithMute rows)
            RectTransform muteRt = MakeRect("MuteBtn", inner);
            Place(muteRt, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-536, 0), new Vector2(88, 34));
            ui.MuteBg = muteRt.gameObject.AddComponent<Image>();
            ui.MuteBg.sprite = Square();
            ui.MuteBg.color = UiTheme.SecondaryHoverFace;
            MakeClickable(ui.MuteBg, () =>
            {
                List<RowDef> defs = _tabs[_activeTab];
                if (idx >= defs.Count || defs[idx].ToggleMute == null) return;
                _selected = idx;
                defs[idx].ToggleMute();
                NotifyChanged(idx);
            });
            ui.MuteLabel = MakeText(muteRt, "MuteLabel", "MUTE", 14, UiTheme.Parchment, TextAnchor.MiddleCenter, _font);
            Stretch((RectTransform)ui.MuteLabel.transform);
            ui.MuteLabel.fontStyle = FontStyle.Bold;
            ui.MuteBtn = muteRt.gameObject;

            // Stepper value readout
            ui.Value = MakeText(inner, "Value", "", 21, UiTheme.Accent, TextAnchor.MiddleRight, _font);
            Place((RectTransform)ui.Value.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(204, 40));
            ui.Value.fontStyle = FontStyle.Bold;

            return ui;
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        public void Refresh(int selected)
        {
            _selected = selected;
            RebuildTabRows();
            Render();
        }

        void Render()
        {
            for (int i = 0; i < _tabBgs.Count; i++)
            {
                bool active = i == _activeTab;
                _tabBgs[i].color = active ? UiTheme.CtaFace : UiTheme.SecondaryFace;
                _tabLabels[i].color = active ? UiTheme.Ink : UiTheme.Parchment;
                _tabLabels[i].fontStyle = FontStyle.Bold;
            }

            List<RowDef> defs = _tabs[_activeTab];
            if (defs == null) return;
            for (int i = 0; i < _rowUis.Count; i++)
            {
                if (i >= defs.Count) continue;
                RowDef def = defs[i];
                RowUi ui = _rowUis[i];
                bool isSelected = i == _selected;
                bool hasSlider = def.Kind == RowKind.Slider || def.Kind == RowKind.SliderWithMute;
                bool hasMute = def.Kind == RowKind.SliderWithMute;

                ui.Label.text = def.Label;
                ui.Label.color = isSelected ? UiTheme.Accent : UiTheme.Parchment;
                ui.Value.text = def.GetValue();
                ui.Value.color = UiTheme.Cyan;

                ui.SliderTrack.gameObject.SetActive(hasSlider);
                if (hasSlider && def.GetNorm != null)
                {
                    ui.SliderFill.fillAmount = Mathf.Clamp01(def.GetNorm());
                    bool muted = hasMute && def.GetMuted != null && def.GetMuted();
                    ui.SliderFill.color = muted ? UiTheme.Danger : UiTheme.CtaFace;
                }

                ui.MuteBtn.SetActive(hasMute);
                if (hasMute && def.GetMuted != null)
                {
                    bool muted = def.GetMuted();
                    ui.MuteBg.color = muted ? UiTheme.Danger : UiTheme.SecondaryHoverFace;
                    ui.MuteLabel.text = muted ? "MUTED" : "MUTE";
                    ui.MuteLabel.color = UiTheme.Parchment;
                }
            }
        }
    }
}
