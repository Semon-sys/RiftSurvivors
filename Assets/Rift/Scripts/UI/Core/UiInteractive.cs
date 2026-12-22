using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Hover / press juice for any raycastable row or button: smooth unscaled-time scale pop,
    /// optional 9-slice art swap, optional border glow and a clamped tooltip. One component
    /// covers every view, so interactions feel identical across the whole game.
    /// </summary>
    public sealed class UiInteractive : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        public RectTransform ScaleTarget;
        public Image ArtTarget;
        public Image GlowTarget;
        public string NormalArt;
        public string HoverArt;
        public string PressedArt;
        public Color RestGlow = Color.clear;
        public Color HoverGlow = new Color(1f, 0.85f, 0.35f, 1f);
        public string Tooltip;
        public Font TooltipFont;

        public float HoverScale = UiTheme.HoverScale;

        float _scale = 1f;
        float _target = 1f;
        bool _hovering;
        Color _restColor = Color.white;

        /// <summary>Adds (or reuses) the component on a row and binds its art target.</summary>
        public static UiInteractive Attach(RectTransform target, Image art, Font font = null)
        {
            if (target == null) return null;
            var interactive = target.gameObject.GetComponent<UiInteractive>();
            if (interactive == null) interactive = target.gameObject.AddComponent<UiInteractive>();
            interactive.ScaleTarget = target;
            interactive.ArtTarget = art;
            interactive.TooltipFont = font;
            return interactive;
        }

        void OnDisable()
        {
            _scale = _target = 1f;
            _hovering = false;
            if (ScaleTarget != null) ScaleTarget.localScale = Vector3.one;
            UiTooltip.HideAll();
        }

        void Update()
        {
            if (ScaleTarget == null) return;
            if (Mathf.Abs(_scale - _target) < 0.001f)
            {
                if (!Mathf.Approximately(ScaleTarget.localScale.x, _target))
                    ScaleTarget.localScale = Vector3.one * _target;
                return;
            }

            float t = 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.0001f, UiTheme.HoverSeconds));
            _scale = Mathf.Lerp(_scale, _target, t);
            ScaleTarget.localScale = Vector3.one * _scale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovering = true;
            _target = HoverScale;
            if (ArtTarget != null) _restColor = ArtTarget.color;
            ApplyHover();
            if (!string.IsNullOrEmpty(Tooltip))
                UiTooltip.ShowText(transform.root, TooltipFont, Tooltip, eventData.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovering = false;
            _target = 1f;
            ApplyNormal();
            UiTooltip.HideAll();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _target = UiTheme.PressScale;
            if (!string.IsNullOrEmpty(PressedArt) && ArtTarget != null) ApplyArt(PressedArt, HoverGlow);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _target = _hovering ? HoverScale : 1f;
            if (_hovering) ApplyHover(); else ApplyNormal();
        }

        void ApplyHover()
        {
            if (ArtTarget == null) return;
            if (!string.IsNullOrEmpty(HoverArt)) UiFactory.ApplyArt(ArtTarget, HoverArt, _restColor);
            else ArtTarget.color = UiFactory.Brighten(_restColor);
            if (GlowTarget != null) GlowTarget.color = HoverGlow;
        }

        void ApplyNormal()
        {
            if (ArtTarget == null) return;
            if (!string.IsNullOrEmpty(NormalArt)) UiFactory.ApplyArt(ArtTarget, NormalArt, _restColor);
            else ArtTarget.color = _restColor;
            if (GlowTarget != null) GlowTarget.color = RestGlow;
        }

        void ApplyArt(string art, Color glow)
        {
            if (ArtTarget != null && !string.IsNullOrEmpty(art))
                UiFactory.ApplyArt(ArtTarget, art, ArtTarget.color);
            if (GlowTarget != null) GlowTarget.color = glow;
        }
    }
}
