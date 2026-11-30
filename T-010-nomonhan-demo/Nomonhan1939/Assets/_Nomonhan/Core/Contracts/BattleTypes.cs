using System;
using System.Globalization;

namespace Nomonhan.Core
{
    public enum FactionId
    {
        Neutral = 0,
        IJA = 1,
        USSR = 2
    }

    public enum UnitCategory
    {
        InfantrySquad = 0,
        Tank = 1,
        ArmoredCar = 2,
        FieldArtillery = 3,
        Aircraft = 4
    }

    public enum SquadOrderType
    {
        FollowLeader = 0,
        AttackTarget = 1,
        HoldPosition = 2
    }

    public enum BattleMapType
    {
        KhalkhinGolSteppe = 0,
        HailarUrban = 1
    }

    public enum SquadMemberRole
    {
        SquadLeader = 0,
        MachineGunner = 1,
        Sniper = 2,
        AntiTank = 3,
        Mortarman = 4,
        Rifleman = 5,
        Engineer = 6
    }

    public enum CrewSeatRole
    {
        Driver = 0,
        Gunner = 1,
        Commander = 2,
        Pilot = 3
    }

    public enum AmmoShellType
    {
        Bullet = 0,
        AP = 1,
        HE = 2,
        MortarHE = 3,
        AerialBomb = 4
    }

    public enum ArmorFace
    {
        Front = 0,
        Side = 1,
        Rear = 2,
        Top = 3,
        TurretFront = 4,
        TurretSide = 5,
        GunShield = 6
    }

    public enum VehicleModule
    {
        None = 0,
        Hull = 1,
        TurretRing = 2,
        Engine = 3,
        LeftTrackOrWheel = 4,
        RightTrackOrWheel = 5,
        AmmoRack = 6,
        CrewCompartment = 7
    }

    public enum SquadAiState
    {
        Idle = 0,
        Following = 1,
        Advancing = 2,
        HoldingCover = 3,
        Engaging = 4,
        PinnedDown = 5
    }

    public enum BattleOutcome
    {
        Ongoing = 0,
        IJAVictory = 1,
        USSRVictory = 2,
        Draw = 3
    }

    public struct Vec3 : IEquatable<Vec3>
    {
        public float X;
        public float Y;
        public float Z;

        public static readonly Vec3 Zero = new Vec3(0f, 0f, 0f);
        public static readonly Vec3 One = new Vec3(1f, 1f, 1f);
        public static readonly Vec3 Up = new Vec3(0f, 1f, 0f);
        public static readonly Vec3 Down = new Vec3(0f, -1f, 0f);
        public static readonly Vec3 Forward = new Vec3(0f, 0f, 1f);
        public static readonly Vec3 Right = new Vec3(1f, 0f, 0f);

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float SqrMagnitude
        {
            get { return X * X + Y * Y + Z * Z; }
        }

        public float Magnitude
        {
            get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); }
        }

        public Vec3 Normalized
        {
            get
            {
                float mag = Magnitude;
                if (mag > 1e-6f)
                {
                    float inv = 1f / mag;
                    return new Vec3(X * inv, Y * inv, Z * inv);
                }
                return Zero;
            }
        }

        public static Vec3 operator +(Vec3 a, Vec3 b)
        {
            return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static Vec3 operator -(Vec3 a, Vec3 b)
        {
            return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public static Vec3 operator -(Vec3 a)
        {
            return new Vec3(-a.X, -a.Y, -a.Z);
        }

        public static Vec3 operator *(Vec3 a, float scalar)
        {
            return new Vec3(a.X * scalar, a.Y * scalar, a.Z * scalar);
        }

        public static Vec3 operator *(float scalar, Vec3 a)
        {
            return new Vec3(a.X * scalar, a.Y * scalar, a.Z * scalar);
        }

        public static Vec3 operator /(Vec3 a, float scalar)
        {
            if (Math.Abs(scalar) <= 1e-8f)
            {
                return Zero;
            }
            float inv = 1f / scalar;
            return new Vec3(a.X * inv, a.Y * inv, a.Z * inv);
        }

        public static bool operator ==(Vec3 a, Vec3 b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(Vec3 a, Vec3 b)
        {
            return !a.Equals(b);
        }

        public static float Distance(Vec3 a, Vec3 b)
        {
            return (a - b).Magnitude;
        }

        public static float SqrDistance(Vec3 a, Vec3 b)
        {
            return (a - b).SqrMagnitude;
        }

        public static float Dot(Vec3 a, Vec3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        public static Vec3 Lerp(Vec3 a, Vec3 b, float t)
        {
            float clamped = t < 0f ? 0f : (t > 1f ? 1f : t);
            return new Vec3(
                a.X + (b.X - a.X) * clamped,
                a.Y + (b.Y - a.Y) * clamped,
                a.Z + (b.Z - a.Z) * clamped);
        }

        public bool Equals(Vec3 other)
        {
            const float eps = 1e-5f;
            return Math.Abs(X - other.X) <= eps
                && Math.Abs(Y - other.Y) <= eps
                && Math.Abs(Z - other.Z) <= eps;
        }

        public override bool Equals(object obj)
        {
            return obj is Vec3 && Equals((Vec3)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + X.GetHashCode();
                hash = hash * 31 + Y.GetHashCode();
                hash = hash * 31 + Z.GetHashCode();
                return hash;
            }
        }

        public override string ToString()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "({0:F3}, {1:F3}, {2:F3})",
                X, Y, Z);
        }
    }
}
