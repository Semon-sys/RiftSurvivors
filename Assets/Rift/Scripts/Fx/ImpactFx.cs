using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Enemy hit. Two-frame anticipation, a five-frame white contact star, a jagged body burst that
    /// dissolves through noise, shards with gravity and spin, sparks and a low dust exit.
    /// </summary>
    public static class ImpactFx
    {
        const int Shards = 6;
        const int Sparks = 2;
        static readonly Color Core = new Color(1f, 0.97f, 0.9f, 1f);
        static readonly Color Dust = new Color(0.72f, 0.68f, 0.62f, 0.55f);

        public static void Spawn(Vector3 position, Color color, float scale)
        {
            scale = Mathf.Max(0.05f, scale);
            GameObject root = RiftFxPool.Rent("impact");
            RiftFxPlayer player = root.GetComponent<RiftFxPlayer>() ?? Build(root);

            Vector3 toCamera = Camera.main != null ? Camera.main.transform.position - position : Vector3.back * 10f;
            root.transform.SetPositionAndRotation(position,
                toCamera.sqrMagnitude > 0.001f ? Quaternion.LookRotation(toCamera.normalized, Vector3.up) : Quaternion.identity);
            root.transform.localScale = Vector3.one * (0.9f * scale);

            Configure(player, color, scale);
            player.Begin("impact", 0.34f);
        }

        static RiftFxPlayer Build(GameObject root)
        {
            var player = root.AddComponent<RiftFxPlayer>();
            Material alpha = RiftFxMaterials.Painted("fx_soft");
            Material burst = RiftFxMaterials.Painted("fx_burst");
            Material star = RiftFxMaterials.Painted("fx_star", additive: true);
            Material spark = RiftFxMaterials.Painted("fx_spark", additive: true);
            Material solid = RiftFxMaterials.Painted(null);

            player.AddPart(root.transform, alpha, FxMeshLibrary.Quad);                 // 0 anticipation
            player.AddPart(root.transform, star, FxMeshLibrary.Quad);                  // 1 contact
            player.AddPart(root.transform, burst, FxMeshLibrary.Quad);                 // 2 body burst
            for (int i = 0; i < Shards; i++)
                player.AddPart(root.transform, solid, FxMeshLibrary.Box);              // 3.. shards
            for (int i = 0; i < Sparks; i++)
                player.AddPart(root.transform, spark, FxMeshLibrary.Quad);             // sparks
            player.AddPart(root.transform, alpha, FxMeshLibrary.Quad);                 // dust
            return player;
        }

        static void Configure(RiftFxPlayer player, Color color, float scale)
        {
            FxPart anticipation = player.Parts[0];
            anticipation.Delay = 0f;
            anticipation.Life = 0.07f;
            anticipation.Scale0 = Vector3.one * 0.2f;
            anticipation.Scale1 = Vector3.one * 0.55f;
            anticipation.Color0 = new Color(Core.r, Core.g, Core.b, 0.5f);
            anticipation.Color1 = new Color(Core.r, Core.g, Core.b, 0f);
            anticipation.FadeIn = 0.2f;
            anticipation.FadeOut = 0.7f;

            FxPart contact = player.Parts[1];
            contact.Delay = 0.033f;
            contact.Life = 0.10f;
            contact.Scale0 = Vector3.one * 0.45f;
            contact.Scale1 = Vector3.one * 1.0f;
            contact.Color0 = Core;
            contact.Color1 = new Color(Core.r, Core.g, Core.b, 0f);
            contact.Spin = new Vector3(0f, 0f, 90f);
            contact.FadeIn = 0.05f;
            contact.FadeOut = 0.65f;

            FxPart body = player.Parts[2];
            body.Delay = 0.033f;
            body.Life = 0.17f;
            body.Scale0 = Vector3.one * 0.5f;
            body.Scale1 = Vector3.one * 1.25f;
            body.Color0 = color;
            body.Color1 = new Color(color.r, color.g, color.b, 0.35f);
            body.Erosion0 = 0f;
            body.Erosion1 = 0.85f;
            body.Spin = new Vector3(0f, 0f, -35f);
            body.FadeIn = 0.05f;
            body.FadeOut = 0.6f;

            for (int i = 0; i < Shards; i++)
            {
                FxPart shard = player.Parts[3 + i];
                float angle = i / (float)Shards * Mathf.PI * 2f + 0.35f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0.45f + 0.2f * (i & 1), Mathf.Sin(angle)).normalized;
                shard.Delay = 0.033f;
                shard.Life = 0.20f;
                shard.Pos0 = Vector3.zero;
                shard.Pos1 = dir * (0.12f * scale);
                shard.Vel = dir * (2.4f * Mathf.Max(0.6f, scale));
                shard.Gravity = 5f;
                shard.Spin = new Vector3(220f + i * 37f, 160f + i * 53f, 90f + i * 29f);
                shard.Scale0 = Vector3.one * (0.055f + 0.012f * (i % 3));
                shard.Scale1 = Vector3.one * 0.012f;
                shard.Color0 = i % 3 == 0 ? Core : color;
                shard.Color1 = new Color(color.r, color.g, color.b, 0f);
                shard.FadeIn = 0.05f;
                shard.FadeOut = 0.5f;
            }

            for (int i = 0; i < Sparks; i++)
            {
                FxPart spark = player.Parts[3 + Shards + i];
                float angle = i * Mathf.PI + 0.9f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0.8f, Mathf.Sin(angle)).normalized;
                spark.Delay = 0.05f;
                spark.Life = 0.15f;
                spark.Pos0 = Vector3.zero;
                spark.Pos1 = dir * 0.2f;
                spark.Vel = dir * 2.8f;
                spark.Gravity = 3.4f;
                spark.Scale0 = Vector3.one * 0.5f;
                spark.Scale1 = Vector3.one * 0.12f;
                spark.Color0 = Core;
                spark.Color1 = new Color(Core.r, Core.g, Core.b, 0f);
                spark.FadeIn = 0.05f;
                spark.FadeOut = 0.5f;
            }

            FxPart dust = player.Parts[3 + Shards + Sparks];
            dust.Delay = 0.09f;
            dust.Life = 0.22f;
            dust.Pos0 = Vector3.zero;
            dust.Pos1 = Vector3.up * 0.12f;
            dust.Vel = Vector3.up * 0.25f;
            dust.Scale0 = Vector3.one * 0.35f;
            dust.Scale1 = Vector3.one * 0.9f;
            dust.Color0 = Dust;
            dust.Color1 = new Color(Dust.r, Dust.g, Dust.b, 0f);
            dust.FadeIn = 0.15f;
            dust.FadeOut = 0.7f;
        }
    }
}
