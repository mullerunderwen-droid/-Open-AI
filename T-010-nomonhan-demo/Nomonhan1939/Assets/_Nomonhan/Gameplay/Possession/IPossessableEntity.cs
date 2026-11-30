using Nomonhan.Core;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public enum SoldierStance
    {
        Standing = 0,
        Crouching = 1,
        Prone = 2
    }

    public interface IPossessableEntity
    {
        int RuntimeUnitId { get; }
        FactionId Faction { get; }
        UnitCategory Category { get; }
        string DefinitionId { get; }
        string DisplayName { get; }
        float Health { get; }
        float MaxHealth { get; }
        float SuppressionLevel { get; }
        bool IsAlive { get; }
        bool IsPlayerControlled { get; }
        int? SquadId { get; }
        Transform EntityTransform { get; }

        // Extended combat & vehicle telemetry for decoupled HUD / Camera rigs
        CrewSeatRole ActiveSeat { get; }
        SquadOrderType ActiveSquadOrder { get; }
        int SquadAliveCount { get; }
        string ActiveWeaponOrShellName { get; }
        AmmoShellType ActiveShellType { get; }
        int CurrentAmmo { get; }
        int MaxAmmo { get; }
        int BombsRemaining { get; }
        bool IsReloading { get; }
        float ReloadProgress01 { get; }
        float SpeedKmh { get; }
        float AltitudeMeters { get; }
        float TurretYawDeg { get; }
        float GunPitchDeg { get; }
        float IndirectRangeOrElevation { get; }
        bool IsIndirectFireMode { get; }
        bool IsEngineDamaged { get; }
        bool IsMobilityDamaged { get; }
        bool IsTurretDamaged { get; }

        void OnPossessedByPlayer(Camera cam);
        void OnReleasedToAI();
        void ApplyDirectDamage(float amount, Vector3 worldHitPoint, FactionId attackerFaction);
        void ApplySuppression(float delta);
    }

    internal static class GameplayHierarchyUtil
    {
        public static Transform FindChildRecursive(Transform root, string exactName)
        {
            if (root == null || string.IsNullOrEmpty(exactName))
            {
                return null;
            }

            if (root.name == exactName)
            {
                return root;
            }

            int count = root.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform child = root.GetChild(i);
                Transform found = FindChildRecursive(child, exactName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        public static T FindComponentInAncestors<T>(Transform start) where T : Component
        {
            Transform current = start;
            while (current != null)
            {
                T comp = current.GetComponent<T>();
                if (comp != null)
                {
                    return comp;
                }
                current = current.parent;
            }
            return null;
        }

        public static Vec3 ToCoreVec3(Vector3 v)
        {
            return new Vec3(v.x, v.y, v.z);
        }

        public static Vector3 ToUnityVector3(Vec3 v)
        {
            return new Vector3(v.X, v.Y, v.Z);
        }

        public static FactionId ParseFaction(string factionText)
        {
            if (string.Equals(factionText, "IJA", System.StringComparison.OrdinalIgnoreCase))
            {
                return FactionId.IJA;
            }
            if (string.Equals(factionText, "USSR", System.StringComparison.OrdinalIgnoreCase))
            {
                return FactionId.USSR;
            }
            return FactionId.Neutral;
        }

        public static AmmoShellType ParseShellType(string shellTypeText)
        {
            if (string.Equals(shellTypeText, "AP", System.StringComparison.OrdinalIgnoreCase))
            {
                return AmmoShellType.AP;
            }
            if (string.Equals(shellTypeText, "HE", System.StringComparison.OrdinalIgnoreCase))
            {
                return AmmoShellType.HE;
            }
            if (string.Equals(shellTypeText, "MortarHE", System.StringComparison.OrdinalIgnoreCase))
            {
                return AmmoShellType.MortarHE;
            }
            if (string.Equals(shellTypeText, "AerialBomb", System.StringComparison.OrdinalIgnoreCase))
            {
                return AmmoShellType.AerialBomb;
            }
            return AmmoShellType.Bullet;
        }

        public static Material CreateColoredMaterial(Color color)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            if (shader == null)
            {
                return null;
            }

            Material mat = new Material(shader);
            mat.color = color;
            return mat;
        }
    }
}
