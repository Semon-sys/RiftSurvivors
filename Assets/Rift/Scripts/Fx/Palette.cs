using UnityEngine;

namespace RiftSurvivors.Fx
{
    public static class Palette
    {
        public static readonly Color Cyan = new Color(0.10f, 0.95f, 1.00f);
        public static readonly Color Magenta = new Color(1.00f, 0.15f, 0.75f);
        public static readonly Color Lime = new Color(0.55f, 1.00f, 0.20f);
        public static readonly Color Amber = new Color(1.00f, 0.70f, 0.10f);
        public static readonly Color Violet = new Color(0.65f, 0.30f, 1.00f);
        public static readonly Color Red = new Color(1.00f, 0.20f, 0.25f);
        public static readonly Color Bg = new Color(0.012f, 0.016f, 0.045f);
        public static readonly Color Ground = new Color(0.035f, 0.04f, 0.075f);
        public static readonly Color Panel = new Color(0.02f, 0.03f, 0.08f, 0.92f);

        public static Color A(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }
    }
}
