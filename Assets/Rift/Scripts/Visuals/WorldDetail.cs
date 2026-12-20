using RiftSurvivors.Fx;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RiftSurvivors.Visuals
{
    /// <summary>
    /// Scatters purely decorative set dressing over the heightfield: ruined pillars and
    /// arches, broken fences, grass and flowers, glowing mushrooms, rune circles and dead
    /// trees. Everything is collider-free and static; nothing runs per frame.
    /// </summary>
    public static class WorldDetail
    {
        const float MinRadius = 8f;
        const float ScatterRadius = 52f;

        /// <summary>Adds decorative detail under 'parent'. Never adds colliders, never changes layers.</summary>
        public static void Scatter(Transform parent)
        {
            if (parent == null) return;
            ScatterRuins(Group(parent, "Ruins"));
            ScatterFences(Group(parent, "Fences"));
            ScatterFoliage(Group(parent, "Foliage"));
            ScatterMushrooms(Group(parent, "Mushrooms"));
            ScatterRunes(Group(parent, "Runes"));
            ScatterDeadTrees(Group(parent, "DeadTrees"));
        }

        static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Vector3 GroundPoint(float minRadius = MinRadius, float maxRadius = ScatterRadius)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(minRadius, maxRadius);
            float x = Mathf.Cos(angle) * radius;
            float z = Mathf.Sin(angle) * radius;
            return new Vector3(x, TerrainField.HeightAt(x, z), z);
        }

        static void Finish(GameObject go, Material material)
        {
            var collider = go.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static GameObject Piece(PrimitiveType type, Transform parent, Material material, Vector3 localPosition, Vector3 localScale, Vector3 eulerAngles)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = type.ToString();
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(eulerAngles);
            go.transform.localScale = localScale;
            Finish(go, material);
            return go;
        }

        static GameObject PieceAt(PrimitiveType type, Transform parent, Material material, Vector3 worldPosition, Vector3 localScale, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = type.ToString();
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.transform.rotation = rotation;
            go.transform.localScale = localScale;
            Finish(go, material);
            return go;
        }

        // ---- Ruined stone pillars and broken arch fragments -------------------

        static void ScatterRuins(Transform group)
        {
            var stone = PrimitiveFactory.Material(new Color(0.33f, 0.33f, 0.36f));
            var stoneDark = PrimitiveFactory.Material(new Color(0.22f, 0.21f, 0.25f));

            int count = Random.Range(30, 51);
            for (int i = 0; i < count; i++)
            {
                var ruin = new GameObject("Ruin").transform;
                ruin.SetParent(group, false);
                ruin.position = GroundPoint(10f);
                ruin.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                if (Random.value < 0.6f) BuildPillar(ruin, stone, stoneDark);
                else BuildArchFragment(ruin, stone, stoneDark);
            }
        }

        static void BuildPillar(Transform ruin, Material stone, Material stoneDark)
        {
            int pieces = Random.Range(2, 5);
            float y = -Random.Range(0.05f, 0.5f); // some pillars start half-buried
            for (int i = 0; i < pieces; i++)
            {
                bool cylinder = Random.value > 0.35f;
                float width = Random.Range(0.4f, 0.85f) * (1f - i * 0.1f);
                float height = Random.Range(0.45f, 1.3f);
                Piece(cylinder ? PrimitiveType.Cylinder : PrimitiveType.Cube, ruin,
                    Random.value > 0.4f ? stone : stoneDark,
                    new Vector3(Random.Range(-0.12f, 0.12f), y + height * 0.5f, Random.Range(-0.12f, 0.12f)),
                    new Vector3(width, cylinder ? height * 0.5f : height, width),
                    new Vector3(Random.Range(-15f, 15f), Random.Range(0f, 360f), Random.Range(-15f, 15f)));
                y += height * Random.Range(0.65f, 0.95f);
            }
        }

        static void BuildArchFragment(Transform ruin, Material stone, Material stoneDark)
        {
            float span = Random.Range(1.2f, 2.6f);
            float height = Random.Range(1.0f, 2.4f);
            for (int side = -1; side <= 1; side += 2)
            {
                Piece(PrimitiveType.Cube, ruin, stoneDark,
                    new Vector3(side * span * 0.5f, height * 0.5f - 0.25f, 0f),
                    new Vector3(0.42f, height, 0.42f),
                    new Vector3(0f, 0f, Random.Range(-9f, 9f)));
            }
            Piece(PrimitiveType.Cube, ruin, stone,
                new Vector3(Random.Range(-0.25f, 0.25f), height - 0.25f, 0f),
                new Vector3(span + 0.7f, Random.Range(0.28f, 0.45f), 0.5f),
                new Vector3(Random.Range(-35f, 35f), Random.Range(-18f, 18f), Random.Range(-28f, 28f)));
        }

        // ---- Broken wooden fences ---------------------------------------------

        static void ScatterFences(Transform group)
        {
            var wood = PrimitiveFactory.Material(new Color(0.30f, 0.20f, 0.12f));
            var woodDark = PrimitiveFactory.Material(new Color(0.20f, 0.13f, 0.08f));

            for (int cluster = 0; cluster < 15; cluster++)
            {
                Vector3 origin = GroundPoint(9f);
                float yaw = Random.Range(0f, 360f);
                Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
                int posts = Random.Range(3, 6);
                float spacing = Random.Range(0.7f, 1.1f);
                float start = -(posts - 1) * spacing * 0.5f;

                Vector3 previousTop = Vector3.zero;
                for (int i = 0; i < posts; i++)
                {
                    Vector3 offset = yawRot * new Vector3(start + i * spacing, 0f, Random.Range(-0.08f, 0.08f));
                    float x = origin.x + offset.x;
                    float z = origin.z + offset.z;
                    float ground = TerrainField.HeightAt(x, z);
                    bool brokenEnd = i == 0 || i == posts - 1;
                    float height = brokenEnd ? Random.Range(0.5f, 0.9f) : Random.Range(0.9f, 1.5f);

                    PieceAt(PrimitiveType.Cube, group, Random.value > 0.5f ? wood : woodDark,
                        new Vector3(x, ground + height * 0.5f, z),
                        new Vector3(0.11f, height, 0.11f),
                        Quaternion.Euler(Random.Range(-8f, 8f), yaw, Random.Range(-8f, 8f)));

                    Vector3 top = new Vector3(x, ground + height - 0.15f, z);
                    if (i > 0 && Random.value > 0.25f)
                    {
                        Vector3 delta = top - previousTop;
                        float length = delta.magnitude;
                        if (length > 0.05f)
                        {
                            PieceAt(PrimitiveType.Cube, group, woodDark, (previousTop + top) * 0.5f,
                                new Vector3(0.07f, 0.09f, length),
                                Quaternion.LookRotation(delta, Vector3.up));
                        }
                    }
                    previousTop = top;
                }
            }
        }

        // ---- Grass tufts and small flowers -------------------------------------

        static void ScatterFoliage(Transform group)
        {
            var greens = new[]
            {
                PrimitiveFactory.Material(new Color(0.12f, 0.42f, 0.16f)),
                PrimitiveFactory.Material(new Color(0.20f, 0.60f, 0.22f)),
                PrimitiveFactory.Material(new Color(0.08f, 0.30f, 0.14f))
            };
            var flowerMagenta = PrimitiveFactory.Material(Palette.Magenta);
            var flowerCyan = PrimitiveFactory.Material(Palette.Cyan);

            int count = Random.Range(200, 301);
            for (int i = 0; i < count; i++)
            {
                var tuft = new GameObject("Tuft").transform;
                tuft.SetParent(group, false);
                tuft.position = GroundPoint();
                tuft.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                int blades = Random.value < 0.3f ? 2 : 1;
                for (int b = 0; b < blades; b++)
                {
                    float height = Random.Range(0.15f, 0.5f);
                    Piece(PrimitiveType.Cube, tuft, greens[Random.Range(0, greens.Length)],
                        new Vector3(Random.Range(-0.15f, 0.15f), height * 0.5f, Random.Range(-0.15f, 0.15f)),
                        new Vector3(Random.Range(0.03f, 0.07f), height, Random.Range(0.03f, 0.07f)),
                        new Vector3(Random.Range(-18f, 18f), Random.Range(0f, 360f), Random.Range(-18f, 18f)));
                }

                if (Random.value < 0.12f)
                {
                    Piece(PrimitiveType.Sphere, tuft, Random.value > 0.5f ? flowerMagenta : flowerCyan,
                        new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(0.2f, 0.4f), Random.Range(-0.12f, 0.12f)),
                        Vector3.one * Random.Range(0.06f, 0.12f),
                        Vector3.zero);
                }
            }
        }

        // ---- Glowing mushrooms -------------------------------------------------

        static void ScatterMushrooms(Transform group)
        {
            var stem = PrimitiveFactory.Material(new Color(0.72f, 0.70f, 0.60f));
            var caps = new[]
            {
                PrimitiveFactory.Material(Palette.Cyan, 2.2f),
                PrimitiveFactory.Material(Palette.Magenta, 2.2f),
                PrimitiveFactory.Material(Palette.Lime, 2.2f)
            };

            for (int i = 0; i < 25; i++)
            {
                var mushroom = new GameObject("Mushroom").transform;
                mushroom.SetParent(group, false);
                mushroom.position = GroundPoint(9f, 46f);
                mushroom.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                float height = Random.Range(0.2f, 0.55f);
                Piece(PrimitiveType.Cylinder, mushroom, stem,
                    new Vector3(0f, height * 0.5f, 0f),
                    new Vector3(0.07f, height * 0.5f, 0.07f),
                    new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f)));

                float cap = Random.Range(0.18f, 0.38f);
                Piece(PrimitiveType.Sphere, mushroom, caps[Random.Range(0, caps.Length)],
                    new Vector3(0f, height, 0f),
                    new Vector3(cap, cap * 0.45f, cap),
                    Vector3.zero);
            }
        }

        // ---- Rune circles ------------------------------------------------------

        static void ScatterRunes(Transform group)
        {
            var cyan = PrimitiveFactory.Material(Palette.Cyan, 2.6f);
            var magenta = PrimitiveFactory.Material(Palette.Magenta, 2.6f);

            for (int r = 0; r < 6; r++)
            {
                Material rune = r % 2 == 0 ? cyan : magenta;
                Vector3 center = GroundPoint(12f, 46f); // ring radius stays clear of the center
                float radius = Random.Range(2f, 3f);
                int cubes = Random.Range(12, 19);
                float startAngle = Random.Range(0f, 360f);

                for (int i = 0; i < cubes; i++)
                {
                    float angle = startAngle + i * (360f / cubes);
                    float radians = angle * Mathf.Deg2Rad;
                    float x = center.x + Mathf.Cos(radians) * radius;
                    float z = center.z + Mathf.Sin(radians) * radius;
                    PieceAt(PrimitiveType.Cube, group, rune,
                        new Vector3(x, TerrainField.HeightAt(x, z) + 0.04f, z),
                        new Vector3(Random.Range(0.16f, 0.26f), 0.06f, Random.Range(0.3f, 0.45f)),
                        Quaternion.Euler(0f, -angle, 0f));
                }
            }
        }

        // ---- Dead trees --------------------------------------------------------

        static void ScatterDeadTrees(Transform group)
        {
            var bark = PrimitiveFactory.Material(new Color(0.16f, 0.13f, 0.11f));
            var barkDark = PrimitiveFactory.Material(new Color(0.10f, 0.08f, 0.07f));

            for (int i = 0; i < 15; i++)
            {
                var tree = new GameObject("DeadTree").transform;
                tree.SetParent(group, false);
                tree.position = GroundPoint(10f);
                tree.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                int segments = Random.Range(3, 6);
                Vector3 basePos = new Vector3(0f, -0.2f, 0f);
                float radius = Random.Range(0.18f, 0.32f);
                Quaternion rot = Quaternion.Euler(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));

                for (int s = 0; s < segments; s++)
                {
                    float length = Random.Range(0.8f, 1.4f);
                    rot = Quaternion.Euler(rot.eulerAngles + new Vector3(Random.Range(-10f, 10f), Random.Range(-15f, 15f), Random.Range(-10f, 10f)));
                    Vector3 direction = rot * Vector3.up;
                    Piece(PrimitiveType.Cylinder, tree, s % 2 == 0 ? bark : barkDark,
                        basePos + direction * (length * 0.5f),
                        new Vector3(radius, length * 0.5f, radius),
                        rot.eulerAngles);
                    basePos += direction * length * 0.9f;
                    radius *= 0.8f;
                }

                int branches = Random.Range(2, 4);
                for (int b = 0; b < branches; b++)
                {
                    float length = Random.Range(0.6f, 1.3f);
                    Quaternion branchRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
                        * Quaternion.Euler(Random.Range(35f, 70f), 0f, 0f);
                    Vector3 direction = branchRot * Vector3.up;
                    Vector3 attach = basePos * Random.Range(0.35f, 0.8f);
                    Piece(PrimitiveType.Cylinder, tree, barkDark,
                        attach + direction * (length * 0.5f),
                        new Vector3(0.07f, length * 0.5f, 0.07f),
                        branchRot.eulerAngles);
                }
            }
        }
    }
}
