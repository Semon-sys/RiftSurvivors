using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Heal: no impact frame. A floor seal unfolds, a soft column scrolls up, rings and plus signs
    /// rise, motes drift and the body blooms gently. Small variant for pickups, large for big heals.
    /// </summary>
    public static class HealFx
    {
        static readonly Color Core = new Color(0.88f, 1f, 0.9f, 1f);
        static readonly Color Body = new Color(0.43f, 1f, 0.67f, 1f);
        const int PlusCount = 5;
        const int Motes = 6;

        public static void Spawn(Vector3 position, bool large)
        {
            float duration = large ? 1.7f : 0.8f;
            GameObject root = RiftFxPool.Rent("heal");
            RiftFxPlayer player = root.GetComponent<RiftFxPlayer>() ?? Build(root);

            Vector3 toCamera = Camera.main != null ? Camera.main.transform.position - position : Vector3.back * 10f;
            toCamera.y = 0f;
            Quaternion facing = toCamera.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(toCamera.normalized, Vector3.up)
                : Quaternion.identity;

            root.transform.SetPositionAndRotation(position, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            Configure(player, duration, facing);
            player.Begin("heal", duration);
        }

        static RiftFxPlayer Build(GameObject root)
        {
            var player = root.AddComponent<RiftFxPlayer>();
            Material alpha = RiftFxMaterials.Painted("fx_soft");
            Material rune = RiftFxMaterials.Painted("fx_rune");
            Material ring = RiftFxMaterials.Painted("fx_ring", additive: true);
            Material plus = RiftFxMaterials.Painted("fx_plus", additive: true);

            player.AddPart(root.transform, rune, FxMeshLibrary.Quad);   // 0 seal
            player.AddPart(root.transform, alpha, FxMeshLibrary.Quad);  // 1 floor glow
            player.AddPart(root.transform, alpha, FxMeshLibrary.Quad);  // 2 column
            player.AddPart(root.transform, ring, FxMeshLibrary.Quad);   // 3 ring A
            player.AddPart(root.transform, ring, FxMeshLibrary.Quad);   // 4 ring B
            for (int i = 0; i < PlusCount; i++)
                player.AddPart(root.transform, plus, FxMeshLibrary.Quad);
            for (int i = 0; i < Motes; i++)
                player.AddPart(root.transform, alpha, FxMeshLibrary.Quad);
            player.AddPart(root.transform, alpha, FxMeshLibrary.Quad);  // bloom
            return player;
        }

        static void Configure(RiftFxPlayer player, float duration, Quaternion facing)
        {
            float s = Mathf.Max(0.5f, duration / 1.7f);

            FxPart seal = player.Parts[0];
            seal.BaseRot = Quaternion.Euler(90f, 0f, 0f);
            seal.Delay = 0f;
            seal.Life = duration * 0.92f;
            seal.Pos0 = Vector3.up * 0.03f;
            seal.Pos1 = seal.Pos0;
            seal.Scale0 = Vector3.one * 0.75f;
            seal.Scale1 = Vector3.one * 1.05f;
            seal.Spin = new Vector3(0f, 24f, 0f);
            seal.Color0 = Body;
            seal.Color1 = new Color(Body.r, Body.g, Body.b, 0.6f);
            seal.FadeIn = 0.12f;
            seal.FadeOut = 0.55f;

            FxPart glow = player.Parts[1];
            glow.BaseRot = Quaternion.Euler(90f, 0f, 0f);
            glow.Delay = 0f;
            glow.Life = 0.6f * s + 0.2f;
            glow.Pos0 = Vector3.up * 0.02f;
            glow.Pos1 = glow.Pos0;
            glow.Scale0 = Vector3.one * 1.0f;
            glow.Scale1 = Vector3.one * 1.55f;
            glow.Color0 = new Color(Body.r, Body.g, Body.b, 0.35f);
            glow.Color1 = new Color(Body.r, Body.g, Body.b, 0f);
            glow.FadeIn = 0.1f;
            glow.FadeOut = 0.8f;

            FxPart column = player.Parts[2];
            column.BaseRot = facing;
            column.Delay = 0.05f;
            column.Life = 0.85f * s + 0.25f;
            column.Pos0 = Vector3.up * 0.15f;
            column.Pos1 = Vector3.up * 0.55f;
            column.Scale0 = new Vector3(0.85f, 1.3f, 1f);
            column.Scale1 = new Vector3(1.25f, 2.5f, 1f);
            column.Color0 = new Color(Core.r, Core.g, Core.b, 0.3f);
            column.Color1 = new Color(Core.r, Core.g, Core.b, 0f);
            column.FadeIn = 0.18f;
            column.FadeOut = 0.75f;

            for (int i = 0; i < 2; i++)
            {
                FxPart ring = player.Parts[3 + i];
                ring.BaseRot = Quaternion.Euler(90f, 0f, 0f);
                ring.Delay = 0.08f + i * 0.22f * s;
                ring.Life = 0.5f * s + 0.15f;
                ring.Pos0 = Vector3.up * (0.15f + i * 0.05f);
                ring.Pos1 = Vector3.up * (1.35f + i * 0.2f);
                ring.Scale0 = Vector3.one * 0.55f;
                ring.Scale1 = Vector3.one * 0.16f;
                ring.Color0 = new Color(Core.r, Core.g, Core.b, 0.75f);
                ring.Color1 = new Color(Body.r, Body.g, Body.b, 0f);
                ring.FadeIn = 0.1f;
                ring.FadeOut = 0.7f;
            }

            int index = 5;
            for (int i = 0; i < PlusCount; i++)
            {
                FxPart plus = player.Parts[index++];
                float angle = i * 2.4f;
                plus.BaseRot = facing;
                plus.Delay = 0.1f + i * 0.09f * s;
                plus.Life = 0.55f * s + 0.15f;
                plus.Pos0 = new Vector3(Mathf.Cos(angle) * 0.35f, 0.25f + (i % 3) * 0.2f, Mathf.Sin(angle) * 0.2f);
                plus.Pos1 = plus.Pos0 + Vector3.up * 1.25f;
                plus.Scale0 = Vector3.one * 0.18f;
                plus.Scale1 = Vector3.one * 0.1f;
                plus.Color0 = Core;
                plus.Color1 = new Color(Body.r, Body.g, Body.b, 0f);
                plus.FadeIn = 0.15f;
                plus.FadeOut = 0.65f;
            }

            for (int i = 0; i < Motes; i++)
            {
                FxPart mote = player.Parts[index++];
                float angle = i * 1.05f + 0.3f;
                mote.BaseRot = facing;
                mote.Delay = 0.04f + (i % 4) * 0.07f * s;
                mote.Life = 0.6f * s + 0.2f;
                mote.Pos0 = new Vector3(Mathf.Cos(angle) * 0.45f, 0.1f, Mathf.Sin(angle) * 0.3f);
                mote.Pos1 = mote.Pos0 + Vector3.up * (1.3f + (i % 3) * 0.2f);
                mote.Scale0 = Vector3.one * 0.14f;
                mote.Scale1 = Vector3.one * 0.05f;
                mote.Color0 = Core;
                mote.Color1 = new Color(Body.r, Body.g, Body.b, 0f);
                mote.FadeIn = 0.15f;
                mote.FadeOut = 0.6f;
            }

            FxPart bloom = player.Parts[index];
            bloom.BaseRot = facing;
            bloom.Delay = 0.05f;
            bloom.Life = 0.55f * s + 0.2f;
            bloom.Pos0 = Vector3.up * 1.0f;
            bloom.Pos1 = bloom.Pos0;
            bloom.Scale0 = Vector3.one * 0.4f;
            bloom.Scale1 = Vector3.one * 0.95f;
            bloom.Color0 = new Color(Core.r, Core.g, Core.b, 0.4f);
            bloom.Color1 = new Color(Body.r, Body.g, Body.b, 0f);
            bloom.FadeIn = 0.2f;
            bloom.FadeOut = 0.8f;
        }
    }
}
