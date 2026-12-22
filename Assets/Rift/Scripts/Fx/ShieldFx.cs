using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Dash shield. A fresnel sphere pops with overshoot, a scan band sweeps it, then the shell
    /// breaks into tumbling spherical fragments with sparks. Covers the 0.35 s dash i-frames.
    /// </summary>
    public static class ShieldFx
    {
        static readonly Color Core = new Color(0.85f, 1f, 1f, 1f);
        const int Fragments = 6;

        public static void Spawn(Vector3 position, float radius, Color color)
        {
            radius = Mathf.Max(0.4f, radius);
            GameObject root = RiftFxPool.Rent("shield");
            RiftFxPlayer player = root.GetComponent<RiftFxPlayer>() ?? Build(root);

            root.transform.SetPositionAndRotation(position, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            Configure(player, color, radius);
            player.Begin("shield", 0.46f);
        }

        static RiftFxPlayer Build(GameObject root)
        {
            var player = root.AddComponent<RiftFxPlayer>();
            Material shell = RiftFxMaterials.Shell();
            Material star = RiftFxMaterials.Painted("fx_star", additive: true);
            Material ring = RiftFxMaterials.Painted("fx_ring", additive: true);
            Material spark = RiftFxMaterials.Painted("fx_spark", additive: true);

            player.AddPart(root.transform, shell, FxMeshLibrary.Sphere, shell: true); // 0 shell
            FxPart glint = player.AddPart(root.transform, star, FxMeshLibrary.Quad);   // 1 glint
            glint.Pos0 = Vector3.up * 0.9f;
            glint.Pos1 = glint.Pos0;
            FxPart equator = player.AddPart(root.transform, ring, FxMeshLibrary.Quad); // 2 equator
            equator.BaseRot = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < Fragments; i++)
                player.AddPart(root.transform, shell, FxMeshLibrary.Sphere, shell: true); // 3.. fragments
            for (int i = 0; i < 3; i++)
                player.AddPart(root.transform, spark, FxMeshLibrary.Quad);
            return player;
        }

        static void Configure(RiftFxPlayer player, Color color, float radius)
        {
            FxPart shell = player.Parts[0];
            shell.Delay = 0f;
            shell.Life = 0.32f;
            shell.Scale0 = Vector3.one * (radius * 1.55f);
            shell.Scale1 = Vector3.one * (radius * 2f);
            shell.Color0 = color;
            shell.Color1 = new Color(color.r, color.g, color.b, 0.35f);
            shell.Erosion0 = 0f;
            shell.Erosion1 = 0.35f;
            shell.Scan0 = -0.1f;
            shell.Scan1 = 1.1f;
            shell.FadeIn = 0.08f;
            shell.FadeOut = 0.5f;

            FxPart glint = player.Parts[1];
            glint.Delay = 0f;
            glint.Life = 0.12f;
            glint.Scale0 = Vector3.one * 0.4f;
            glint.Scale1 = Vector3.one * 1.1f;
            glint.Color0 = Core;
            glint.Color1 = new Color(Core.r, Core.g, Core.b, 0f);
            glint.FadeIn = 0.05f;
            glint.FadeOut = 0.6f;

            FxPart equator = player.Parts[2];
            equator.Delay = 0.02f;
            equator.Life = 0.2f;
            equator.Pos0 = Vector3.up * 0.9f;
            equator.Pos1 = equator.Pos0;
            equator.Scale0 = Vector3.one * (radius * 1.6f);
            equator.Scale1 = Vector3.one * (radius * 2.2f);
            equator.Color0 = color;
            equator.Color1 = new Color(color.r, color.g, color.b, 0f);
            equator.FadeIn = 0.05f;
            equator.FadeOut = 0.7f;

            for (int i = 0; i < Fragments; i++)
            {
                FxPart fragment = player.Parts[3 + i];
                float angle = i / (float)Fragments * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0.35f + 0.25f * (i % 2), Mathf.Sin(angle)).normalized;
                fragment.Delay = 0.3f;
                fragment.Life = 0.16f;
                fragment.Pos0 = dir * radius * 0.55f + Vector3.up * 0.9f;
                fragment.Pos1 = dir * radius * 1.15f + Vector3.up * 0.9f;
                fragment.Vel = dir * 0.8f;
                fragment.Scale0 = Vector3.one * (radius * 0.55f);
                fragment.Scale1 = Vector3.one * (radius * 0.3f);
                fragment.Spin = new Vector3(180f + i * 40f, 120f + i * 60f, 90f + i * 30f);
                fragment.Color0 = color;
                fragment.Color1 = new Color(color.r, color.g, color.b, 0f);
                fragment.Erosion0 = 0.1f;
                fragment.Erosion1 = 1f;
                fragment.FadeIn = 0.05f;
                fragment.FadeOut = 0.7f;
            }

            for (int i = 0; i < 3; i++)
            {
                FxPart spark = player.Parts[3 + Fragments + i];
                float angle = i / 3f * Mathf.PI * 2f + 0.5f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0.6f, Mathf.Sin(angle)).normalized;
                spark.Delay = 0.3f;
                spark.Life = 0.14f;
                spark.Pos0 = Vector3.up * 0.9f;
                spark.Pos1 = spark.Pos0 + dir * 0.3f;
                spark.Vel = dir * 2.2f;
                spark.Gravity = 4f;
                spark.Scale0 = Vector3.one * 0.4f;
                spark.Scale1 = Vector3.one * 0.08f;
                spark.Color0 = Core;
                spark.Color1 = new Color(color.r, color.g, color.b, 0f);
                spark.FadeIn = 0.05f;
                spark.FadeOut = 0.6f;
            }
        }
    }
}
