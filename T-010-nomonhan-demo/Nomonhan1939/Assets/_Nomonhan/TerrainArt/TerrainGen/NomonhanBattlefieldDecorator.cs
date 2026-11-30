using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nomonhan.TerrainArt
{
    /// <summary>
    /// Populates the 1939 Khalkhin Gol battlefield with historically grounded field fortifications
    /// and steppe flora around all 3 tactical sectors:
    /// - Stacked sandbag parapets along carved zigzag trench rims
    /// - Timber plank & post trench revetments lining trench walls
    /// - Riveted steel Czech hedgehogs & timber log anti-tank obstacles
    /// - Painted wooden ford-lane guide stakes across Khalkhin Ford (380, 600)
    /// - Tufted Mongolian dry steppe Caragana / wormwood shrub clusters
    /// </summary>
    public static class NomonhanBattlefieldDecorator
    {
        private static Mesh _sandbagRowMesh;
        private static Mesh _revetmentWallMesh;
        private static Mesh _steelHedgehogMesh;
        private static Mesh _woodenCribObstacleMesh;
        private static Mesh _fordStakeMesh;
        private static Mesh _shrubClusterMesh;

        public static GameObject DecorateBattlefield(Transform parent, Func<float, float, float> heightSampler = null)
        {
            Func<float, float, float> sampleH = heightSampler ?? NomonhanHeightmapMath.SampleHeightMeters;

            GameObject root = new GameObject("NomonhanBattlefieldDecorations");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            Material sandbagMat = ShaderCompat.CreateLitMaterial(
                "Nomonhan_BurlapSandbag", new Color(0.68f, 0.60f, 0.43f), 0.08f, 0.0f);
            Material timberMat = ShaderCompat.CreateLitMaterial(
                "Nomonhan_TrenchTimber", new Color(0.39f, 0.29f, 0.19f), 0.12f, 0.0f);
            Material rustySteelMat = ShaderCompat.CreateLitMaterial(
                "Nomonhan_RustedHedgehogSteel", new Color(0.28f, 0.26f, 0.24f), 0.34f, 0.62f);
            Material fordMarkerRedMat = ShaderCompat.CreateLitMaterial(
                "Nomonhan_FordMarkerTip", new Color(0.74f, 0.20f, 0.16f), 0.18f, 0.0f);
            Material shrubMat = ShaderCompat.CreateLitMaterial(
                "Nomonhan_SteppeShrub", new Color(0.49f, 0.46f, 0.26f), 0.06f, 0.0f);

            EnsureSharedMeshes();

            Transform trenchesRoot = CreateGroup(root.transform, "TrenchFortifications");
            Transform obstaclesRoot = CreateGroup(root.transform, "AntiTankObstacles");
            Transform fordRoot = CreateGroup(root.transform, "KhalkhinFordMarkers");
            Transform floraRoot = CreateGroup(root.transform, "SteppeShrubClusters");

            PlaceTrenchSandbagsAndRevetments(trenchesRoot, sampleH, sandbagMat, timberMat);
            PlaceAntiTankObstacles(obstaclesRoot, sampleH, rustySteelMat, timberMat);
            PlaceKhalkhinFordMarkers(fordRoot, sampleH, timberMat, fordMarkerRedMat);
            PlaceSteppeShrubClusters(floraRoot, sampleH, shrubMat);

            PlaceCommandPosts(root.transform, sampleH, timberMat, sandbagMat);
            return root;
        }

        private static void PlaceCommandPosts(Transform parent, Func<float, float, float> height, Material timber, Material sandbag)
        {
            Vector3[] sites = { new Vector3(240f, 0f, 630f), new Vector3(685f, 0f, 850f), new Vector3(985f, 0f, 540f) };
            for (int i = 0; i < sites.Length; i++)
            {
                Vector3 site = sites[i]; site.y = height(site.x, site.z);
                GameObject post = new GameObject("FieldCommandPost_" + i);
                post.transform.SetParent(parent, false); post.transform.position = site;
                AddPostPart(post.transform, "BackCover", new Vector3(0f, 1.1f, 2.8f), new Vector3(6f, 2.2f, 0.5f), timber);
                AddPostPart(post.transform, "LeftCover", new Vector3(-2.8f, 1.1f, 0f), new Vector3(0.5f, 2.2f, 6f), timber);
                AddPostPart(post.transform, "RightCover", new Vector3(2.8f, 1.1f, 0f), new Vector3(0.5f, 2.2f, 6f), timber);
                AddPostPart(post.transform, "Roof", new Vector3(0f, 2.35f, 0f), new Vector3(6.2f, 0.3f, 6.2f), timber);
                AddPostPart(post.transform, "FrontParapet", new Vector3(-1.7f, 0.5f, -2.8f), new Vector3(2.6f, 1f, 0.7f), sandbag);
                AddPostPart(post.transform, "MapTable", new Vector3(0f, 0.75f, 0.4f), new Vector3(2f, 0.15f, 1.2f), timber);
                AddPostPart(post.transform, "RadioMast", new Vector3(2.1f, 3.7f, 1.8f), new Vector3(0.08f, 3f, 0.08f), timber);
            }
        }
        private static void AddPostPart(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name; part.transform.SetParent(parent, false);
            part.transform.localPosition = position; part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void PlaceTrenchSandbagsAndRevetments(
            Transform parent,
            Func<float, float, float> sampleH,
            Material sandbagMat,
            Material timberMat)
        {
            NomonhanHeightmapMath.TrenchSegment[] segments = NomonhanHeightmapMath.GetTrenchSegments();

            for (int i = 0; i < segments.Length; i++)
            {
                NomonhanHeightmapMath.TrenchSegment seg = segments[i];
                Vector2 a = new Vector2(seg.Ax, seg.Az);
                Vector2 b = new Vector2(seg.Bx, seg.Bz);
                Vector2 delta = b - a;
                float length = delta.magnitude;
                if (length < 2.0f) continue;

                Vector2 dir = delta / length;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

                // Determine outward enemy-facing parapet direction
                float outwardSign = (seg.Ax < 400f) ? 1f : -1f;
                if (seg.SectorTag == "sector_bain_tsagan")
                {
                    outwardSign = (seg.Az < NomonhanHeightmapMath.BainTsaganZ) ? -1f : 1f;
                }

                int steps = Mathf.Max(2, Mathf.FloorToInt(length / 4.2f));
                for (int s = 0; s < steps; s++)
                {
                    float t = (s + 0.5f) / steps;
                    Vector2 mid = Vector2.Lerp(a, b, t);

                    // 1. Timber trench revetment wall along inner trench wall
                    Vector2 revPos2D = mid + perp * (0.95f * outwardSign);
                    float floorH = sampleH(mid.x, mid.y);
                    GameObject revet = SpawnMeshProp(
                        "TimberRevetment_" + i + "_" + s,
                        _revetmentWallMesh,
                        timberMat,
                        parent,
                        new Vector3(revPos2D.x, floorH + 0.05f, revPos2D.y),
                        Quaternion.Euler(0f, yaw, 0f),
                        Vector3.one,
                        false);
                    revet.isStatic = true;

                    // 2. Sandbag parapet along raised trench berm lip (~2.7m from trench centerline)
                    if ((s + i) % 2 == 0 || s == 0 || s == steps - 1)
                    {
                        Vector2 bagPos2D = mid + perp * (2.65f * outwardSign);
                        float rimH = sampleH(bagPos2D.x, bagPos2D.y);
                        GameObject sandbags = SpawnMeshProp(
                            "SandbagParapet_" + i + "_" + s,
                            _sandbagRowMesh,
                            sandbagMat,
                            parent,
                            new Vector3(bagPos2D.x, rimH - 0.06f, bagPos2D.y),
                            Quaternion.Euler(0f, yaw, 0f),
                            Vector3.one,
                            true);
                        BoxCollider col = sandbags.AddComponent<BoxCollider>();
                        col.center = new Vector3(0f, 0.28f, 0f);
                        col.size = new Vector3(0.75f, 0.56f, 3.2f);
                    }
                }
            }
        }

        private static void PlaceAntiTankObstacles(
            Transform parent,
            Func<float, float, float> sampleH,
            Material steelMat,
            Material timberMat)
        {
            // Defensive arcs of steel hedgehogs and log anti-tank cribs guarding sector approaches
            PlaceObstacleArc(parent, sampleH, steelMat, timberMat,
                NomonhanHeightmapMath.KhalkhinFordX + 66f, NomonhanHeightmapMath.KhalkhinFordZ,
                28f, -65f, 65f, 7, "FordEast");

            PlaceObstacleArc(parent, sampleH, steelMat, timberMat,
                NomonhanHeightmapMath.BainTsaganX, NomonhanHeightmapMath.BainTsaganZ - 68f,
                44f, 130f, 230f, 9, "BainTsaganSouth");

            PlaceObstacleArc(parent, sampleH, steelMat, timberMat,
                NomonhanHeightmapMath.NomonhanDunesX - 58f, NomonhanHeightmapMath.NomonhanDunesZ,
                38f, 140f, 220f, 8, "NomonhanWest");
        }

        private static void PlaceObstacleArc(
            Transform parent,
            Func<float, float, float> sampleH,
            Material steelMat,
            Material timberMat,
            float centerX,
            float centerZ,
            float radius,
            float startDeg,
            float endDeg,
            int count,
            string tag)
        {
            for (int i = 0; i < count; i++)
            {
                float t = (count > 1) ? (float)i / (count - 1) : 0.5f;
                float angRad = Mathf.Lerp(startDeg, endDeg, t) * Mathf.Deg2Rad;
                float stagger = ((i % 2 == 0) ? -2.8f : 2.8f);
                float wx = centerX + Mathf.Sin(angRad) * (radius + stagger);
                float wz = centerZ + Mathf.Cos(angRad) * (radius + stagger);
                float wy = sampleH(wx, wz);
                if (wy < NomonhanHeightmapMath.RiverWaterLevelMeters + 0.3f) continue;

                bool useSteel = (i % 3 != 1);
                Mesh mesh = useSteel ? _steelHedgehogMesh : _woodenCribObstacleMesh;
                Material mat = useSteel ? steelMat : timberMat;
                float yaw = (i * 37f + startDeg) % 360f;

                GameObject obs = SpawnMeshProp(
                    (useSteel ? "SteelHedgehog_" : "LogObstacle_") + tag + "_" + i,
                    mesh,
                    mat,
                    parent,
                    new Vector3(wx, wy - 0.08f, wz),
                    Quaternion.Euler(0f, yaw, 0f),
                    Vector3.one,
                    true);

                BoxCollider bc = obs.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.72f, 0f);
                bc.size = new Vector3(1.55f, 1.45f, 1.55f);
            }
        }

        private static void PlaceKhalkhinFordMarkers(
            Transform parent,
            Func<float, float, float> sampleH,
            Material timberMat,
            Material markerTipMat)
        {
            // Paired north & south guide stakes marking the fordable gravel bar across Khalkhin Gol (Z = 600 +/- 16m)
            for (int side = -1; side <= 1; side += 2)
            {
                float wz = NomonhanHeightmapMath.KhalkhinFordZ + side * 16.5f;
                for (int k = -3; k <= 3; k++)
                {
                    float wx = NomonhanHeightmapMath.KhalkhinFordX + k * 11.5f;
                    float bedY = sampleH(wx, wz);
                    // Stake rises clearly above water surface (11.4m)
                    float topTargetY = Mathf.Max(bedY + 1.9f, NomonhanHeightmapMath.RiverWaterLevelMeters + 1.35f);
                    float stakeHeight = topTargetY - bedY + 0.3f;

                    GameObject stake = SpawnMeshProp(
                        "FordGuideStake_" + (side < 0 ? "S" : "N") + "_" + (k + 3),
                        _fordStakeMesh,
                        timberMat,
                        parent,
                        new Vector3(wx, bedY - 0.2f, wz),
                        Quaternion.Euler((k % 2) * 3.5f, k * 29f, side * 2.5f),
                        new Vector3(1f, stakeHeight / 2.2f, 1f),
                        true);

                    // High-visibility painted military ford marker cap
                    GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    cap.name = "FordPaintedBand";
                    cap.transform.SetParent(stake.transform, false);
                    cap.transform.localPosition = new Vector3(0f, 2.02f, 0f);
                    cap.transform.localScale = new Vector3(0.18f, 0.18f, 0.18f);
                    Collider capCol = cap.GetComponent<Collider>();
                    if (capCol != null) UnityEngine.Object.DestroyImmediate(capCol);
                    MeshRenderer capMr = cap.GetComponent<MeshRenderer>();
                    if (capMr != null) capMr.sharedMaterial = markerTipMat;
                }
            }
        }

        private static void PlaceSteppeShrubClusters(
            Transform parent,
            Func<float, float, float> sampleH,
            Material shrubMat)
        {
            // Deterministic Halton-like scatter of 240 steppe Caragana & feather-grass shrub clumps
            const int shrubCount = 240;
            for (int i = 0; i < shrubCount; i++)
            {
                float u = RadicalInverse(i + 17, 2);
                float v = RadicalInverse(i + 17, 3);
                // Focus flora density within playable central corridor [140..1080] x [260..980]
                float wx = Mathf.Lerp(140f, 1080f, u);
                float wz = Mathf.Lerp(260f, 980f, v);

                float wy = sampleH(wx, wz);
                if (wy <= NomonhanHeightmapMath.RiverWaterLevelMeters + 0.65f) continue;

                NomonhanHeightmapMath.SplatWeights sw = NomonhanHeightmapMath.SampleSplatWeights(wx, wz);
                // Avoid placing shrubs inside carved trenches/craters or river pebbles
                if (sw.TrenchEarth > 0.45f || sw.RiverPebbles > 0.35f) continue;

                float scale = Mathf.Lerp(0.75f, 1.55f, RadicalInverse(i + 5, 5));
                float yaw = RadicalInverse(i + 11, 7) * 360f;

                GameObject shrub = SpawnMeshProp(
                    "SteppeShrub_" + i,
                    _shrubClusterMesh,
                    shrubMat,
                    parent,
                    new Vector3(wx, wy - 0.05f, wz),
                    Quaternion.Euler(0f, yaw, 0f),
                    new Vector3(scale, scale * 0.88f, scale),
                    false);
                shrub.isStatic = true;
            }
        }

        private static void EnsureSharedMeshes()
        {
            if (_sandbagRowMesh == null) _sandbagRowMesh = BuildSandbagRowMesh();
            if (_revetmentWallMesh == null) _revetmentWallMesh = BuildRevetmentWallMesh();
            if (_steelHedgehogMesh == null) _steelHedgehogMesh = BuildSteelHedgehogMesh();
            if (_woodenCribObstacleMesh == null) _woodenCribObstacleMesh = BuildWoodenObstacleMesh();
            if (_fordStakeMesh == null) _fordStakeMesh = BuildFordStakeMesh();
            if (_shrubClusterMesh == null) _shrubClusterMesh = BuildShrubClusterMesh();
        }

        private static Mesh BuildSandbagRowMesh()
        {
            MeshBuilder mb = new MeshBuilder();
            // 3 courses of staggered rounded burlap sandbags along Z (-1.5m .. +1.5m)
            for (int course = 0; course < 3; course++)
            {
                int bagsInRow = 4 - (course % 2);
                float y = 0.10f + course * 0.17f;
                float startZ = -((bagsInRow - 1) * 0.74f) * 0.5f;
                for (int b = 0; b < bagsInRow; b++)
                {
                    float z = startZ + b * 0.74f;
                    float xJitter = ((course + b) % 2 == 0) ? 0.02f : -0.02f;
                    mb.AddBeveledBox(new Vector3(xJitter, y, z), new Vector3(0.46f, 0.19f, 0.70f), Quaternion.Euler(0f, (b - 1.5f) * 3f, 0f));
                }
            }
            return mb.ToMesh("Nomonhan_SandbagParapetMesh");
        }

        private static Mesh BuildRevetmentWallMesh()
        {
            MeshBuilder mb = new MeshBuilder();
            // Horizontal rough-sawn planks + 4 vertical timber stakes
            for (int p = 0; p < 5; p++)
            {
                mb.AddBox(new Vector3(0f, 0.14f + p * 0.22f, 0f), new Vector3(0.08f, 0.20f, 3.8f), Quaternion.identity);
            }
            for (int s = 0; s < 4; s++)
            {
                float z = -1.5f + s * 1.0f;
                mb.AddBox(new Vector3(0.07f, 0.65f, z), new Vector3(0.11f, 1.38f, 0.11f), Quaternion.identity);
            }
            return mb.ToMesh("Nomonhan_TimberRevetmentMesh");
        }

        private static Mesh BuildSteelHedgehogMesh()
        {
            MeshBuilder mb = new MeshBuilder();
            Vector3 c = new Vector3(0f, 0.72f, 0f);
            // 3 mutually orthogonal tilted steel beams + central gusset plate
            mb.AddBox(c, new Vector3(0.14f, 1.85f, 0.14f), Quaternion.Euler(35.26f, 0f, 45f));
            mb.AddBox(c, new Vector3(0.14f, 1.85f, 0.14f), Quaternion.Euler(35.26f, 120f, 45f));
            mb.AddBox(c, new Vector3(0.14f, 1.85f, 0.14f), Quaternion.Euler(35.26f, 240f, 45f));
            mb.AddBox(c, new Vector3(0.34f, 0.34f, 0.34f), Quaternion.identity);
            return mb.ToMesh("Nomonhan_CzechHedgehogMesh");
        }

        private static Mesh BuildWoodenObstacleMesh()
        {
            MeshBuilder mb = new MeshBuilder();
            // Soviet/Japanese field-expedient crossed log tetrahedron / abatis
            Vector3 apex = new Vector3(0f, 1.32f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float ang = i * 120f * Mathf.Deg2Rad;
                Vector3 foot = new Vector3(Mathf.Sin(ang) * 0.85f, 0f, Mathf.Cos(ang) * 0.85f);
                mb.AddStrut(foot, apex, 0.14f);
            }
            // Horizontal tie bars
            mb.AddStrut(new Vector3(0f, 0.42f, 0.58f), new Vector3(0.50f, 0.42f, -0.29f), 0.11f);
            mb.AddStrut(new Vector3(0.50f, 0.42f, -0.29f), new Vector3(-0.50f, 0.42f, -0.29f), 0.11f);
            mb.AddStrut(new Vector3(-0.50f, 0.42f, -0.29f), new Vector3(0f, 0.42f, 0.58f), 0.11f);
            return mb.ToMesh("Nomonhan_TimberObstacleMesh");
        }

        private static Mesh BuildFordStakeMesh()
        {
            MeshBuilder mb = new MeshBuilder();
            mb.AddBox(new Vector3(0f, 1.1f, 0f), new Vector3(0.13f, 2.2f, 0.13f), Quaternion.identity);
            // Crossbar near top
            mb.AddBox(new Vector3(0f, 1.72f, 0f), new Vector3(0.52f, 0.08f, 0.08f), Quaternion.identity);
            return mb.ToMesh("Nomonhan_FordStakeMesh");
        }

        private static Mesh BuildShrubClusterMesh()
        {
            MeshBuilder mb = new MeshBuilder();
            // Multi-tuft intersecting foliage blades + woody steppe shrub core
            for (int i = 0; i < 5; i++)
            {
                float ang = i * 36f;
                float tilt = (i % 2 == 0) ? 16f : -14f;
                Vector3 offset = new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * 0.22f, 0.28f, Mathf.Cos(ang * Mathf.Deg2Rad) * 0.22f);
                mb.AddBox(offset, new Vector3(0.72f, 0.56f, 0.06f), Quaternion.Euler(tilt, ang, 0f));
            }
            return mb.ToMesh("Nomonhan_SteppeShrubMesh");
        }

        private static GameObject SpawnMeshProp(
            string name,
            Mesh mesh,
            Material sharedMat,
            Transform parent,
            Vector3 worldPos,
            Quaternion worldRot,
            Vector3 scale,
            bool castShadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            go.transform.localScale = scale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMat;
            mr.receiveShadows = true;
            return go;
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        private static float RadicalInverse(int index, int primeBase)
        {
            float result = 0f;
            float f = 1.0f / primeBase;
            int i = index;
            while (i > 0)
            {
                result += f * (i % primeBase);
                i /= primeBase;
                f /= primeBase;
            }
            return result;
        }

        internal sealed class MeshBuilder
        {
            private readonly List<Vector3> _verts = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _tris = new List<int>();

            public void AddBox(Vector3 center, Vector3 size, Quaternion rot)
            {
                Vector3 h = size * 0.5f;
                Vector3[] corners = new Vector3[8]
                {
                    center + rot * new Vector3(-h.x, -h.y, -h.z),
                    center + rot * new Vector3( h.x, -h.y, -h.z),
                    center + rot * new Vector3( h.x,  h.y, -h.z),
                    center + rot * new Vector3(-h.x,  h.y, -h.z),
                    center + rot * new Vector3(-h.x, -h.y,  h.z),
                    center + rot * new Vector3( h.x, -h.y,  h.z),
                    center + rot * new Vector3( h.x,  h.y,  h.z),
                    center + rot * new Vector3(-h.x,  h.y,  h.z)
                };

                AddQuad(corners[0], corners[3], corners[2], corners[1]); // Back (-Z)
                AddQuad(corners[5], corners[6], corners[7], corners[4]); // Front (+Z)
                AddQuad(corners[4], corners[7], corners[3], corners[0]); // Left (-X)
                AddQuad(corners[1], corners[2], corners[6], corners[5]); // Right (+X)
                AddQuad(corners[3], corners[7], corners[6], corners[2]); // Top (+Y)
                AddQuad(corners[4], corners[0], corners[1], corners[5]); // Bottom (-Y)
            }

            public void AddBeveledBox(Vector3 center, Vector3 size, Quaternion rot)
            {
                // Slightly rounded pillow-like sandbag box using central body + tapered top/side caps
                AddBox(center, new Vector3(size.x, size.y * 0.78f, size.z * 0.90f), rot);
                AddBox(center + rot * new Vector3(0f, size.y * 0.08f, 0f), new Vector3(size.x * 0.84f, size.y * 0.84f, size.z), rot);
            }

            public void AddStrut(Vector3 a, Vector3 b, float thickness)
            {
                Vector3 diff = b - a;
                float len = diff.magnitude;
                if (len < 0.001f) return;
                Vector3 mid = (a + b) * 0.5f;
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, diff / len);
                AddBox(mid, new Vector3(thickness, len, thickness), rot);
            }

            private void AddQuad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
            {
                int b = _verts.Count;
                _verts.Add(v0);
                _verts.Add(v1);
                _verts.Add(v2);
                _verts.Add(v3);

                _uvs.Add(new Vector2(0f, 0f));
                _uvs.Add(new Vector2(0f, 1f));
                _uvs.Add(new Vector2(1f, 1f));
                _uvs.Add(new Vector2(1f, 0f));

                _tris.Add(b + 0);
                _tris.Add(b + 1);
                _tris.Add(b + 2);
                _tris.Add(b + 0);
                _tris.Add(b + 2);
                _tris.Add(b + 3);
            }

            public Mesh ToMesh(string meshName)
            {
                Mesh m = new Mesh();
                m.name = meshName;
                m.vertices = _verts.ToArray();
                m.uv = _uvs.ToArray();
                m.triangles = _tris.ToArray();
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
