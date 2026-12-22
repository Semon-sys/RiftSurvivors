using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Warrior sword arc. One ribbon in the 3D swing plane read at three widths - dim afterimage,
    /// saturated body, white-hot edge - plus a cel crescent. The band lies in local XZ at radius 1
    /// and the root scales by the requested radius. Three swing planes cycle per swing.
    /// </summary>
    public static class SlashFx
    {
        static readonly Color Core = new Color(1f, 0.96f, 0.86f, 1f);
        static readonly Vector3[] Tilts =
        {
            new Vector3(-18f, 0f, 0f),   // flat sweep
            new Vector3(-42f, 0f, 28f),  // rising diagonal
            new Vector3(-72f, 0f, -12f), // overhead cut
        };

        public static void Spawn(Vector3 position, Vector3 forward, float radius, Color color, int variant)
        {
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.y = 0f;
            radius = Mathf.Max(0.25f, radius);

            GameObject root = RiftFxPool.Rent("arc");
            RiftFxPlayer player = root.GetComponent<RiftFxPlayer>() ?? Build(root);

            Vector3 tilt = Tilts[Mathf.Abs(variant) % Tilts.Length];
            root.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(forward.normalized, Vector3.up) * Quaternion.Euler(tilt));
            root.transform.localScale = Vector3.one * radius;

            float duration = radius >= 3.2f ? 0.55f : 0.40f;
            Configure(player, color, duration, radius >= 3.2f);
            player.Begin("arc", duration);
        }

        static RiftFxPlayer Build(GameObject root)
        {
            var player = root.AddComponent<RiftFxPlayer>();
            Material body = RiftFxMaterials.Painted("fx_arc_gradient");
            Material hot = RiftFxMaterials.Painted("fx_arc_gradient", additive: true);
            Material crescent = RiftFxMaterials.Painted("fx_crescent", additive: true);
            player.AddPart(root.transform, body, FxMeshLibrary.ArcStrip);                 // 0 afterimage
            player.AddPart(root.transform, body, FxMeshLibrary.ArcStrip);                 // 1 body
            player.AddPart(root.transform, hot, FxMeshLibrary.ArcStripWidth(0.06f));      // 2 hot edge
            FxPart cel = player.AddPart(root.transform, crescent, FxMeshLibrary.Quad);    // 3 crescent
            cel.BaseRot = Quaternion.Euler(90f, 0f, 0f);
            cel.Pos0 = new Vector3(0.97f, 0.02f, 0.10f);
            cel.Pos1 = cel.Pos0;
            return player;
        }

        static void Configure(RiftFxPlayer player, Color color, float duration, bool heavy)
        {
            Color dim = color;
            dim.a = 0.45f;

            FxPart after = player.Parts[0];
            after.Delay = 0.015f;
            after.Life = duration * 0.78f;
            after.Scale0 = Vector3.one * 1.02f;
            after.Scale1 = Vector3.one * 1.16f;
            after.Color0 = dim;
            after.Color1 = new Color(color.r, color.g, color.b, 0f);
            after.Erosion0 = 0f;
            after.Erosion1 = 0.75f;
            after.FadeIn = 0.05f;
            after.FadeOut = 0.85f;

            FxPart body = player.Parts[1];
            body.Delay = 0f;
            body.Life = duration * 0.9f;
            body.Scale0 = Vector3.one;
            body.Scale1 = Vector3.one * 1.06f;
            body.Color0 = new Color(color.r, color.g, color.b, 0.95f);
            body.Color1 = new Color(color.r, color.g, color.b, 0.55f);
            body.Erosion0 = 0f;
            body.Erosion1 = heavy ? 0.6f : 0.45f;
            body.FadeIn = 0.04f;
            body.FadeOut = 0.72f;

            FxPart edge = player.Parts[2];
            edge.Delay = 0f;
            edge.Life = duration * 0.34f;
            edge.Scale0 = Vector3.one * 0.99f;
            edge.Scale1 = Vector3.one * 1.01f;
            edge.Color0 = Core;
            edge.Color1 = new Color(Core.r, Core.g, Core.b, 0f);
            edge.Erosion0 = 0f;
            edge.Erosion1 = 0.9f;
            edge.FadeIn = 0.05f;
            edge.FadeOut = 0.6f;

            FxPart cel = player.Parts[3];
            cel.Delay = 0.035f;
            cel.Life = duration * 0.38f;
            cel.Scale0 = Vector3.one * 0.55f;
            cel.Scale1 = Vector3.one * 0.75f;
            cel.Color0 = new Color(Core.r, Core.g, Core.b, 0.9f);
            cel.Color1 = new Color(Core.r, Core.g, Core.b, 0f);
            cel.FadeIn = 0.1f;
            cel.FadeOut = 0.8f;
        }
    }
}
