using System;
using UnityEngine;

namespace Nomonhan.TerrainArt
{
    /// <summary>
    /// Populates the 1200m x 1200m Hailar Urban & Fortress Assault map with:
    /// 1. Outer Rail Station (Stage 1): station depot, steel tracks, freight boxcars, brick blocks
    /// 2. Central Municipal Plaza (Stage 2): tiered civic buildings, monument, street barricades, bombed-out ruins
    /// 3. Hailar Fortress Ridge (Stage 3): elevated reinforced concrete citadel, observation cupola,
    ///    6 hillside concrete pillboxes/bunkers, AT hedgehogs, and artillery revetments.
    /// </summary>
    public static class NomonhanUrbanDecorator
    {
        public static GameObject DecorateUrbanBattlefield(Transform parent, Func<float, float, float> heightSampler = null)
        {
            Func<float, float, float> sampleH = heightSampler ?? HailarUrbanHeightmapMath.SampleHeightMeters;

            GameObject root = new GameObject("NomonhanUrbanBattlefieldDecorations");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            Material brickRedMat = ShaderCompat.CreateLitMaterial("Urban_BrickRed", new Color(0.52f, 0.29f, 0.22f), 0.08f, 0.0f);
            Material stuccoMat = ShaderCompat.CreateLitMaterial("Urban_Stucco", new Color(0.66f, 0.61f, 0.52f), 0.08f, 0.0f);
            Material concreteMat = ShaderCompat.CreateLitMaterial("Urban_FortressConcrete", new Color(0.47f, 0.48f, 0.45f), 0.14f, 0.0f);
            Material darkConcreteMat = ShaderCompat.CreateLitMaterial("Urban_DarkConcrete", new Color(0.32f, 0.33f, 0.31f), 0.18f, 0.0f);
            Material roofMat = ShaderCompat.CreateLitMaterial("Urban_RoofSlate", new Color(0.24f, 0.25f, 0.28f), 0.16f, 0.0f);
            Material windowDarkMat = ShaderCompat.CreateLitMaterial("Urban_WindowDark", new Color(0.08f, 0.10f, 0.13f), 0.45f, 0.2f);
            Material woodMat = ShaderCompat.CreateLitMaterial("Urban_Wood", new Color(0.38f, 0.27f, 0.17f), 0.10f, 0.0f);
            Material sandbagMat = ShaderCompat.CreateLitMaterial("Urban_Sandbag", new Color(0.64f, 0.57f, 0.41f), 0.06f, 0.0f);
            Material steelMat = ShaderCompat.CreateLitMaterial("Urban_Steel", new Color(0.25f, 0.24f, 0.23f), 0.35f, 0.6f);

            // 1. Stage 1 — Outer Rail Station & Freight Yard (X ~ 352, Z ~ 420..700)
            BuildRailStationZone(root.transform, sampleH, brickRedMat, roofMat, windowDarkMat, woodMat, steelMat, sandbagMat);

            // 2. Stage 1 -> Stage 2 Urban District: Detailed multi-story buildings & bombed-out ruins
            BuildUrbanDistrictBlocks(root.transform, sampleH, brickRedMat, stuccoMat, concreteMat, roofMat, windowDarkMat, sandbagMat);

            // 3. Stage 2 — Central Municipal Plaza (610, 650): Civic Monument & Barricades
            BuildCentralPlazaLandmarks(root.transform, sampleH, darkConcreteMat, concreteMat, sandbagMat, stuccoMat, roofMat, windowDarkMat);

            // 4. Stage 3 — Elevated Hailar Fortress Bastion (885, 580, Y ~ 50m)
            BuildHailarFortress(root.transform, sampleH, concreteMat, darkConcreteMat, windowDarkMat, sandbagMat, steelMat, woodMat);

            // 5. Avenue telegraph poles & street details
            BuildStreetDetails(root.transform, sampleH, woodMat, steelMat, sandbagMat);

            Physics.SyncTransforms();
            return root;
        }

        private static void BuildRailStationZone(
            Transform parent, Func<float, float, float> sampleH,
            Material brickMat, Material roofMat, Material winMat, Material woodMat, Material steelMat, Material sandbagMat)
        {
            Transform railRoot = new GameObject("OuterRailStation").transform;
            railRoot.SetParent(parent, false);

            // Station House at (395, 560)
            SpawnDetailedBuilding(railRoot, "HailarStationDepot", new Vector3(402f, sampleH(402f, 560f), 560f),
                new Vector3(14f, 8.5f, 26f), 2, brickMat, roofMat, winMat);

            // 4 weathered freight boxcars along the rail line (X=352) providing tactical linear cover
            float[] carZ = { 465f, 515f, 608f, 655f };
            for (int i = 0; i < carZ.Length; i++)
            {
                Vector3 p = new Vector3(352f, sampleH(352f, carZ[i]), carZ[i]);
                GameObject car = new GameObject("FreightBoxcar_" + i);
                car.transform.SetParent(railRoot, false);
                car.transform.position = p;
                AddPart(car.transform, "Body", new Vector3(0f, 1.9f, 0f), new Vector3(3.1f, 2.8f, 11.5f), woodMat, true);
                AddPart(car.transform, "Roof", new Vector3(0f, 3.45f, 0f), new Vector3(3.3f, 0.35f, 11.8f), steelMat, false);
                AddPart(car.transform, "Bogies", new Vector3(0f, 0.35f, 0f), new Vector3(2.4f, 0.7f, 10.6f), steelMat, false);
            }

            // Station sandbag checkpoints
            SpawnBarricade(railRoot, "StationBarricade_N", new Vector3(374f, sampleH(374f, 586f), 586f), 0f, sandbagMat);
            SpawnBarricade(railRoot, "StationBarricade_S", new Vector3(374f, sampleH(374f, 534f), 534f), 0f, sandbagMat);
        }

        private static void BuildUrbanDistrictBlocks(
            Transform parent, Func<float, float, float> sampleH,
            Material brickMat, Material stuccoMat, Material concreteMat, Material roofMat, Material winMat, Material sandbagMat)
        {
            Transform cityRoot = new GameObject("UrbanDistrictBlocks").transform;
            cityRoot.SetParent(parent, false);

            // Curated urban layout leaving clear wide avenues (Z=580, Z=720, Z=440) and cross-streets (X=370, X=610, X=740)
            Vector3[] buildingSites =
            {
                // West Outer Town
                new Vector3(445f, 0f, 505f), new Vector3(445f, 0f, 645f), new Vector3(445f, 0f, 775f),
                new Vector3(515f, 0f, 505f), new Vector3(515f, 0f, 645f), new Vector3(515f, 0f, 775f),
                new Vector3(515f, 0f, 395f), new Vector3(445f, 0f, 395f),
                // Mid-Town flanking Central Plaza
                new Vector3(560f, 0f, 510f), new Vector3(665f, 0f, 510f), new Vector3(665f, 0f, 775f),
                new Vector3(560f, 0f, 775f), new Vector3(665f, 0f, 395f), new Vector3(715f, 0f, 515f),
                new Vector3(715f, 0f, 650f), new Vector3(715f, 0f, 775f)
            };

            for (int i = 0; i < buildingSites.Length; i++)
            {
                Vector3 pos = buildingSites[i];
                pos.y = sampleH(pos.x, pos.z);

                if (i % 4 == 2)
                {
                    // Bombed-out L-shaped ruin with interior cover
                    SpawnRuinedBuilding(cityRoot, "CityRuin_" + i, pos, (i % 2 == 0) ? brickMat : stuccoMat, concreteMat);
                }
                else
                {
                    int floors = 2 + (i % 3); // 2 to 4 stories
                    float w = 15f + (i % 3) * 4f;
                    float d = 14f + ((i + 1) % 3) * 4f;
                    float h = floors * 3.6f;
                    Material facade = (i % 3 == 0) ? brickMat : (i % 3 == 1 ? stuccoMat : concreteMat);
                    SpawnDetailedBuilding(cityRoot, "UrbanBlock_" + i, pos, new Vector3(w, h, d), floors, facade, roofMat, winMat);
                }

                // Street-level sandbag cover facing main assault corridors
                if (i % 2 == 0)
                {
                    float offsetZ = pos.z < 580f ? 12f : -12f;
                    Vector3 bPos = new Vector3(pos.x, sampleH(pos.x, pos.z + offsetZ), pos.z + offsetZ);
                    SpawnBarricade(cityRoot, "StreetCover_" + i, bPos, (i % 3) * 15f, sandbagMat);
                }
            }
        }

        private static void BuildCentralPlazaLandmarks(
            Transform parent, Func<float, float, float> sampleH,
            Material darkConcreteMat, Material concreteMat, Material sandbagMat, Material stuccoMat, Material roofMat, Material winMat)
        {
            Transform plazaRoot = new GameObject("CentralMunicipalPlaza").transform;
            plazaRoot.SetParent(parent, false);

            // Central stone monument / obelisk at (610, 650)
            Vector3 c = new Vector3(HailarUrbanHeightmapMath.PlazaX, sampleH(HailarUrbanHeightmapMath.PlazaX, HailarUrbanHeightmapMath.PlazaZ), HailarUrbanHeightmapMath.PlazaZ);
            GameObject mon = new GameObject("PlazaMonument");
            mon.transform.SetParent(plazaRoot, false);
            mon.transform.position = c;
            AddPart(mon.transform, "SteppedBase", new Vector3(0f, 0.55f, 0f), new Vector3(9.5f, 1.1f, 9.5f), darkConcreteMat, true);
            AddPart(mon.transform, "Pedestal", new Vector3(0f, 2.2f, 0f), new Vector3(4.2f, 2.4f, 4.2f), concreteMat, true);
            AddPart(mon.transform, "Obelisk", new Vector3(0f, 7.2f, 0f), new Vector3(1.8f, 8.0f, 1.8f), stuccoMat, true);

            // Sandbag defensive ring around plaza approaches
            SpawnBarricade(plazaRoot, "PlazaBarricade_W", new Vector3(c.x - 24f, sampleH(c.x - 24f, c.z), c.z), 90f, sandbagMat);
            SpawnBarricade(plazaRoot, "PlazaBarricade_E", new Vector3(c.x + 24f, sampleH(c.x + 24f, c.z), c.z), 90f, sandbagMat);
            SpawnBarricade(plazaRoot, "PlazaBarricade_N", new Vector3(c.x, sampleH(c.x, c.z + 22f), c.z + 22f), 0f, sandbagMat);
            SpawnBarricade(plazaRoot, "PlazaBarricade_S", new Vector3(c.x, sampleH(c.x, c.z - 22f), c.z - 22f), 0f, sandbagMat);

            // Municipal Hall overlooking the plaza from the north
            Vector3 hallPos = new Vector3(610f, sampleH(610f, 700f), 700f);
            SpawnDetailedBuilding(plazaRoot, "MunicipalHall", hallPos, new Vector3(26f, 12.5f, 15f), 3, stuccoMat, roofMat, winMat);
        }

        private static void BuildHailarFortress(
            Transform parent, Func<float, float, float> sampleH,
            Material concreteMat, Material darkConcreteMat, Material winMat, Material sandbagMat, Material steelMat, Material woodMat)
        {
            Transform fortRoot = new GameObject("HailarFortressBastion").transform;
            fortRoot.SetParent(parent, false);

            // 1. Enterable Hollow Reinforced Concrete Main Citadel on the high ridge (925, 580)
            // Built with perimeter bunker walls + 4 wide open doorways (West/East/North/South) so infantry can storm inside!
            Vector3 citPos = new Vector3(925f, sampleH(925f, 580f), 580f);
            GameObject citadel = new GameObject("HailarFortress_MainCitadel");
            citadel.transform.SetParent(fortRoot, false);
            citadel.transform.position = citPos;

            // Hollow perimeter walls (30m x 42m footprint, 10m wide doorways on all 4 sides)
            AddPart(citadel.transform, "CitadelWall_WN", new Vector3(-15f, 3.5f, 13f), new Vector3(2.4f, 7.0f, 16f), darkConcreteMat, true);
            AddPart(citadel.transform, "CitadelWall_WS", new Vector3(-15f, 3.5f, -13f), new Vector3(2.4f, 7.0f, 16f), darkConcreteMat, true);
            AddPart(citadel.transform, "CitadelWall_EN", new Vector3(15f, 3.5f, 13f), new Vector3(2.4f, 7.0f, 16f), darkConcreteMat, true);
            AddPart(citadel.transform, "CitadelWall_ES", new Vector3(15f, 3.5f, -13f), new Vector3(2.4f, 7.0f, 16f), darkConcreteMat, true);
            AddPart(citadel.transform, "CitadelWall_NW", new Vector3(-9f, 3.5f, 21f), new Vector3(12f, 7.0f, 2.4f), concreteMat, true);
            AddPart(citadel.transform, "CitadelWall_NE", new Vector3(9f, 3.5f, 21f), new Vector3(12f, 7.0f, 2.4f), concreteMat, true);
            AddPart(citadel.transform, "CitadelWall_SW", new Vector3(-9f, 3.5f, -21f), new Vector3(12f, 7.0f, 2.4f), concreteMat, true);
            AddPart(citadel.transform, "CitadelWall_SE", new Vector3(9f, 3.5f, -21f), new Vector3(12f, 7.0f, 2.4f), concreteMat, true);

            // Overhead concrete bunker roof slab (elevated at Y=7.5m so infantry & vehicles walk cleanly underneath!)
            AddPart(citadel.transform, "CitadelRoofSlab", new Vector3(0f, 7.6f, 0f), new Vector3(33f, 1.4f, 45f), concreteMat, true);
            AddPart(citadel.transform, "FiringEmbrasureW", new Vector3(-16.2f, 6.2f, 0f), new Vector3(0.4f, 0.9f, 28f), winMat, false);

            // Interior command cover (small sandbag/command table in center of hall, plenty of room to walk around)
            AddPart(citadel.transform, "InteriorCommandTable", new Vector3(0f, 0.65f, 0f), new Vector3(4.0f, 1.3f, 3.0f), woodMat, true);

            // Armored steel-concrete fortress artillery cupolas mounted ON THE ROOF (Y=8.3m)
            SpawnArmoredCupola(citadel.transform, "Cupola_Main", new Vector3(0f, 8.3f, 0f), 5.6f, darkConcreteMat, steelMat);
            SpawnArmoredCupola(citadel.transform, "Cupola_North", new Vector3(-8f, 8.3f, 14f), 4.0f, darkConcreteMat, steelMat);
            SpawnArmoredCupola(citadel.transform, "Cupola_South", new Vector3(-8f, 8.3f, -14f), 4.0f, darkConcreteMat, steelMat);

            // Tall steel radio/observation mast on roof
            AddPart(citadel.transform, "RadioMast", new Vector3(6f, 15.5f, 6f), new Vector3(0.4f, 14f, 0.4f), steelMat, false);
            AddPart(citadel.transform, "RadioCrossbar", new Vector3(6f, 20.5f, 6f), new Vector3(0.25f, 0.25f, 4.5f), steelMat, false);

            // 2. Perimeter Reinforced Concrete Curtain Wall with 4 WIDE ENTRYWAYS:
            //    - West Main Gatehouse (832, 580, 26m wide)
            //    - West-North Artillery Breach (832, 650, 20m wide)
            //    - North Flanking Gate (895, 705, 22m wide)
            //    - South Flanking Gate (895, 455, 22m wide)
            BuildFortressCurtainWallSegment(fortRoot, "CurtainWall_WestSouth", sampleH, 832f, 455f, 832f, 560f, concreteMat, darkConcreteMat);
            BuildFortressCurtainWallSegment(fortRoot, "CurtainWall_WestMidN", sampleH, 832f, 600f, 832f, 636f, concreteMat, darkConcreteMat);
            BuildFortressCurtainWallSegment(fortRoot, "CurtainWall_WestFarN", sampleH, 832f, 664f, 832f, 705f, concreteMat, darkConcreteMat);
            BuildFortressCurtainWallSegment(fortRoot, "CurtainWall_NorthW", sampleH, 832f, 705f, 882f, 705f, concreteMat, darkConcreteMat);
            BuildFortressCurtainWallSegment(fortRoot, "CurtainWall_NorthE", sampleH, 908f, 705f, 965f, 705f, concreteMat, darkConcreteMat);
            BuildFortressCurtainWallSegment(fortRoot, "CurtainWall_SouthW", sampleH, 832f, 455f, 882f, 455f, concreteMat, darkConcreteMat);
            BuildFortressCurtainWallSegment(fortRoot, "CurtainWall_SouthE", sampleH, 908f, 455f, 965f, 455f, concreteMat, darkConcreteMat);

            // Massive Fortified Concrete Gatehouse Archway at Main Entrance (832, 580)
            Vector3 gatePos = new Vector3(832f, sampleH(832f, 580f), 580f);
            GameObject gate = new GameObject("Fortress_MainGatehouse");
            gate.transform.SetParent(fortRoot, false);
            gate.transform.position = gatePos;
            AddPart(gate.transform, "GateTower_N", new Vector3(0f, 4.5f, 13.5f), new Vector3(7.5f, 9.0f, 6.5f), darkConcreteMat, true);
            AddPart(gate.transform, "GateTower_S", new Vector3(0f, 4.5f, -13.5f), new Vector3(7.5f, 9.0f, 6.5f), darkConcreteMat, true);
            AddPart(gate.transform, "GateArchBridge", new Vector3(0f, 7.6f, 0f), new Vector3(6.8f, 2.6f, 22f), concreteMat, true);
            AddPart(gate.transform, "GateEmbrasure", new Vector3(-3.5f, 7.8f, 0f), new Vector3(0.25f, 0.7f, 14f), winMat, false);

            // 3. 4 Corner Guard Watchtowers
            Vector2[] towerCoords = { new Vector2(832f, 455f), new Vector2(832f, 705f), new Vector2(965f, 455f), new Vector2(965f, 705f) };
            for (int i = 0; i < towerCoords.Length; i++)
            {
                Vector3 tp = new Vector3(towerCoords[i].x, sampleH(towerCoords[i].x, towerCoords[i].y), towerCoords[i].y);
                SpawnFortressWatchtower(fortRoot, "FortressWatchtower_" + i, tp, concreteMat, darkConcreteMat, winMat);
            }

            // 4. 6 Concrete Pillboxes / Bunkers guarding the outer slopes & ramps
            Vector2[] bunkerCoords =
            {
                new Vector2(806f, 525f),
                new Vector2(806f, 635f),
                new Vector2(812f, 465f),
                new Vector2(812f, 715f),
                new Vector2(875f, 495f),
                new Vector2(875f, 665f)
            };
            for (int i = 0; i < bunkerCoords.Length; i++)
            {
                Vector3 bp = new Vector3(bunkerCoords[i].x, sampleH(bunkerCoords[i].x, bunkerCoords[i].y), bunkerCoords[i].y);
                SpawnConcretePillbox(fortRoot, "FortressPillbox_" + i, bp, concreteMat, darkConcreteMat, winMat);
            }

            // 5. Staggered Concrete Dragon's Teeth & Anti-Tank Hedgehogs along western slope
            for (int i = 0; i < 16; i++)
            {
                float hz = 445f + i * 18f;
                if (Mathf.Abs(hz - 580f) < 22f || Mathf.Abs(hz - 720f) < 20f) continue;
                Vector3 dtPos = new Vector3(792f + (i % 2) * 5f, sampleH(792f, hz), hz);
                AddPart(fortRoot, "DragonsTooth_" + i, dtPos + new Vector3(0f, 0.85f, 0f), new Vector3(1.5f, 1.7f, 1.5f), darkConcreteMat, true);
                if (i % 2 == 0)
                {
                    Vector3 hp = new Vector3(784f, sampleH(784f, hz), hz);
                    SpawnAntiTankHedgehog(fortRoot, "FortressHedgehog_" + i, hp, steelMat);
                }
            }

            // Courtyard ammo/supply stacks & sandbag gun pits
            SpawnBarricade(fortRoot, "FortressGateCover_N", new Vector3(856f, sampleH(856f, 602f), 602f), 90f, sandbagMat);
            SpawnBarricade(fortRoot, "FortressGateCover_S", new Vector3(856f, sampleH(856f, 558f), 558f), 90f, sandbagMat);
            AddPart(fortRoot, "FortressSupplyCrates_N", new Vector3(888f, sampleH(888f, 625f) + 0.9f, 625f), new Vector3(3.2f, 1.8f, 4.5f), woodMat, true);
            AddPart(fortRoot, "FortressSupplyCrates_S", new Vector3(888f, sampleH(888f, 535f) + 0.9f, 535f), new Vector3(3.2f, 1.8f, 4.5f), woodMat, true);
        }

        private static void SpawnArmoredCupola(Transform parent, string name, Vector3 localPos, float diameter, Material concreteMat, Material steelMat)
        {
            GameObject cup = new GameObject(name);
            cup.transform.SetParent(parent, false);
            cup.transform.localPosition = localPos;

            GameObject baseCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseCyl.name = "TurretDrum";
            baseCyl.transform.SetParent(cup.transform, false);
            baseCyl.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            baseCyl.transform.localScale = new Vector3(diameter, 1.1f, diameter);
            baseCyl.GetComponent<Renderer>().sharedMaterial = concreteMat;
            baseCyl.isStatic = true;

            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "ArmoredDome";
            dome.transform.SetParent(cup.transform, false);
            dome.transform.localPosition = new Vector3(0f, 2.0f, 0f);
            dome.transform.localScale = new Vector3(diameter * 0.96f, diameter * 0.48f, diameter * 0.96f);
            dome.GetComponent<Renderer>().sharedMaterial = steelMat;
            dome.isStatic = true;

            // Twin fortress gun barrels pointing west toward the attacking city
            AddPart(cup.transform, "FortressGunL", new Vector3(-diameter * 0.65f, 1.65f, 0.55f), new Vector3(diameter * 0.95f, 0.28f, 0.28f), steelMat, false);
            AddPart(cup.transform, "FortressGunR", new Vector3(-diameter * 0.65f, 1.65f, -0.55f), new Vector3(diameter * 0.95f, 0.28f, 0.28f), steelMat, false);
        }

        private static void BuildFortressCurtainWallSegment(
            Transform parent, string name, Func<float, float, float> sampleH,
            float ax, float az, float bx, float bz, Material wallMat, Material darkMat)
        {
            Vector2 a = new Vector2(ax, az);
            Vector2 b = new Vector2(bx, bz);
            float len = Vector2.Distance(a, b);
            int segs = Mathf.Max(2, Mathf.FloorToInt(len / 18f));
            float yaw = Mathf.Atan2(bx - ax, bz - az) * Mathf.Rad2Deg;

            for (int i = 0; i < segs; i++)
            {
                float t = (i + 0.5f) / segs;
                float wx = Mathf.Lerp(ax, bx, t);
                float wz = Mathf.Lerp(az, bz, t);
                float h = sampleH(wx, wz);

                GameObject w = new GameObject(name + "_" + i);
                w.transform.SetParent(parent, false);
                w.transform.position = new Vector3(wx, h, wz);
                w.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                float segLen = len / segs + 0.5f;
                AddPart(w.transform, "WallCore", new Vector3(0f, 2.4f, 0f), new Vector3(2.8f, 4.8f, segLen), wallMat, true);
                AddPart(w.transform, "CrenelA", new Vector3(0f, 5.2f, -segLen * 0.26f), new Vector3(3.0f, 1.1f, segLen * 0.30f), darkMat, true);
                AddPart(w.transform, "CrenelB", new Vector3(0f, 5.2f, segLen * 0.26f), new Vector3(3.0f, 1.1f, segLen * 0.30f), darkMat, true);
                AddPart(w.transform, "Buttress", new Vector3(-1.8f, 1.6f, 0f), new Vector3(1.6f, 3.2f, 1.8f), darkMat, true);
            }
        }

        private static void SpawnFortressWatchtower(Transform parent, string name, Vector3 groundPos, Material concreteMat, Material darkMat, Material winMat)
        {
            GameObject t = new GameObject(name);
            t.transform.SetParent(parent, false);
            t.transform.position = groundPos;

            AddPart(t.transform, "TowerShaft", new Vector3(0f, 4.5f, 0f), new Vector3(6.2f, 9.0f, 6.2f), concreteMat, true);
            AddPart(t.transform, "ObservationDeck", new Vector3(0f, 9.8f, 0f), new Vector3(7.4f, 2.2f, 7.4f), darkMat, true);
            AddPart(t.transform, "TowerSlitX", new Vector3(0f, 10.0f, 0f), new Vector3(7.55f, 0.65f, 4.8f), winMat, false);
            AddPart(t.transform, "TowerSlitZ", new Vector3(0f, 10.0f, 0f), new Vector3(4.8f, 0.65f, 7.55f), winMat, false);
            AddPart(t.transform, "TowerRoof", new Vector3(0f, 11.2f, 0f), new Vector3(8.0f, 0.7f, 8.0f), darkMat, true);
        }

        private static void BuildStreetDetails(Transform parent, Func<float, float, float> sampleH, Material woodMat, Material steelMat, Material sandbagMat)
        {
            Transform stRoot = new GameObject("UrbanStreetDetails").transform;
            stRoot.SetParent(parent, false);

            // Telegraph/lamp poles along main assault avenue (Z=564 and Z=596)
            for (float x = 320f; x <= 760f; x += 55f)
            {
                foreach (float z in new[] { 564f, 596f })
                {
                    Vector3 p = new Vector3(x, sampleH(x, z), z);
                    AddPart(stRoot, "TelegraphPole", p + new Vector3(0f, 3.4f, 0f), new Vector3(0.24f, 6.8f, 0.24f), woodMat, true);
                    AddPart(stRoot, "PoleCrossarm", p + new Vector3(0f, 6.3f, 0f), new Vector3(0.18f, 0.18f, 1.8f), woodMat, false);
                }
            }
        }

        private static void SpawnDetailedBuilding(
            Transform parent, string name, Vector3 groundPos, Vector3 size, int floors,
            Material facadeMat, Material roofMat, Material winMat)
        {
            GameObject b = new GameObject(name);
            b.transform.SetParent(parent, false);
            b.transform.position = groundPos;

            // Ground plinth + main solid wall block
            AddPart(b.transform, "Plinth", new Vector3(0f, 0.4f, 0f), new Vector3(size.x + 0.5f, 0.8f, size.z + 0.5f), roofMat, false);
            AddPart(b.transform, "Walls", new Vector3(0f, size.y * 0.5f, 0f), size, facadeMat, true);

            // Recessed dark window bands on each floor (both X and Z faces)
            for (int f = 0; f < floors; f++)
            {
                float wy = 1.9f + f * 3.4f;
                if (wy > size.y - 1.0f) break;
                AddPart(b.transform, "WinBandX_" + f, new Vector3(0f, wy, 0f), new Vector3(size.x + 0.16f, 1.15f, size.z * 0.72f), winMat, false);
                AddPart(b.transform, "WinBandZ_" + f, new Vector3(0f, wy, 0f), new Vector3(size.x * 0.72f, 1.15f, size.z + 0.16f), winMat, false);
            }

            // Roof cornice + pitched/stepped roof cap (keep colliders so bullets/shells cannot pass through roofs)
            AddPart(b.transform, "Cornice", new Vector3(0f, size.y + 0.2f, 0f), new Vector3(size.x + 0.9f, 0.45f, size.z + 0.9f), roofMat, true);
            AddPart(b.transform, "RoofCap", new Vector3(0f, size.y + 0.85f, 0f), new Vector3(size.x * 0.82f, 0.9f, size.z * 0.82f), roofMat, true);
        }

        private static void SpawnRuinedBuilding(Transform parent, string name, Vector3 groundPos, Material brickMat, Material rubbleMat)
        {
            GameObject r = new GameObject(name);
            r.transform.SetParent(parent, false);
            r.transform.position = groundPos;

            // L-shaped broken walls with firing gaps + interior rubble pile
            AddPart(r.transform, "BrokenWall_N", new Vector3(0f, 2.6f, 5.5f), new Vector3(13f, 5.2f, 0.9f), brickMat, true);
            AddPart(r.transform, "BrokenWall_W", new Vector3(-6.0f, 2.0f, 0f), new Vector3(0.9f, 4.0f, 11f), brickMat, true);
            AddPart(r.transform, "LowWall_S", new Vector3(2.5f, 0.9f, -5.5f), new Vector3(8f, 1.8f, 0.9f), brickMat, true);
            AddPart(r.transform, "RubbleMound", new Vector3(-1.5f, 0.65f, 1.2f), new Vector3(5.5f, 1.3f, 4.2f), rubbleMat, true);
        }

        private static void SpawnConcretePillbox(Transform parent, string name, Vector3 groundPos, Material concreteMat, Material darkMat, Material slitMat)
        {
            GameObject pb = new GameObject(name);
            pb.transform.SetParent(parent, false);
            pb.transform.position = groundPos;

            AddPart(pb.transform, "BunkerBody", new Vector3(0f, 1.3f, 0f), new Vector3(6.8f, 2.6f, 7.6f), concreteMat, true);
            AddPart(pb.transform, "BunkerRoof", new Vector3(0f, 2.85f, 0f), new Vector3(7.6f, 0.7f, 8.4f), darkMat, true);
            AddPart(pb.transform, "FiringSlit_W", new Vector3(-3.45f, 1.65f, 0f), new Vector3(0.22f, 0.55f, 4.2f), slitMat, false);
        }

        private static void SpawnAntiTankHedgehog(Transform parent, string name, Vector3 groundPos, Material steelMat)
        {
            GameObject hh = new GameObject(name);
            hh.transform.SetParent(parent, false);
            hh.transform.position = groundPos;

            GameObject b1 = AddPart(hh.transform, "Beam1", new Vector3(0f, 0.9f, 0f), new Vector3(0.24f, 2.2f, 0.24f), steelMat, true);
            b1.transform.localRotation = Quaternion.Euler(35f, 0f, 35f);
            GameObject b2 = AddPart(hh.transform, "Beam2", new Vector3(0f, 0.9f, 0f), new Vector3(0.24f, 2.2f, 0.24f), steelMat, false);
            b2.transform.localRotation = Quaternion.Euler(-35f, 0f, 35f);
            GameObject b3 = AddPart(hh.transform, "Beam3", new Vector3(0f, 0.9f, 0f), new Vector3(0.24f, 2.2f, 0.24f), steelMat, false);
            b3.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        }

        private static void SpawnBarricade(Transform parent, string name, Vector3 groundPos, float yawDeg, Material mat)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = name;
            bar.transform.SetParent(parent, false);
            bar.transform.position = groundPos + new Vector3(0f, 0.58f, 0f);
            bar.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            bar.transform.localScale = new Vector3(5.8f, 1.15f, 1.15f);
            bar.GetComponent<Renderer>().sharedMaterial = mat;
            bar.isStatic = true;
        }

        private static GameObject AddPart(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            if (!keepCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.Destroy(c);
            }
            return go;
        }

        /// <summary>
        /// Generates a crisp 512x512 topographical + city-grid + Hailar Fortress tactical map texture.
        /// </summary>
        public static Texture2D GenerateUrbanTacticalMapTexture(int size = 512)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "HailarUrban_TacticalMap";
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float wz = (y + 0.5f) / size * NomonhanHeightmapMath.TerrainLengthMeters;
                for (int x = 0; x < size; x++)
                {
                    float wx = (x + 0.5f) / size * NomonhanHeightmapMath.TerrainWidthMeters;
                    float h = HailarUrbanHeightmapMath.SampleHeightMeters(wx, wz);

                    // Topographical elevation tint (khaki plains -> grey town -> warm fortress ridge)
                    float elevT = Mathf.Clamp01((h - 17f) / 36f);
                    Color col = Color.Lerp(new Color(0.24f, 0.27f, 0.21f), new Color(0.46f, 0.40f, 0.30f), elevT);

                    // Contour lines every 6m
                    if (Mathf.Abs((h % 6f) - 3f) < 0.22f)
                    {
                        col *= 0.84f;
                    }

                    // Railway line (X ~ 352)
                    if (Mathf.Abs(wx - 352f) < 5f && wz > 320f && wz < 840f)
                    {
                        col = new Color(0.16f, 0.16f, 0.18f);
                    }
                    // Main urban avenues
                    else if ((Mathf.Abs(wz - 580f) < 11f && wx > 160f && wx < 960f) ||
                             (Mathf.Abs(wz - 720f) < 8f && wx > 280f && wx < 880f) ||
                             (Mathf.Abs(wz - 440f) < 8f && wx > 280f && wx < 840f) ||
                             ((Mathf.Abs(wx - 370f) < 8f || Mathf.Abs(wx - 610f) < 10f || Mathf.Abs(wx - 740f) < 8f) && wz > 360f && wz < 820f))
                    {
                        col = new Color(0.56f, 0.52f, 0.46f);
                    }

                    // Hailar Fortress Citadel footprint on east ridge
                    if (wx > 895f && wx < 955f && wz > 545f && wz < 615f)
                    {
                        col = new Color(0.68f, 0.34f, 0.26f);
                    }
                    // Anti-tank ditch line
                    else if (Mathf.Abs(wx - 775f) < 6f && wz > 410f && wz < 760f && Mathf.Abs(wz - 580f) > 22f && Mathf.Abs(wz - 720f) > 20f)
                    {
                        col = new Color(0.15f, 0.13f, 0.11f);
                    }

                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
