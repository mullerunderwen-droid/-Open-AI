using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nomonhan.TerrainArt
{
    /// <summary>
    /// Multi-part hierarchical procedural 3D war mesh factory for 1939 Battle of Khalkhin Gol (Nomonhan).
    /// Constructs historically recognizable GameObject hierarchies with canonical animation/gameplay pivots:
    /// Hull, TurretPivot, GunBarrelPivot, MuzzlePoint, LeftTrack, RightTrack, WheelsRoot,
    /// PropellerPivot, BombPylons, CommanderHatch, and soldier WeaponMount.
    /// </summary>
    public static class ProceduralWarMeshFactory
    {
        public const string PivotHull = "Hull";
        public const string PivotTurret = "TurretPivot";
        public const string PivotGunBarrel = "GunBarrelPivot";
        public const string PivotMuzzle = "MuzzlePoint";
        public const string PivotLeftTrack = "LeftTrack";
        public const string PivotRightTrack = "RightTrack";
        public const string PivotWheelsRoot = "WheelsRoot";
        public const string PivotPropeller = "PropellerPivot";
        public const string PivotBombPylons = "BombPylons";
        public const string PivotCommanderHatch = "CommanderHatch";
        public const string PivotWeaponMount = "WeaponMount";

        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        /// <summary>
        /// Unified entry point matching all StreamingAssets/NomonhanData IDs plus "ija_soldier" / "ussr_soldier".
        /// </summary>
        public static GameObject CreateAssetById(string definitionId, Transform parent = null)
        {
            if (string.IsNullOrEmpty(definitionId))
            {
                throw new ArgumentException("definitionId cannot be null or empty", "definitionId");
            }

            GameObject go;
            string normalizedId = definitionId.Trim().ToLowerInvariant();
            if (normalizedId.StartsWith("ija_soldier:", StringComparison.Ordinal))
            {
                string wpn = normalizedId.Substring("ija_soldier:".Length);
                go = CreateIjaSoldier(string.IsNullOrEmpty(wpn) ? "ija_type38_rifle" : wpn);
                if (parent != null && go != null) go.transform.SetParent(parent, false);
                return go;
            }
            if (normalizedId.StartsWith("ussr_soldier:", StringComparison.Ordinal))
            {
                string wpn = normalizedId.Substring("ussr_soldier:".Length);
                go = CreateUssrSoldier(string.IsNullOrEmpty(wpn) ? "ussr_mosin_m9130" : wpn);
                if (parent != null && go != null) go.transform.SetParent(parent, false);
                return go;
            }

            switch (normalizedId)
            {
                // IJA Armor, Artillery, Aircraft
                case "ija_type95_hago": go = CreateIjaType95HaGo(); break;
                case "ija_type97_chiha": go = CreateIjaType97ChiHa(); break;
                case "ija_type95_heavy": go = CreateIjaType97ChiHa(); go.name = "ija_type95_heavy"; go.transform.localScale = new Vector3(1.22f, 1.18f, 1.28f); break;
                case "ija_type94_truck": go = CreateTroopTruck("ija_type94_truck", new Color(0.55f, 0.48f, 0.30f)); break;
                case "ija_type94_37mm_at": go = CreateIjaType94AtGun(); break;
                case "ija_type98_20mm_aa": go = CreateIjaType94AtGun(); go.name = "ija_type98_20mm_aa"; break;
                case "ija_type90_75mm_field": go = CreateIjaType90FieldGun(); break;
                case "ija_ki27_nate": go = CreateIjaKi27Nate(); break;

                // IJA Infantry & Weapons
                case "ija_soldier": go = CreateIjaSoldier("ija_type38_rifle"); break;
                case "ija_type38_rifle": go = CreateIjaType38Rifle(); break;
                case "ija_type100_smg": go = CreateIjaType96Lmg(); go.name = "ija_type100_smg"; go.transform.localScale = new Vector3(0.88f, 0.88f, 0.78f); break;
                case "ija_type97_sniper": go = CreateIjaType38Rifle(); go.name = "ija_type97_sniper"; break;
                case "ija_type97_at_rifle": go = CreateIjaType38Rifle(); go.name = "ija_type97_at_rifle"; go.transform.localScale = new Vector3(1.15f, 1.15f, 1.38f); break;
                case "ija_type96_lmg": go = CreateIjaType96Lmg(); break;
                case "ija_type92_hmg": go = CreateIjaType92Hmg(); break;
                case "ija_type89_discharger": go = CreateIjaType89Discharger(); break;
                case "ija_type97_81mm_mortar": go = CreateIjaType89Discharger(); go.name = "ija_type97_81mm_mortar"; go.transform.localScale = new Vector3(1.3f, 1.35f, 1.3f); break;

                // USSR Armor, Artillery, Aircraft
                case "ussr_bt7_1937": go = CreateUssrBt7(); break;
                case "ussr_t26_1933": go = CreateUssrT26(); break;
                case "ussr_t35_heavy": go = CreateUssrT26(); go.name = "ussr_t35_heavy"; go.transform.localScale = new Vector3(1.26f, 1.20f, 1.42f); break;
                case "ussr_ba10_ac": go = CreateUssrBa10(); break;
                case "ussr_zis5_truck": go = CreateTroopTruck("ussr_zis5_truck", new Color(0.28f, 0.36f, 0.22f)); break;
                case "ussr_m1937_45mm_at": go = CreateUssrM1937AtGun(); break;
                case "ussr_61k_37mm_aa": go = CreateUssrM1937AtGun(); go.name = "ussr_61k_37mm_aa"; break;
                case "ussr_m1936_76mm_f22": go = CreateUssrM1936F22FieldGun(); break;
                case "ussr_i16_type10": go = CreateUssrI16Type10(); break;

                // USSR Infantry & Weapons
                case "ussr_soldier": go = CreateUssrSoldier("ussr_mosin_m9130"); break;
                case "ussr_mosin_m9130": go = CreateUssrMosinM9130(); break;
                case "ussr_ppd38_smg": go = CreateUssrDp27Lmg(); go.name = "ussr_ppd38_smg"; go.transform.localScale = new Vector3(0.90f, 0.90f, 0.78f); break;
                case "ussr_mosin_sniper": go = CreateUssrMosinM9130(); go.name = "ussr_mosin_sniper"; break;
                case "ussr_ptr_at_rifle": go = CreateUssrMosinM9130(); go.name = "ussr_ptr_at_rifle"; go.transform.localScale = new Vector3(1.15f, 1.15f, 1.42f); break;
                case "ussr_dp27_lmg": go = CreateUssrDp27Lmg(); break;
                case "ussr_maxim_m1910": go = CreateUssrMaximM1910(); break;
                case "ussr_rm38_50mm_mortar": go = CreateIjaType89Discharger(); go.name = "ussr_rm38_50mm_mortar"; go.transform.localScale = new Vector3(1.15f, 1.2f, 1.15f); break;

                default:
                    // Fallback generic crate/vehicle placeholder so unknown custom IDs never NRE
                    go = CreateIjaType95HaGo();
                    go.name = definitionId;
                    break;
            }

            if (parent != null && go != null)
            {
                go.transform.SetParent(parent, false);
            }
            return go;
        }

        // =====================================================================
        // IJA ARMORED VEHICLES, ARTILLERY & AIRCRAFT
        // =====================================================================

        public static GameObject CreateIjaType95HaGo()
        {
            GameObject root = CreateRoot("ija_type95_hago");
            Material camo = GetIjaArmorMat();
            Material trackMat = GetTrackRubberSteelMat();
            Material gunSteel = GetGunmetalMat();

            // Hull (~4.30m long, 2.07m wide)
            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "LowerHull", new Vector3(0f, 0.58f, 0f), new Vector3(1.52f, 0.56f, 4.10f), camo, true);
            AddBoxPart(hull, "GlacisPlate", new Vector3(0f, 0.88f, 1.35f), new Vector3(1.48f, 0.34f, 1.15f), camo, false, Quaternion.Euler(22f, 0f, 0f));
            AddBoxPart(hull, "Superstructure", new Vector3(0f, 1.04f, -0.05f), new Vector3(1.58f, 0.44f, 2.15f), camo, true);
            AddBoxPart(hull, "EngineDeck", new Vector3(0f, 0.94f, -1.52f), new Vector3(1.44f, 0.36f, 1.02f), camo, false);
            AddBoxPart(hull, "LeftFender", new Vector3(-0.92f, 0.82f, 0f), new Vector3(0.34f, 0.07f, 4.22f), camo, false);
            AddBoxPart(hull, "RightFender", new Vector3(0.92f, 0.82f, 0f), new Vector3(0.34f, 0.07f, 4.22f), camo, false);

            BuildTrackedRunningGear(root.transform, 0.88f, 4.05f, 0.30f, 4, 0.34f, trackMat, camo);

            // Offset conical/bell turret + commander cupola
            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(-0.08f, 1.26f, 0.15f));
            AddCylinderPart(turret, "TurretBody", new Vector3(0f, 0.26f, 0f), 0.64f, 0.52f, 12, camo, true);
            Transform hatch = CreatePivot(turret, PivotCommanderHatch, new Vector3(0.05f, 0.54f, -0.06f));
            AddCylinderPart(hatch, "Cupola", new Vector3(0f, 0.10f, 0f), 0.26f, 0.20f, 10, camo, false);

            // 37mm Type 94 Tank Gun
            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, new Vector3(0f, 0.26f, 0.58f));
            AddBoxPart(gunPivot, "Mantlet", new Vector3(0f, 0f, 0.08f), new Vector3(0.36f, 0.28f, 0.22f), camo, false);
            AddBarrelZ(gunPivot, "Barrel37mm", new Vector3(0f, 0f, 0.68f), 0.045f, 1.18f, gunSteel);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0f, 1.30f));

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        public static GameObject CreateIjaType97ChiHa()
        {
            GameObject root = CreateRoot("ija_type97_chiha");
            Material camo = GetIjaArmorMat();
            Material trackMat = GetTrackRubberSteelMat();
            Material gunSteel = GetGunmetalMat();

            // Hull (~5.50m long, 2.33m wide)
            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "LowerHull", new Vector3(0f, 0.62f, 0f), new Vector3(1.76f, 0.64f, 5.35f), camo, true);
            AddBoxPart(hull, "UpperSuperstructure", new Vector3(0f, 1.12f, 0.10f), new Vector3(1.84f, 0.46f, 2.75f), camo, true);
            AddBoxPart(hull, "SlopedGlacis", new Vector3(0f, 0.96f, 1.92f), new Vector3(1.72f, 0.34f, 1.25f), camo, false, Quaternion.Euler(26f, 0f, 0f));
            AddBoxPart(hull, "EngineDeckLouvers", new Vector3(0f, 1.00f, -1.92f), new Vector3(1.68f, 0.42f, 1.52f), camo, false);
            AddBoxPart(hull, "LeftFender", new Vector3(-1.05f, 0.88f, 0f), new Vector3(0.36f, 0.08f, 5.45f), camo, false);
            AddBoxPart(hull, "RightFender", new Vector3(1.05f, 0.88f, 0f), new Vector3(0.36f, 0.08f, 5.45f), camo, false);

            BuildTrackedRunningGear(root.transform, 1.02f, 5.25f, 0.34f, 6, 0.36f, trackMat, camo);

            // Asymmetric Chi-Ha Turret + iconic tubular horseshoe radio handrail antenna!
            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(0.10f, 1.35f, 0.25f));
            AddCylinderPart(turret, "TurretShell", new Vector3(0f, 0.28f, -0.05f), 0.78f, 0.56f, 14, camo, true);
            Transform hatch = CreatePivot(turret, PivotCommanderHatch, new Vector3(0.12f, 0.58f, -0.14f));
            AddCylinderPart(hatch, "CommanderCupola", new Vector3(0f, 0.12f, 0f), 0.30f, 0.24f, 10, camo, false);

            // Iconic Type 97 horseshoe frame antenna around turret roof
            for (int a = -3; a <= 3; a++)
            {
                float rad = a * 26f * Mathf.Deg2Rad;
                Vector3 antPos = new Vector3(Mathf.Sin(rad) * 0.82f, 0.66f, -Mathf.Cos(rad) * 0.82f);
                AddBoxPart(turret, "HandrailAntennaSeg_" + (a + 3), antPos, new Vector3(0.36f, 0.035f, 0.035f), gunSteel, false, Quaternion.Euler(0f, -a * 26f, 0f));
            }

            // Short 57mm Type 97 Tank Gun
            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, new Vector3(0f, 0.26f, 0.72f));
            AddBoxPart(gunPivot, "GunMantlet", new Vector3(0f, 0f, 0.08f), new Vector3(0.44f, 0.32f, 0.24f), camo, false);
            AddBarrelZ(gunPivot, "Barrel57mm", new Vector3(0f, 0f, 0.52f), 0.062f, 0.88f, gunSteel);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0f, 0.98f));

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        public static GameObject CreateIjaType94AtGun()
        {
            return BuildSplitTrailArtillery(
                "ija_type94_37mm_at",
                GetIjaArmorMat(),
                0.56f, 1.15f, 0.92f, 1.65f, 0.038f, 2.35f);
        }

        public static GameObject CreateIjaType90FieldGun()
        {
            return BuildSplitTrailArtillery(
                "ija_type90_75mm_field",
                GetIjaArmorMat(),
                0.68f, 1.48f, 1.24f, 2.45f, 0.065f, 3.10f);
        }

        public static GameObject CreateIjaKi27Nate()
        {
            GameObject root = CreateRoot("ija_ki27_nate");
            Material ijaGreyGreen = ShaderCompat.CreateLitMaterial("Nomonhan_Ki27_Hairyokushoku", new Color(0.71f, 0.73f, 0.66f), 0.32f, 0.18f);
            Material cowlBlack = GetGunmetalMat();
            Material hinomaruRed = ShaderCompat.CreateLitMaterial("Nomonhan_HinomaruRed", new Color(0.74f, 0.12f, 0.12f), 0.22f, 0.0f);
            Material canopyGlass = ShaderCompat.CreateWaterMaterial("Nomonhan_CanopyGlass", new Color(0.55f, 0.72f, 0.80f, 0.58f), 0.90f);

            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            // Fuselage & radial engine cowling
            AddCylinderZ(hull, "Fuselage", new Vector3(0f, 1.35f, -0.35f), 0.56f, 6.80f, 12, ijaGreyGreen, true);
            AddCylinderZ(hull, "RadialCowling", new Vector3(0f, 1.35f, 3.12f), 0.62f, 0.75f, 14, cowlBlack, false);

            // Low elliptical wing + Hinomaru roundels
            AddBoxPart(hull, "MainWing", new Vector3(0f, 1.05f, 0.85f), new Vector3(11.3f, 0.14f, 1.85f), ijaGreyGreen, true);
            AddCylinderPart(hull, "HinomaruL", new Vector3(-3.6f, 1.13f, 0.85f), 0.62f, 0.02f, 14, hinomaruRed, false);
            AddCylinderPart(hull, "HinomaruR", new Vector3(3.6f, 1.13f, 0.85f), 0.62f, 0.02f, 14, hinomaruRed, false);

            // Tailplane & vertical fin
            AddBoxPart(hull, "Tailplane", new Vector3(0f, 1.42f, -3.45f), new Vector3(3.4f, 0.10f, 0.88f), ijaGreyGreen, false);
            AddBoxPart(hull, "VerticalFin", new Vector3(0f, 2.02f, -3.52f), new Vector3(0.12f, 1.28f, 1.05f), ijaGreyGreen, false);

            // Greenhouse canopy
            Transform hatch = CreatePivot(hull, PivotCommanderHatch, new Vector3(0f, 1.88f, 0.55f));
            AddBoxPart(hatch, "Canopy", Vector3.zero, new Vector3(0.62f, 0.44f, 1.45f), canopyGlass, false);

            // Iconic Ki-27 fixed spatted "trouser" landing gear
            Transform wheels = CreatePivot(root.transform, PivotWheelsRoot, Vector3.zero);
            AddBoxPart(wheels, "LeftGearSpat", new Vector3(-1.35f, 0.58f, 1.25f), new Vector3(0.28f, 0.86f, 0.92f), ijaGreyGreen, false);
            AddBoxPart(wheels, "RightGearSpat", new Vector3(1.35f, 0.58f, 1.25f), new Vector3(0.28f, 0.86f, 0.92f), ijaGreyGreen, false);
            AddWheelX(wheels, "LeftMainWheel", new Vector3(-1.35f, 0.34f, 1.25f), 0.34f, 0.18f, cowlBlack);
            AddWheelX(wheels, "RightMainWheel", new Vector3(1.35f, 0.34f, 1.25f), 0.34f, 0.18f, cowlBlack);

            // 2-blade Propeller
            Transform prop = CreatePivot(root.transform, PivotPropeller, new Vector3(0f, 1.35f, 3.56f));
            AddCylinderZ(prop, "Spinner", new Vector3(0f, 0f, 0.12f), 0.18f, 0.28f, 10, cowlBlack, false);
            AddBoxPart(prop, "PropBlades", new Vector3(0f, 0f, 0.05f), new Vector3(0.16f, 2.65f, 0.04f), cowlBlack, false);

            // Twin 7.7mm Cowl MGs + 4x 25kg underwing bomb racks
            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(0f, 1.65f, 2.65f));
            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, Vector3.zero);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0f, 1.05f));

            Transform pylons = CreatePivot(root.transform, PivotBombPylons, new Vector3(0f, 0.92f, 0.85f));
            float[] bombX = new float[] { -2.2f, -1.65f, 1.65f, 2.2f };
            for (int i = 0; i < bombX.Length; i++)
            {
                AddCylinderZ(pylons, "Bomb25kg_" + i, new Vector3(bombX[i], -0.14f, 0f), 0.11f, 0.72f, 8, cowlBlack, false);
            }

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        // =====================================================================
        // USSR ARMORED VEHICLES, ARTILLERY & AIRCRAFT
        // =====================================================================

        public static GameObject CreateUssrBt7()
        {
            GameObject root = CreateRoot("ussr_bt7_1937");
            Material green4Bo = GetUssrArmorMat();
            Material trackMat = GetTrackRubberSteelMat();
            Material gunSteel = GetGunmetalMat();

            // BT-7 hull (~5.66m long, narrow 2.29m Christie hull with iconic pointed wedge nose!)
            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "MainChassis", new Vector3(0f, 0.64f, -0.25f), new Vector3(1.52f, 0.66f, 4.55f), green4Bo, true);
            // Pointed Christie wedge prow
            AddBoxPart(hull, "WedgeNoseLeft", new Vector3(-0.32f, 0.64f, 2.18f), new Vector3(0.78f, 0.56f, 1.05f), green4Bo, false, Quaternion.Euler(14f, 24f, 0f));
            AddBoxPart(hull, "WedgeNoseRight", new Vector3(0.32f, 0.64f, 2.18f), new Vector3(0.78f, 0.56f, 1.05f), green4Bo, false, Quaternion.Euler(14f, -24f, 0f));
            AddBoxPart(hull, "DriversCab", new Vector3(0f, 1.08f, 1.25f), new Vector3(1.06f, 0.36f, 0.92f), green4Bo, false);
            AddBoxPart(hull, "EngineDeck", new Vector3(0f, 1.02f, -1.65f), new Vector3(1.46f, 0.38f, 1.85f), green4Bo, false);
            AddBoxPart(hull, "LeftFender", new Vector3(-0.94f, 0.90f, 0f), new Vector3(0.34f, 0.06f, 5.40f), green4Bo, false);
            AddBoxPart(hull, "RightFender", new Vector3(0.94f, 0.90f, 0f), new Vector3(0.34f, 0.06f, 5.40f), green4Bo, false);

            // Large Christie roadwheels (4 big wheels per side)
            BuildTrackedRunningGear(root.transform, 0.92f, 5.30f, 0.32f, 4, 0.44f, trackMat, green4Bo);

            // Model 1937 sloped conical turret + rear bustle
            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(0f, 1.18f, 0.32f));
            AddCylinderPart(turret, "ConicalTurret", new Vector3(0f, 0.32f, 0f), 0.72f, 0.62f, 14, green4Bo, true);
            AddBoxPart(turret, "TurretBustle", new Vector3(0f, 0.32f, -0.62f), new Vector3(0.88f, 0.52f, 0.68f), green4Bo, false);
            Transform hatch = CreatePivot(turret, PivotCommanderHatch, new Vector3(-0.18f, 0.64f, 0.05f));
            AddCylinderPart(hatch, "TwinHatchLeft", new Vector3(0f, 0.04f, 0f), 0.22f, 0.08f, 10, green4Bo, false);

            // 45mm 20-K high-velocity tank gun
            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, new Vector3(0f, 0.32f, 0.68f));
            AddBoxPart(gunPivot, "Mantlet20K", new Vector3(0f, 0f, 0.10f), new Vector3(0.42f, 0.34f, 0.28f), green4Bo, false);
            AddBarrelZ(gunPivot, "Barrel45mm", new Vector3(0f, 0f, 0.96f), 0.048f, 1.68f, gunSteel);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0f, 1.82f));

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        public static GameObject CreateUssrT26()
        {
            GameObject root = CreateRoot("ussr_t26_1933");
            Material green4Bo = GetUssrArmorMat();
            Material trackMat = GetTrackRubberSteelMat();
            Material gunSteel = GetGunmetalMat();

            // T-26 Model 1933 (~4.65m long, 2.44m wide Vickers-derived riveted hull)
            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "RivetedHullBox", new Vector3(0f, 0.60f, 0f), new Vector3(1.74f, 0.62f, 4.45f), green4Bo, true);
            AddBoxPart(hull, "TurretPlinth", new Vector3(0f, 1.04f, 0.22f), new Vector3(1.68f, 0.36f, 1.95f), green4Bo, true);
            AddBoxPart(hull, "DriverHoodRight", new Vector3(0.42f, 1.02f, 1.48f), new Vector3(0.68f, 0.34f, 0.68f), green4Bo, false);
            AddBoxPart(hull, "RearEngineBox", new Vector3(0f, 0.96f, -1.45f), new Vector3(1.62f, 0.32f, 1.40f), green4Bo, false);
            AddBoxPart(hull, "LeftFender", new Vector3(-1.04f, 0.84f, 0f), new Vector3(0.36f, 0.07f, 4.55f), green4Bo, false);
            AddBoxPart(hull, "RightFender", new Vector3(1.04f, 0.84f, 0f), new Vector3(0.36f, 0.07f, 4.55f), green4Bo, false);

            // 8 small bogie roadwheels per side
            BuildTrackedRunningGear(root.transform, 1.02f, 4.42f, 0.30f, 8, 0.22f, trackMat, green4Bo);

            // Cylindrical Model 1933 Turret + rear bustle
            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(-0.08f, 1.22f, 0.22f));
            AddCylinderPart(turret, "CylindricalTurret", new Vector3(0f, 0.34f, 0f), 0.70f, 0.66f, 14, green4Bo, true);
            AddBoxPart(turret, "Bustle", new Vector3(0f, 0.34f, -0.58f), new Vector3(0.84f, 0.58f, 0.62f), green4Bo, false);
            Transform hatch = CreatePivot(turret, PivotCommanderHatch, new Vector3(0f, 0.68f, -0.05f));
            AddBoxPart(hatch, "TopHatch", Vector3.zero, new Vector3(0.52f, 0.06f, 0.44f), green4Bo, false);

            // 45mm 20-K Gun
            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, new Vector3(0f, 0.34f, 0.66f));
            AddBoxPart(gunPivot, "Mantlet", new Vector3(0f, 0f, 0.10f), new Vector3(0.44f, 0.36f, 0.26f), green4Bo, false);
            AddBarrelZ(gunPivot, "Barrel45mm", new Vector3(0f, 0f, 0.94f), 0.048f, 1.65f, gunSteel);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0f, 1.80f));

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        public static GameObject CreateUssrBa10()
        {
            GameObject root = CreateRoot("ussr_ba10_ac");
            Material green4Bo = GetUssrArmorMat();
            Material tireMat = GetTrackRubberSteelMat();
            Material gunSteel = GetGunmetalMat();

            // BA-10 6x4 Armored Car (~4.65m long, sloped armored truck nose + fighting compartment)
            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "ChassisFrame", new Vector3(0f, 0.56f, 0f), new Vector3(1.12f, 0.32f, 4.45f), gunSteel, false);
            AddBoxPart(hull, "ArmoredEngineHood", new Vector3(0f, 0.98f, 1.48f), new Vector3(1.02f, 0.66f, 1.38f), green4Bo, true);
            AddBoxPart(hull, "FightingCompartment", new Vector3(0f, 1.12f, -0.45f), new Vector3(1.62f, 0.88f, 2.52f), green4Bo, true);
            AddBoxPart(hull, "FrontFenderL", new Vector3(-0.82f, 0.78f, 1.52f), new Vector3(0.42f, 0.10f, 1.12f), green4Bo, false);
            AddBoxPart(hull, "FrontFenderR", new Vector3(0.82f, 0.78f, 1.52f), new Vector3(0.42f, 0.10f, 1.12f), green4Bo, false);
            AddBoxPart(hull, "RearFenderL", new Vector3(-0.88f, 0.82f, -1.12f), new Vector3(0.44f, 0.10f, 1.95f), green4Bo, false);
            AddBoxPart(hull, "RearFenderR", new Vector3(0.88f, 0.82f, -1.12f), new Vector3(0.44f, 0.10f, 1.95f), green4Bo, false);

            // 6x4 roadwheels + side-mounted free-spinning spare wheels
            Transform wheels = CreatePivot(root.transform, PivotWheelsRoot, Vector3.zero);
            float[] axleZ = new float[] { 1.52f, -0.68f, -1.56f };
            for (int i = 0; i < axleZ.Length; i++)
            {
                AddWheelX(wheels, "WheelL_" + i, new Vector3(-0.88f, 0.44f, axleZ[i]), 0.44f, 0.24f, tireMat);
                AddWheelX(wheels, "WheelR_" + i, new Vector3(0.88f, 0.44f, axleZ[i]), 0.44f, 0.24f, tireMat);
            }
            // Iconic BA-10 mid-hull spare wheels
            AddWheelX(wheels, "SpareWheelL", new Vector3(-0.88f, 0.68f, 0.42f), 0.40f, 0.20f, tireMat);
            AddWheelX(wheels, "SpareWheelR", new Vector3(0.88f, 0.68f, 0.42f), 0.40f, 0.20f, tireMat);

            // Conical 45mm turret
            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(0f, 1.56f, -0.48f));
            AddCylinderPart(turret, "ConicalTurret", new Vector3(0f, 0.28f, 0f), 0.66f, 0.56f, 14, green4Bo, true);
            Transform hatch = CreatePivot(turret, PivotCommanderHatch, new Vector3(0f, 0.58f, -0.04f));
            AddBoxPart(hatch, "RoofHatch", Vector3.zero, new Vector3(0.46f, 0.05f, 0.42f), green4Bo, false);

            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, new Vector3(0f, 0.28f, 0.62f));
            AddBoxPart(gunPivot, "Mantlet", new Vector3(0f, 0f, 0.08f), new Vector3(0.38f, 0.30f, 0.24f), green4Bo, false);
            AddBarrelZ(gunPivot, "Barrel45mm", new Vector3(0f, 0f, 0.88f), 0.046f, 1.56f, gunSteel);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0f, 1.68f));

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        public static GameObject CreateUssrM1937AtGun()
        {
            return BuildSplitTrailArtillery(
                "ussr_m1937_45mm_at",
                GetUssrArmorMat(),
                0.54f, 1.24f, 0.98f, 1.92f, 0.044f, 2.55f);
        }

        public static GameObject CreateUssrM1936F22FieldGun()
        {
            return BuildSplitTrailArtillery(
                "ussr_m1936_76mm_f22",
                GetUssrArmorMat(),
                0.70f, 1.56f, 1.32f, 2.85f, 0.068f, 3.35f);
        }

        public static GameObject CreateUssrI16Type10()
        {
            GameObject root = CreateRoot("ussr_i16_type10");
            Material ussrGreen = ShaderCompat.CreateLitMaterial("Nomonhan_I16_AII_Green", new Color(0.32f, 0.43f, 0.24f), 0.28f, 0.14f);
            Material cowlDark = GetGunmetalMat();
            Material redStarMat = ShaderCompat.CreateLitMaterial("Nomonhan_RedStar", new Color(0.78f, 0.14f, 0.12f), 0.25f, 0.0f);

            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            // Iconic stubby barrel-shaped Polikarpov I-16 "Ishak" fuselage (~6.0m long, fat 0.72m radius cowling!)
            AddCylinderZ(hull, "StubbyFuselage", new Vector3(0f, 1.42f, -0.35f), 0.68f, 5.45f, 14, ussrGreen, true);
            AddCylinderZ(hull, "BluntM25Cowling", new Vector3(0f, 1.42f, 2.48f), 0.72f, 0.72f, 14, cowlDark, false);

            // Low cantilever wings + Red Stars
            AddBoxPart(hull, "CantileverWing", new Vector3(0f, 1.06f, 0.72f), new Vector3(9.0f, 0.16f, 1.75f), ussrGreen, true);
            AddCylinderPart(hull, "WingInsigniaL", new Vector3(-3.0f, 1.15f, 0.72f), 0.54f, 0.02f, 5, redStarMat, false);
            AddCylinderPart(hull, "WingInsigniaR", new Vector3(3.0f, 1.15f, 0.72f), 0.54f, 0.02f, 5, redStarMat, false);

            // Stubby tailplane & rounded fin
            AddBoxPart(hull, "Tailplane", new Vector3(0f, 1.48f, -2.78f), new Vector3(2.9f, 0.10f, 0.84f), ussrGreen, false);
            AddBoxPart(hull, "FinRudder", new Vector3(0f, 2.02f, -2.82f), new Vector3(0.14f, 1.16f, 0.96f), ussrGreen, false);

            // Open cockpit + windscreen
            Transform hatch = CreatePivot(hull, PivotCommanderHatch, new Vector3(0f, 2.08f, 0.15f));
            AddBoxPart(hatch, "HeadrestFairing", new Vector3(0f, -0.06f, -0.55f), new Vector3(0.46f, 0.32f, 0.85f), ussrGreen, false);

            // Landing gear
            Transform wheels = CreatePivot(root.transform, PivotWheelsRoot, Vector3.zero);
            AddBoxPart(wheels, "StrutL", new Vector3(-1.12f, 0.68f, 1.18f), new Vector3(0.10f, 0.82f, 0.10f), cowlDark, false);
            AddBoxPart(wheels, "StrutR", new Vector3(1.12f, 0.68f, 1.18f), new Vector3(0.10f, 0.82f, 0.10f), cowlDark, false);
            AddWheelX(wheels, "WheelL", new Vector3(-1.12f, 0.34f, 1.18f), 0.34f, 0.18f, cowlDark);
            AddWheelX(wheels, "WheelR", new Vector3(1.12f, 0.34f, 1.18f), 0.34f, 0.18f, cowlDark);

            // Conical spinner + 2-blade prop
            Transform prop = CreatePivot(root.transform, PivotPropeller, new Vector3(0f, 1.42f, 2.92f));
            AddCylinderZ(prop, "Spinner", new Vector3(0f, 0f, 0.16f), 0.24f, 0.34f, 10, redStarMat, false);
            AddBoxPart(prop, "PropBlades", new Vector3(0f, 0f, 0.06f), new Vector3(0.18f, 2.75f, 0.04f), cowlDark, false);

            // 4x ShKAS 7.62mm guns + 2x FAB-50kg bombs
            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(0f, 1.42f, 2.2f));
            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, Vector3.zero);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0f, 0.95f));

            Transform pylons = CreatePivot(root.transform, PivotBombPylons, new Vector3(0f, 0.92f, 0.72f));
            AddCylinderZ(pylons, "BombFAB50_L", new Vector3(-1.85f, -0.18f, 0f), 0.14f, 0.92f, 10, cowlDark, false);
            AddCylinderZ(pylons, "BombFAB50_R", new Vector3(1.85f, -0.18f, 0f), 0.14f, 0.92f, 10, cowlDark, false);

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        // =====================================================================
        // SOLDIERS & HISTORICALLY DISTINCTIVE INFANTRY WEAPONS
        // =====================================================================

        public static GameObject CreateIjaSoldier(string defaultWeaponId = "ija_type38_rifle")
        {
            Material uniformMat = ShaderCompat.CreateLitMaterial("Nomonhan_IJA_KhakiUniform", new Color(0.64f, 0.55f, 0.34f), 0.08f, 0.0f);
            Material helmetMat = ShaderCompat.CreateLitMaterial("Nomonhan_IJA_Type90Helmet", new Color(0.45f, 0.42f, 0.26f), 0.24f, 0.15f);
            Material leatherMat = ShaderCompat.CreateLitMaterial("Nomonhan_IJA_LeatherGear", new Color(0.38f, 0.22f, 0.12f), 0.22f, 0.0f);

            GameObject soldier = BuildBaseSoldierHierarchy("ija_soldier", uniformMat, leatherMat, false, helmetMat);
            if (!string.IsNullOrEmpty(defaultWeaponId))
            {
                Transform mount = soldier.transform.Find(PivotHull + "/" + PivotWeaponMount);
                if (mount != null)
                {
                    GameObject wpn = CreateAssetById(defaultWeaponId, mount);
                    wpn.transform.localPosition = Vector3.zero;
                    wpn.transform.localRotation = Quaternion.identity;
                }
            }
            return soldier;
        }

        public static GameObject CreateUssrSoldier(string defaultWeaponId = "ussr_mosin_m9130")
        {
            Material uniformMat = ShaderCompat.CreateLitMaterial("Nomonhan_USSR_Gymnasterka", new Color(0.46f, 0.47f, 0.29f), 0.08f, 0.0f);
            Material helmetMat = ShaderCompat.CreateLitMaterial("Nomonhan_USSR_SSh36Helmet", new Color(0.28f, 0.35f, 0.20f), 0.26f, 0.18f);
            Material bootMat = ShaderCompat.CreateLitMaterial("Nomonhan_USSR_Jackboots", new Color(0.16f, 0.15f, 0.14f), 0.25f, 0.0f);

            GameObject soldier = BuildBaseSoldierHierarchy("ussr_soldier", uniformMat, bootMat, true, helmetMat);
            if (!string.IsNullOrEmpty(defaultWeaponId))
            {
                Transform mount = soldier.transform.Find(PivotHull + "/" + PivotWeaponMount);
                if (mount != null)
                {
                    GameObject wpn = CreateAssetById(defaultWeaponId, mount);
                    wpn.transform.localPosition = Vector3.zero;
                    wpn.transform.localRotation = Quaternion.identity;
                }
            }
            return soldier;
        }

        public static GameObject CreateIjaType38Rifle()
        {
            GameObject root = CreateRoot("ija_type38_rifle");
            Material wood = GetHardwoodMat();
            Material steel = GetGunmetalMat();

            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            // Long Arisaka Type 38 rifle (1.27m) + sliding dust cover
            AddBoxPart(hull, "ArisakaStock", new Vector3(0f, -0.02f, 0.08f), new Vector3(0.045f, 0.09f, 0.84f), wood, false);
            AddCylinderZ(hull, "DustCoverReceiver", new Vector3(0f, 0.035f, 0.16f), 0.022f, 0.22f, 8, steel, false);
            AddBarrelZ(hull, "Barrel65mm", new Vector3(0f, 0.035f, 0.56f), 0.013f, 0.78f, steel);
            CreatePivot(root.transform, PivotMuzzle, new Vector3(0f, 0.035f, 0.96f));
            return root;
        }

        public static GameObject CreateIjaType96Lmg()
        {
            GameObject root = CreateRoot("ija_type96_lmg");
            Material wood = GetHardwoodMat();
            Material steel = GetGunmetalMat();

            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "Buttstock", new Vector3(0f, -0.03f, -0.22f), new Vector3(0.048f, 0.11f, 0.34f), wood, false);
            AddBoxPart(hull, "Receiver", new Vector3(0f, 0.02f, 0.12f), new Vector3(0.06f, 0.09f, 0.38f), steel, false);
            // Iconic top-mounted curved 30-round box magazine!
            AddBoxPart(hull, "TopCurvedMag", new Vector3(0f, 0.16f, 0.18f), new Vector3(0.032f, 0.22f, 0.085f), steel, false, Quaternion.Euler(14f, 0f, 0f));
            AddBarrelZ(hull, "FinnedBarrel", new Vector3(0f, 0.035f, 0.54f), 0.020f, 0.56f, steel);
            // Folding bipod legs
            AddBoxPart(hull, "BipodL", new Vector3(-0.08f, -0.10f, 0.66f), new Vector3(0.018f, 0.26f, 0.018f), steel, false, Quaternion.Euler(0f, 0f, 22f));
            AddBoxPart(hull, "BipodR", new Vector3(0.08f, -0.10f, 0.66f), new Vector3(0.018f, 0.26f, 0.018f), steel, false, Quaternion.Euler(0f, 0f, -22f));
            CreatePivot(root.transform, PivotMuzzle, new Vector3(0f, 0.035f, 0.84f));
            return root;
        }

        public static GameObject CreateIjaType92Hmg()
        {
            GameObject root = CreateRoot("ija_type92_hmg");
            Material steel = GetGunmetalMat();
            Material brass = ShaderCompat.CreateLitMaterial("Nomonhan_Type92Brass", new Color(0.62f, 0.52f, 0.28f), 0.40f, 0.60f);

            // Low tripod mount
            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "TripodFrontLegL", new Vector3(-0.34f, 0.22f, 0.45f), new Vector3(0.05f, 0.05f, 0.92f), steel, false, Quaternion.Euler(24f, -28f, 0f));
            AddBoxPart(hull, "TripodFrontLegR", new Vector3(0.34f, 0.22f, 0.45f), new Vector3(0.05f, 0.05f, 0.92f), steel, false, Quaternion.Euler(24f, 28f, 0f));
            AddBoxPart(hull, "TripodRearLeg", new Vector3(0f, 0.20f, -0.58f), new Vector3(0.06f, 0.06f, 1.15f), steel, false, Quaternion.Euler(-19f, 0f, 0f));

            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(0f, 0.52f, 0f));
            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, Vector3.zero);
            AddBoxPart(gunPivot, "ReceiverBody", new Vector3(0f, 0.06f, -0.08f), new Vector3(0.14f, 0.15f, 0.46f), brass, true);
            AddBoxPart(gunPivot, "FeedStripTray", new Vector3(-0.18f, 0.08f, 0.02f), new Vector3(0.28f, 0.025f, 0.09f), brass, false);
            AddCylinderZ(gunPivot, "HeavyCoolingFins", new Vector3(0f, 0.07f, 0.46f), 0.052f, 0.68f, 12, steel, false);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0.07f, 0.86f));

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        public static GameObject CreateIjaType89Discharger()
        {
            GameObject root = CreateRoot("ija_type89_discharger");
            Material steel = GetGunmetalMat();

            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "CurvedBaseplate", new Vector3(0f, 0.02f, 0f), new Vector3(0.16f, 0.035f, 0.20f), steel, false);
            Transform gunPivot = CreatePivot(hull, PivotGunBarrel, new Vector3(0f, 0.04f, 0f));
            gunPivot.localRotation = Quaternion.Euler(-45f, 0f, 0f);
            AddBarrelZ(gunPivot, "MortarTube50mm", new Vector3(0f, 0f, 0.30f), 0.036f, 0.60f, steel);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0f, 0.62f));
            return root;
        }

        public static GameObject CreateUssrMosinM9130()
        {
            GameObject root = CreateRoot("ussr_mosin_m9130");
            Material birch = GetHardwoodMat();
            Material steel = GetGunmetalMat();

            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "BirchStock", new Vector3(0f, -0.02f, 0.06f), new Vector3(0.046f, 0.095f, 0.82f), birch, false);
            AddBoxPart(hull, "InternalBoxMag", new Vector3(0f, -0.065f, 0.14f), new Vector3(0.032f, 0.065f, 0.14f), steel, false);
            AddBarrelZ(hull, "Barrel762mm", new Vector3(0f, 0.035f, 0.54f), 0.014f, 0.76f, steel);
            CreatePivot(root.transform, PivotMuzzle, new Vector3(0f, 0.035f, 0.94f));
            return root;
        }

        public static GameObject CreateUssrDp27Lmg()
        {
            GameObject root = CreateRoot("ussr_dp27_lmg");
            Material wood = GetHardwoodMat();
            Material steel = GetGunmetalMat();

            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "Buttstock", new Vector3(0f, -0.03f, -0.24f), new Vector3(0.048f, 0.11f, 0.36f), wood, false);
            AddBoxPart(hull, "Receiver", new Vector3(0f, 0.02f, 0.12f), new Vector3(0.064f, 0.085f, 0.42f), steel, false);
            // Iconic DP-27 flat 47-round circular pan magazine ("Record Player")!
            AddCylinderPart(hull, "PanMagazine47Rd", new Vector3(0f, 0.078f, 0.18f), 0.135f, 0.036f, 16, steel, false);
            AddBarrelZ(hull, "Barrel", new Vector3(0f, 0.03f, 0.58f), 0.020f, 0.60f, steel);
            AddBoxPart(hull, "BipodL", new Vector3(-0.09f, -0.11f, 0.68f), new Vector3(0.018f, 0.27f, 0.018f), steel, false, Quaternion.Euler(0f, 0f, 22f));
            AddBoxPart(hull, "BipodR", new Vector3(0.09f, -0.11f, 0.68f), new Vector3(0.018f, 0.27f, 0.018f), steel, false, Quaternion.Euler(0f, 0f, -22f));
            CreatePivot(root.transform, PivotMuzzle, new Vector3(0f, 0.03f, 0.90f));
            return root;
        }

        public static GameObject CreateUssrMaximM1910()
        {
            GameObject root = CreateRoot("ussr_maxim_m1910");
            Material green4Bo = GetUssrArmorMat();
            Material steel = GetGunmetalMat();

            // Iconic Sokolov wheeled HMG carriage + gun shield
            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "SokolovTrail", new Vector3(0f, 0.18f, -0.45f), new Vector3(0.14f, 0.09f, 0.95f), green4Bo, false, Quaternion.Euler(-12f, 0f, 0f));

            Transform wheels = CreatePivot(root.transform, PivotWheelsRoot, Vector3.zero);
            AddWheelX(wheels, "SokolovWheelL", new Vector3(-0.34f, 0.22f, 0.08f), 0.22f, 0.06f, green4Bo);
            AddWheelX(wheels, "SokolovWheelR", new Vector3(0.34f, 0.22f, 0.08f), 0.22f, 0.06f, green4Bo);

            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(0f, 0.42f, 0.05f));
            AddBoxPart(turret, "GunShield", new Vector3(0f, 0.14f, 0.12f), new Vector3(0.46f, 0.38f, 0.03f), green4Bo, true, Quaternion.Euler(-14f, 0f, 0f));

            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, new Vector3(0f, 0.12f, 0f));
            AddBoxPart(gunPivot, "MaximReceiver", new Vector3(0f, 0f, -0.14f), new Vector3(0.13f, 0.18f, 0.38f), green4Bo, false);
            // Fluted water-cooling jacket
            AddCylinderZ(gunPivot, "WaterCoolingJacket", new Vector3(0f, 0.02f, 0.32f), 0.068f, 0.58f, 12, green4Bo, false);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0.02f, 0.65f));

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        // =====================================================================
        // SHARED HIERARCHY BUILDERS
        // =====================================================================

        private static GameObject BuildSplitTrailArtillery(
            string id,
            Material paintMat,
            float wheelRadius,
            float axleWidth,
            float shieldHeight,
            float barrelLen,
            float barrelRadius,
            float trailLen)
        {
            GameObject root = CreateRoot(id);
            Material steel = GetGunmetalMat();
            Material tireMat = GetTrackRubberSteelMat();

            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            AddBoxPart(hull, "AxleBeam", new Vector3(0f, wheelRadius, 0f), new Vector3(axleWidth, 0.14f, 0.16f), paintMat, true);

            // Split trails splaying rearward with spades
            AddBoxPart(hull, "LeftTrail", new Vector3(-0.48f, wheelRadius * 0.52f, -trailLen * 0.48f), new Vector3(0.13f, 0.13f, trailLen), paintMat, true, Quaternion.Euler(-11f, 18f, 0f));
            AddBoxPart(hull, "RightTrail", new Vector3(0.48f, wheelRadius * 0.52f, -trailLen * 0.48f), new Vector3(0.13f, 0.13f, trailLen), paintMat, true, Quaternion.Euler(-11f, -18f, 0f));

            Transform wheels = CreatePivot(root.transform, PivotWheelsRoot, Vector3.zero);
            AddWheelX(wheels, "ArtilleryWheelL", new Vector3(-axleWidth * 0.56f, wheelRadius, 0f), wheelRadius, 0.16f, tireMat);
            AddWheelX(wheels, "ArtilleryWheelR", new Vector3(axleWidth * 0.56f, wheelRadius, 0f), wheelRadius, 0.16f, tireMat);

            // Traversing carriage + sloped gun shield
            Transform turret = CreatePivot(root.transform, PivotTurret, new Vector3(0f, wheelRadius + 0.12f, 0.05f));
            AddBoxPart(turret, "SlopedGunShield", new Vector3(0f, shieldHeight * 0.42f, 0.24f), new Vector3(axleWidth * 0.92f, shieldHeight, 0.045f), paintMat, true, Quaternion.Euler(-22f, 0f, 0f));

            Transform gunPivot = CreatePivot(turret, PivotGunBarrel, new Vector3(0f, shieldHeight * 0.36f, 0.10f));
            AddCylinderZ(gunPivot, "RecoilCradle", new Vector3(0f, -0.09f, 0.38f), barrelRadius * 1.25f, barrelLen * 0.52f, 10, paintMat, false);
            AddBarrelZ(gunPivot, "MainGunBarrel", new Vector3(0f, 0.02f, barrelLen * 0.42f), barrelRadius, barrelLen, steel);
            CreatePivot(gunPivot, PivotMuzzle, new Vector3(0f, 0.02f, barrelLen * 0.94f));

            EnsureStandardVehiclePivots(root.transform);
            return root;
        }

        private static GameObject BuildBaseSoldierHierarchy(
            string name,
            Material uniformMat,
            Material gearMat,
            bool isUssrSsh36,
            Material helmetMat)
        {
            GameObject root = CreateRoot(name);
            Material skinMat = ShaderCompat.CreateLitMaterial("Nomonhan_SkinTone", new Color(0.84f, 0.68f, 0.54f), 0.12f, 0.0f);

            CapsuleCollider cc = root.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, 0.88f, 0f);
            cc.radius = 0.28f;
            cc.height = 1.76f;

            Transform hull = CreatePivot(root.transform, PivotHull, Vector3.zero);
            // Articulated hip pivots + legs & boots for natural walk/sprint stride animation
            Transform leftHip = CreatePivot(hull, "LeftHipPivot", new Vector3(-0.11f, 0.72f, 0f));
            AddBoxPart(leftHip, "LeftLeg", new Vector3(0f, -0.26f, 0f), new Vector3(0.15f, 0.52f, 0.16f), uniformMat, false);
            AddBoxPart(leftHip, "LeftBoot", new Vector3(0f, -0.60f, 0.03f), new Vector3(0.15f, 0.24f, 0.22f), gearMat, false);

            Transform rightHip = CreatePivot(hull, "RightHipPivot", new Vector3(0.11f, 0.72f, 0f));
            AddBoxPart(rightHip, "RightLeg", new Vector3(0f, -0.26f, 0f), new Vector3(0.15f, 0.52f, 0.16f), uniformMat, false);
            AddBoxPart(rightHip, "RightBoot", new Vector3(0f, -0.60f, 0.03f), new Vector3(0.15f, 0.24f, 0.22f), gearMat, false);

            // Tunic torso & belt/ammo pouches
            AddBoxPart(hull, "Torso", new Vector3(0f, 1.06f, 0f), new Vector3(0.40f, 0.62f, 0.24f), uniformMat, false);
            AddBoxPart(hull, "WebBelt", new Vector3(0f, 0.82f, 0f), new Vector3(0.42f, 0.07f, 0.26f), gearMat, false);
            AddBoxPart(hull, "FieldPack", new Vector3(0f, 1.12f, -0.17f), new Vector3(0.28f, 0.32f, 0.12f), gearMat, false);

            // Arms posed forward to hold rifle/LMG
            AddBoxPart(hull, "LeftArm", new Vector3(-0.24f, 1.12f, 0.18f), new Vector3(0.12f, 0.12f, 0.46f), uniformMat, false, Quaternion.Euler(12f, 14f, 0f));
            AddBoxPart(hull, "RightArm", new Vector3(0.22f, 1.12f, 0.14f), new Vector3(0.12f, 0.12f, 0.42f), uniformMat, false, Quaternion.Euler(10f, -8f, 0f));

            // Head + Historically distinct 1939 Helmet!
            AddCylinderPart(hull, "Head", new Vector3(0f, 1.50f, 0f), 0.115f, 0.22f, 10, skinMat, false);
            if (isUssrSsh36)
            {
                // RKKA SSh-36 Khalkhin Gol helmet: dome + wide flared side/rear skirt + top ventilation comb!
                AddCylinderPart(hull, "SSh36Dome", new Vector3(0f, 1.60f, 0f), 0.145f, 0.14f, 12, helmetMat, false);
                AddCylinderPart(hull, "SSh36FlaredRim", new Vector3(0f, 1.54f, -0.01f), 0.185f, 0.045f, 12, helmetMat, false);
                AddBoxPart(hull, "SSh36TopComb", new Vector3(0f, 1.68f, 0f), new Vector3(0.035f, 0.04f, 0.16f), helmetMat, false);
            }
            else
            {
                // IJA Type 90 ("Tetsukabuto") dome helmet + front army star badge
                AddCylinderPart(hull, "Type90HelmetDome", new Vector3(0f, 1.59f, 0f), 0.15f, 0.15f, 12, helmetMat, false);
                AddCylinderPart(hull, "Type90Rim", new Vector3(0f, 1.53f, 0f), 0.168f, 0.03f, 12, helmetMat, false);
            }

            CreatePivot(hull, PivotWeaponMount, new Vector3(0.08f, 1.12f, 0.26f));
            return root;
        }

        private static void BuildTrackedRunningGear(
            Transform vehicleRoot,
            float sideOffsetX,
            float trackLength,
            float trackWidth,
            int roadwheelCount,
            float wheelRadius,
            Material trackMat,
            Material wheelHubMat)
        {
            Transform leftTrack = CreatePivot(vehicleRoot, PivotLeftTrack, new Vector3(-sideOffsetX, 0f, 0f));
            Transform rightTrack = CreatePivot(vehicleRoot, PivotRightTrack, new Vector3(sideOffsetX, 0f, 0f));
            Transform wheelsRoot = CreatePivot(vehicleRoot, PivotWheelsRoot, Vector3.zero);

            // Track belt loop (bottom run + top return run + front/rear sprockets)
            AddBoxPart(leftTrack, "BottomRunL", new Vector3(0f, 0.05f, 0f), new Vector3(trackWidth, 0.08f, trackLength * 0.84f), trackMat, false);
            AddBoxPart(leftTrack, "TopRunL", new Vector3(0f, wheelRadius * 2.15f, 0f), new Vector3(trackWidth, 0.07f, trackLength * 0.92f), trackMat, false);

            AddBoxPart(rightTrack, "BottomRunR", new Vector3(0f, 0.05f, 0f), new Vector3(trackWidth, 0.08f, trackLength * 0.84f), trackMat, false);
            AddBoxPart(rightTrack, "TopRunR", new Vector3(0f, wheelRadius * 2.15f, 0f), new Vector3(trackWidth, 0.07f, trackLength * 0.92f), trackMat, false);

            float span = trackLength * 0.76f;
            for (int i = 0; i < roadwheelCount; i++)
            {
                float t = (roadwheelCount > 1) ? (float)i / (roadwheelCount - 1) : 0.5f;
                float z = Mathf.Lerp(-span * 0.5f, span * 0.5f, t);
                AddWheelX(wheelsRoot, "RoadwheelL_" + i, new Vector3(-sideOffsetX, wheelRadius + 0.06f, z), wheelRadius, trackWidth * 0.78f, wheelHubMat);
                AddWheelX(wheelsRoot, "RoadwheelR_" + i, new Vector3(sideOffsetX, wheelRadius + 0.06f, z), wheelRadius, trackWidth * 0.78f, wheelHubMat);
            }

            // Drive sprocket & idler
            float endZ = trackLength * 0.45f;
            AddWheelX(wheelsRoot, "SprocketL", new Vector3(-sideOffsetX, wheelRadius * 1.35f, endZ), wheelRadius * 0.85f, trackWidth * 0.85f, trackMat);
            AddWheelX(wheelsRoot, "SprocketR", new Vector3(sideOffsetX, wheelRadius * 1.35f, endZ), wheelRadius * 0.85f, trackWidth * 0.85f, trackMat);
            AddWheelX(wheelsRoot, "IdlerL", new Vector3(-sideOffsetX, wheelRadius * 1.35f, -endZ), wheelRadius * 0.82f, trackWidth * 0.85f, trackMat);
            AddWheelX(wheelsRoot, "IdlerR", new Vector3(sideOffsetX, wheelRadius * 1.35f, -endZ), wheelRadius * 0.82f, trackWidth * 0.85f, trackMat);
        }

        private static void EnsureStandardVehiclePivots(Transform root)
        {
            // Guarantees every standard pivot name exists somewhere in the hierarchy so Gameplay scripts never NRE on Find()
            string[] allNames = new string[]
            {
                PivotHull, PivotTurret, PivotGunBarrel, PivotMuzzle,
                PivotLeftTrack, PivotRightTrack, PivotWheelsRoot,
                PivotPropeller, PivotBombPylons, PivotCommanderHatch
            };

            for (int i = 0; i < allNames.Length; i++)
            {
                if (FindDeepChild(root, allNames[i]) == null)
                {
                    CreatePivot(root, allNames[i], Vector3.zero);
                }
            }
        }

        public static Transform FindDeepChild(Transform parent, string targetName)
        {
            if (parent == null) return null;
            if (parent.name == targetName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeepChild(parent.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        // =====================================================================
        // PRIMITIVE PROCEDURAL MESH & MATERIAL HELPERS
        // =====================================================================

        private static GameObject CreateRoot(string name)
        {
            return new GameObject(name);
        }

        private static Transform CreatePivot(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static GameObject AddBoxPart(
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 size,
            Material mat,
            bool addBoxCollider,
            Quaternion localRot = default(Quaternion))
        {
            if (localRot.x == 0f && localRot.y == 0f && localRot.z == 0f && localRot.w == 0f)
            {
                localRot = Quaternion.identity;
            }

            GameObject go = SpawnSharedMesh(parent, name, GetUnitCubeMesh(), mat, localPos, localRot, size);
            if (addBoxCollider)
            {
                go.AddComponent<BoxCollider>();
            }
            return go;
        }

        private static GameObject AddCylinderPart(
            Transform parent,
            string name,
            Vector3 localPos,
            float radius,
            float height,
            int sides,
            Material mat,
            bool addBoxCollider)
        {
            GameObject go = SpawnSharedMesh(
                parent, name, GetUnitCylinderMesh(sides), mat, localPos, Quaternion.identity,
                new Vector3(radius * 2f, height, radius * 2f));
            if (addBoxCollider)
            {
                go.AddComponent<BoxCollider>();
            }
            return go;
        }

        private static GameObject AddCylinderZ(
            Transform parent,
            string name,
            Vector3 localPos,
            float radius,
            float lengthZ,
            int sides,
            Material mat,
            bool addBoxCollider)
        {
            GameObject go = SpawnSharedMesh(
                parent, name, GetUnitCylinderMesh(sides), mat, localPos, Quaternion.Euler(90f, 0f, 0f),
                new Vector3(radius * 2f, lengthZ, radius * 2f));
            if (addBoxCollider)
            {
                go.AddComponent<BoxCollider>();
            }
            return go;
        }

        private static GameObject AddBarrelZ(
            Transform parent,
            string name,
            Vector3 localPos,
            float radius,
            float lengthZ,
            Material mat)
        {
            return AddCylinderZ(parent, name, localPos, radius, lengthZ, 10, mat, false);
        }

        private static GameObject AddWheelX(
            Transform parent,
            string name,
            Vector3 localPos,
            float radius,
            float widthX,
            Material mat)
        {
            return SpawnSharedMesh(
                parent, name, GetUnitCylinderMesh(12), mat, localPos, Quaternion.Euler(0f, 0f, 90f),
                new Vector3(radius * 2f, widthX, radius * 2f));
        }

        private static GameObject SpawnSharedMesh(
            Transform parent,
            string name,
            Mesh mesh,
            Material mat,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private static Material GetIjaArmorMat()
        {
            Material m;
            if (MaterialCache.TryGetValue("ija_armor", out m) && m != null) return m;
            Texture2D tex = NomonhanTerrainGenerator.LoadGeneratedTexture("camo_ija_1939");
            m = ShaderCompat.CreateLitMaterial("Nomonhan_IJA_1939_Armor", new Color(0.88f, 0.85f, 0.76f), 0.24f, 0.22f, tex, new Vector2(2f, 2f));
            MaterialCache["ija_armor"] = m;
            return m;
        }

        private static Material GetUssrArmorMat()
        {
            Material m;
            if (MaterialCache.TryGetValue("ussr_armor", out m) && m != null) return m;
            Texture2D tex = NomonhanTerrainGenerator.LoadGeneratedTexture("camo_ussr_4bo");
            m = ShaderCompat.CreateLitMaterial("Nomonhan_USSR_4BO_Armor", new Color(0.86f, 0.90f, 0.82f), 0.26f, 0.25f, tex, new Vector2(2f, 2f));
            MaterialCache["ussr_armor"] = m;
            return m;
        }

        private static Material GetGunmetalMat()
        {
            Material m;
            if (MaterialCache.TryGetValue("gunmetal", out m) && m != null) return m;
            m = ShaderCompat.CreateLitMaterial("Nomonhan_Gunmetal", new Color(0.18f, 0.19f, 0.20f), 0.45f, 0.72f);
            MaterialCache["gunmetal"] = m;
            return m;
        }

        private static Material GetTrackRubberSteelMat()
        {
            Material m;
            if (MaterialCache.TryGetValue("track_dark", out m) && m != null) return m;
            m = ShaderCompat.CreateLitMaterial("Nomonhan_TrackDark", new Color(0.16f, 0.15f, 0.14f), 0.18f, 0.35f);
            MaterialCache["track_dark"] = m;
            return m;
        }

        private static Material GetHardwoodMat()
        {
            Material m;
            if (MaterialCache.TryGetValue("hardwood", out m) && m != null) return m;
            m = ShaderCompat.CreateLitMaterial("Nomonhan_RifleStockWood", new Color(0.44f, 0.26f, 0.13f), 0.28f, 0.0f);
            MaterialCache["hardwood"] = m;
            return m;
        }

        private static Mesh GetUnitCubeMesh()
        {
            Mesh m;
            if (MeshCache.TryGetValue("unit_cube", out m) && m != null) return m;
            NomonhanBattlefieldDecorator.MeshBuilder mb = new NomonhanBattlefieldDecorator.MeshBuilder();
            mb.AddBox(Vector3.zero, Vector3.one, Quaternion.identity);
            m = mb.ToMesh("Nomonhan_UnitCube");
            MeshCache["unit_cube"] = m;
            return m;
        }

        private static Mesh GetUnitCylinderMesh(int sides)
        {
            int n = Mathf.Clamp(sides, 5, 24);
            string key = "unit_cyl_" + n;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached) && cached != null) return cached;

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            // Side quads (radius 0.5, height [-0.5..+0.5])
            for (int i = 0; i < n; i++)
            {
                float a0 = (i * 2f * Mathf.PI) / n;
                float a1 = ((i + 1) * 2f * Mathf.PI) / n;
                Vector3 p0B = new Vector3(Mathf.Cos(a0) * 0.5f, -0.5f, Mathf.Sin(a0) * 0.5f);
                Vector3 p0T = new Vector3(Mathf.Cos(a0) * 0.5f, 0.5f, Mathf.Sin(a0) * 0.5f);
                Vector3 p1T = new Vector3(Mathf.Cos(a1) * 0.5f, 0.5f, Mathf.Sin(a1) * 0.5f);
                Vector3 p1B = new Vector3(Mathf.Cos(a1) * 0.5f, -0.5f, Mathf.Sin(a1) * 0.5f);

                int b = verts.Count;
                verts.Add(p0B); verts.Add(p0T); verts.Add(p1T); verts.Add(p1B);
                uvs.Add(new Vector2((float)i / n, 0f));
                uvs.Add(new Vector2((float)i / n, 1f));
                uvs.Add(new Vector2((float)(i + 1) / n, 1f));
                uvs.Add(new Vector2((float)(i + 1) / n, 0f));
                tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 0); tris.Add(b + 3); tris.Add(b + 2);
            }

            // Top & Bottom caps
            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, 0.5f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= n; i++)
            {
                float a = (i * 2f * Mathf.PI) / n;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0.5f, Mathf.Sin(a) * 0.5f));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                if (i < n)
                {
                    tris.Add(topCenter);
                    tris.Add(topCenter + 1 + i + 1);
                    tris.Add(topCenter + 1 + i);
                }
            }

            int botCenter = verts.Count;
            verts.Add(new Vector3(0f, -0.5f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= n; i++)
            {
                float a = (i * 2f * Mathf.PI) / n;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                if (i < n)
                {
                    tris.Add(botCenter);
                    tris.Add(botCenter + 1 + i);
                    tris.Add(botCenter + 1 + i + 1);
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "Nomonhan_UnitCylinder_" + n;
            mesh.vertices = verts.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        private static GameObject CreateTroopTruck(string name, Color paint)
        {
            GameObject root = CreateRoot(name);
            Material bodyMat = ShaderCompat.CreateLitMaterial("TruckBody_" + name, paint, 0.14f, 0.1f);
            Material darkMat = ShaderCompat.CreateLitMaterial("TruckDark_" + name, new Color(0.14f, 0.14f, 0.14f), 0.25f, 0.2f);
            Material woodMat = ShaderCompat.CreateLitMaterial("TruckBed_" + name, new Color(0.38f, 0.29f, 0.18f), 0.12f, 0.0f);

            // Chassis & cargo bed
            AddBoxPart(root.transform, "Chassis", new Vector3(0f, 0.45f, 0f), new Vector3(1.9f, 0.35f, 5.4f), darkMat, true);
            AddBoxPart(root.transform, "Cab", new Vector3(0f, 1.25f, 1.45f), new Vector3(1.85f, 1.35f, 1.55f), bodyMat, true);
            AddBoxPart(root.transform, "Hood", new Vector3(0f, 0.98f, 2.35f), new Vector3(1.45f, 0.85f, 1.15f), bodyMat, false);
            AddBoxPart(root.transform, "CargoFloor", new Vector3(0f, 0.72f, -1.05f), new Vector3(2.05f, 0.22f, 3.2f), woodMat, true);
            AddBoxPart(root.transform, "CargoLeftWall", new Vector3(-0.98f, 1.15f, -1.05f), new Vector3(0.12f, 0.75f, 3.2f), woodMat, false);
            AddBoxPart(root.transform, "CargoRightWall", new Vector3(0.98f, 1.15f, -1.05f), new Vector3(0.12f, 0.75f, 3.2f), woodMat, false);

            // 6 wheels
            float[] wheelZ = { 2.0f, -0.7f, -1.8f };
            for (int i = 0; i < wheelZ.Length; i++)
            {
                AddBoxPart(root.transform, "WheelL_" + i, new Vector3(-0.98f, 0.38f, wheelZ[i]), new Vector3(0.28f, 0.76f, 0.76f), darkMat, false);
                AddBoxPart(root.transform, "WheelR_" + i, new Vector3(0.98f, 0.38f, wheelZ[i]), new Vector3(0.28f, 0.76f, 0.76f), darkMat, false);
            }
            return root;
        }
    }
}
