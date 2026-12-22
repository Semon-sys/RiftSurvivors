using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Ground shockwave ring: ink backing, saturated body that erodes, an additive inner ring,
    /// a lingering scorch decal and upward sparks. Scales with the requested radius.
    /// </summary>
    public static class NovaFx
    {
        static readonly Color Core = new Color(1f, 0.97f, 0.92f, 1f);
        static readonly Color Ink = new Color(0.012f, 0.014f, 0.03f, 1f);
        const int Sparks = 8;

        public static void Spawn(Vector3 position, float radius, Color color)
        {
            radius = Mathf.Max(0.25f, radius);
            GameObject root = RiftFxPool.Rent("nova");
            RiftFxPlayer player = root.GetComponent<RiftFxPlayer>() ?? Build(root);

            root.transform.SetPositionAndRotation(position, Quaternion.identity);
            root.transform.localScale = Vector3.one * radius;

            Configure(player, color);
            player.Begin("nova", 0.62f);
        }

        static RiftFxPlayer Build(GameObject root)
        {
            var player = root.AddComponent<RiftFxPlayer>();
            Material alpha = RiftFxMaterials.Painted("fx_ring");
            Material additive = RiftFxMaterials.Painted("fx_ring", additive: true);
            Material soft = RiftFxMaterials.Painted("fx_soft");
            Material spark = RiftFxMaterials.Painted("fx_spark", additive: true);

            FxPart scorch = player.AddPart(root.transform, soft, FxMeshLibrary.Quad);
            scorch.BaseRot = Quaternion.Euler(90f, 0f, 0f);
            FxPart ink = player.AddPart(root.transform, alpha, FxMeshLibrary.Quad);
            ink.BaseRot = Quaternion.Euler(90f, 0f, 0f);
            FxPart body = player.AddPart(root.transform, alpha, FxMeshLibrary.Quad);
            body.BaseRot = Quaternion.Euler(90f, 0f, 0f);
            FxPart inner = player.AddPart(root.transform, additive, FxMeshLibrary.Quad);
            inner.BaseRot = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < Sparks; i++)
                player.AddPart(root.transform, spark, FxMeshLibrary.Quad);
            return player;
        }

        static void Configure(RiftFxPlayer player, Color color)
        {
            FxPart scorch = player.Parts[0];
            scorch.Delay = 0f;
            scorch.Life = 0.6f;
            scorch.Pos0 = Vector3.up * 0.02f;
            scorch.Pos1 = scorch.Pos0;
            scorch.Scale0 = Vector3.one * 0.7f;
            scorch.Scale1 = Vector3.one * 1.25f;
            scorch.Color0 = new Color(0.02f, 0.02f, 0.04f, 0.5f);
            scorch.Color1 = new Color(0.02f, 0.02f, 0.04f, 0f);
            scorch.FadeIn = 0.05f;
            scorch.FadeOut = 0.9f;

            FxPart ink = player.Parts[1];
            ink.Delay = 0f;
            ink.Life = 0.5f;
            ink.Pos0 = Vector3.up * 0.04f;
            ink.Pos1 = ink.Pos0;
            ink.Scale0 = Vector3.one * 0.45f;
            ink.Scale1 = Vector3.one * 1.35f;
            ink.Color0 = Ink;
            ink.Color1 = new Color(Ink.r, Ink.g, Ink.b, 0f);
            ink.FadeIn = 0.05f;
            ink.FadeOut = 0.8f;

            FxPart body = player.Parts[2];
            body.Delay = 0.01f;
            body.Life = 0.42f;
            body.Pos0 = Vector3.up * 0.05f;
            body.Pos1 = body.Pos0;
            body.Scale0 = Vector3.one * 0.3f;
            body.Scale1 = Vector3.one * 1.15f;
            body.Color0 = color;
            body.Color1 = new Color(color.r, color.g, color.b, 0.4f);
            body.Erosion0 = 0f;
            body.Erosion1 = 0.65f;
            body.FadeIn = 0.05f;
            body.FadeOut = 0.75f;

            FxPart inner = player.Parts[3];
            inner.Delay = 0.02f;
            inner.Life = 0.3f;
            inner.Pos0 = Vector3.up * 0.06f;
            inner.Pos1 = inner.Pos0;
            inner.Scale0 = Vector3.one * 0.2f;
            inner.Scale1 = Vector3.one * 0.62f;
            inner.Color0 = Core;
            inner.Color1 = new Color(Core.r, Core.g, Core.b, 0f);
            inner.FadeIn = 0.05f;
            inner.FadeOut = 0.7f;

            for (int i = 0; i < Sparks; i++)
            {
                FxPart spark = player.Parts[4 + i];
                float angle = i / (float)Sparks * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                spark.Delay = 0.02f + (i % 3) * 0.01f;
                spark.Life = 0.26f;
                spark.Pos0 = dir * 0.8f + Vector3.up * 0.1f;
                spark.Pos1 = dir * 1.05f + Vector3.up * 0.1f;
                spark.Vel = dir * 1.6f + Vector3.up * 1.7f;
                spark.Gravity = 5f;
                spark.Scale0 = Vector3.one * 0.35f;
                spark.Scale1 = Vector3.one * 0.08f;
                spark.Color0 = Core;
                spark.Color1 = new Color(color.r, color.g, color.b, 0f);
                spark.FadeIn = 0.05f;
                spark.FadeOut = 0.6f;
            }
        }
    }
}
