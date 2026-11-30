using System;
using System.Collections.Generic;

namespace Nomonhan.Core
{
    /// <summary>
    /// Pure-C# 2D grid A* tactical navigation grid for 1200m x 1200m battlefields.
    /// Models terrain slopes, deep water vs fords, trench entrances, buildings/cover obstacles,
    /// dynamic blockage penalties, and per-unit lane bias to prevent clumping.
    /// </summary>
    public sealed class TacticalNavGrid
    {
        public const byte FlagWalkable = 0;
        public const byte FlagBlocked = 1;
        public const byte FlagDeepWater = 2;

        public readonly float WorldWidth;
        public readonly float WorldLength;
        public readonly float CellSize;
        public readonly int GridWidth;
        public readonly int GridLength;

        private readonly byte[] _flags;
        private readonly float[] _baseCosts;
        private readonly float[] _dynamicPenalties;

        // Reusable A* scratch buffers (single-threaded Unity main loop)
        private readonly float[] _gScore;
        private readonly int[] _cameFrom;
        private readonly int[] _closedStamp;
        private readonly int[] _openStamp;
        private readonly int[] _heapNodes;
        private readonly float[] _heapF;
        private int _searchStamp = 1;

        private static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] Dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        private static readonly float[] StepCost = { 1f, 1f, 1f, 1f, 1.4142135f, 1.4142135f, 1.4142135f, 1.4142135f };

        public TacticalNavGrid(float worldWidth = 1200f, float worldLength = 1200f, float cellSize = 5f)
        {
            WorldWidth = Math.Max(50f, worldWidth);
            WorldLength = Math.Max(50f, worldLength);
            CellSize = Math.Max(1f, cellSize);
            GridWidth = Math.Max(4, (int)Math.Ceiling(WorldWidth / CellSize));
            GridLength = Math.Max(4, (int)Math.Ceiling(WorldLength / CellSize));

            int total = GridWidth * GridLength;
            _flags = new byte[total];
            _baseCosts = new float[total];
            _dynamicPenalties = new float[total];
            _gScore = new float[total];
            _cameFrom = new int[total];
            _closedStamp = new int[total];
            _openStamp = new int[total];
            _heapNodes = new int[total + 4];
            _heapF = new float[total + 4];

            for (int i = 0; i < total; i++)
            {
                _baseCosts[i] = 1f;
            }
        }

        public void BuildFromSampler(Func<float, float, (byte flag, float cost)> sampler)
        {
            if (sampler == null) return;
            for (int gz = 0; gz < GridLength; gz++)
            {
                float wz = (gz + 0.5f) * CellSize;
                for (int gx = 0; gx < GridWidth; gx++)
                {
                    float wx = (gx + 0.5f) * CellSize;
                    var res = sampler(wx, wz);
                    int idx = gz * GridWidth + gx;
                    _flags[idx] = res.flag;
                    _baseCosts[idx] = Math.Max(0.5f, res.cost);
                    _dynamicPenalties[idx] = 0f;
                }
            }
        }

        public void MarkObstacleRect(float minX, float minZ, float maxX, float maxZ, bool blocked = true)
        {
            int x0 = ClampX((int)Math.Floor(minX / CellSize));
            int x1 = ClampX((int)Math.Floor(maxX / CellSize));
            int z0 = ClampZ((int)Math.Floor(minZ / CellSize));
            int z1 = ClampZ((int)Math.Floor(maxZ / CellSize));

            byte flag = blocked ? FlagBlocked : FlagWalkable;
            for (int gz = z0; gz <= z1; gz++)
            {
                for (int gx = x0; gx <= x1; gx++)
                {
                    int idx = gz * GridWidth + gx;
                    if (!blocked && _flags[idx] == FlagDeepWater) continue;
                    _flags[idx] = flag;
                }
            }
        }

        public void SetCostCircle(float cx, float cz, float radius, float cost)
        {
            int minGx = ClampX((int)Math.Floor((cx - radius) / CellSize));
            int maxGx = ClampX((int)Math.Floor((cx + radius) / CellSize));
            int minGz = ClampZ((int)Math.Floor((cz - radius) / CellSize));
            int maxGz = ClampZ((int)Math.Floor((cz + radius) / CellSize));
            float rSq = radius * radius;
            float clampedCost = Math.Max(0.5f, cost);

            for (int gz = minGz; gz <= maxGz; gz++)
            {
                float wz = (gz + 0.5f) * CellSize;
                float dz = wz - cz;
                for (int gx = minGx; gx <= maxGx; gx++)
                {
                    float wx = (gx + 0.5f) * CellSize;
                    float dx = wx - cx;
                    if (dx * dx + dz * dz <= rSq)
                    {
                        int idx = gz * GridWidth + gx;
                        if (_flags[idx] == FlagWalkable)
                        {
                            _baseCosts[idx] = clampedCost;
                        }
                    }
                }
            }
        }

        public void ClearWalkableCircle(float cx, float cz, float radius)
        {
            int minGx = ClampX((int)Math.Floor((cx - radius) / CellSize));
            int maxGx = ClampX((int)Math.Floor((cx + radius) / CellSize));
            int minGz = ClampZ((int)Math.Floor((cz - radius) / CellSize));
            int maxGz = ClampZ((int)Math.Floor((cz + radius) / CellSize));
            float rSq = radius * radius;

            for (int gz = minGz; gz <= maxGz; gz++)
            {
                float wz = (gz + 0.5f) * CellSize;
                float dz = wz - cz;
                for (int gx = minGx; gx <= maxGx; gx++)
                {
                    float wx = (gx + 0.5f) * CellSize;
                    float dx = wx - cx;
                    if (dx * dx + dz * dz <= rSq)
                    {
                        int idx = gz * GridWidth + gx;
                        _flags[idx] = FlagWalkable;
                        if (_baseCosts[idx] > 2.0f) _baseCosts[idx] = 1.0f;
                    }
                }
            }
        }

        public void AddDynamicBlockPenalty(float wx, float wz, float penalty = 6f)
        {
            int gx = WorldToGridX(wx);
            int gz = WorldToGridZ(wz);
            int idx = gz * GridWidth + gx;
            _dynamicPenalties[idx] = Math.Min(25f, _dynamicPenalties[idx] + penalty);
        }

        public void DecayDynamicPenalties(float dt)
        {
            if (dt <= 0f) return;
            float decay = dt * 1.2f;
            for (int i = 0; i < _dynamicPenalties.Length; i++)
            {
                if (_dynamicPenalties[i] > 0f)
                {
                    _dynamicPenalties[i] = Math.Max(0f, _dynamicPenalties[i] - decay);
                }
            }
        }

        public bool IsWalkableWorld(float wx, float wz)
        {
            int gx = WorldToGridX(wx);
            int gz = WorldToGridZ(wz);
            return _flags[gz * GridWidth + gx] == FlagWalkable;
        }

        public bool FindNearestWalkable(float wx, float wz, out float outX, out float outZ, int maxRadiusCells = 10)
        {
            int cx = WorldToGridX(wx);
            int cz = WorldToGridZ(wz);
            if (_flags[cz * GridWidth + cx] == FlagWalkable)
            {
                outX = (cx + 0.5f) * CellSize;
                outZ = (cz + 0.5f) * CellSize;
                return true;
            }

            for (int r = 1; r <= maxRadiusCells; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dz) != r) continue;
                        int nx = cx + dx;
                        int nz = cz + dz;
                        if (nx < 0 || nx >= GridWidth || nz < 0 || nz >= GridLength) continue;
                        if (_flags[nz * GridWidth + nx] == FlagWalkable)
                        {
                            outX = (nx + 0.5f) * CellSize;
                            outZ = (nz + 0.5f) * CellSize;
                            return true;
                        }
                    }
                }
            }

            outX = wx;
            outZ = wz;
            return false;
        }

        public bool FindPath(Vec3 start, Vec3 goal, List<Vec3> outWaypoints, int laneBias = 0, int maxExpansions = 6000)
        {
            if (outWaypoints == null) return false;
            outWaypoints.Clear();

            float sxW, szW, gxW, gzW;
            if (!FindNearestWalkable(start.X, start.Z, out sxW, out szW, 8) ||
                !FindNearestWalkable(goal.X, goal.Z, out gxW, out gzW, 12))
            {
                outWaypoints.Add(goal);
                return false;
            }

            int sx = WorldToGridX(sxW);
            int sz = WorldToGridZ(szW);
            int gx = WorldToGridX(gxW);
            int gz = WorldToGridZ(gzW);

            int startIdx = sz * GridWidth + sx;
            int goalIdx = gz * GridWidth + gx;

            if (startIdx == goalIdx)
            {
                outWaypoints.Add(new Vec3(gxW, goal.Y, gzW));
                return true;
            }

            // Perpendicular unit vector for optional lane bias (-1, 0, +1)
            float laneNx = 0f, laneNz = 0f;
            if (laneBias != 0)
            {
                float fdx = gx - sx;
                float fdz = gz - sz;
                float flen = (float)Math.Sqrt(fdx * fdx + fdz * fdz);
                if (flen > 2f)
                {
                    laneNx = -fdz / flen;
                    laneNz = fdx / flen;
                }
            }

            _searchStamp++;
            if (_searchStamp >= int.MaxValue - 2)
            {
                Array.Clear(_closedStamp, 0, _closedStamp.Length);
                Array.Clear(_openStamp, 0, _openStamp.Length);
                _searchStamp = 1;
            }
            int stamp = _searchStamp;

            int heapSize = 0;
            _gScore[startIdx] = 0f;
            _cameFrom[startIdx] = -1;
            _openStamp[startIdx] = stamp;
            HeapPush(ref heapSize, startIdx, Heuristic(sx, sz, gx, gz));

            int expansions = 0;
            int bestPartialIdx = startIdx;
            float bestPartialH = Heuristic(sx, sz, gx, gz);
            bool found = false;

            while (heapSize > 0 && expansions < maxExpansions)
            {
                int current = HeapPop(ref heapSize);
                if (current == goalIdx)
                {
                    found = true;
                    break;
                }
                if (_closedStamp[current] == stamp) continue;
                _closedStamp[current] = stamp;
                expansions++;

                int cx = current % GridWidth;
                int cz = current / GridWidth;

                float curH = Heuristic(cx, cz, gx, gz);
                if (curH < bestPartialH)
                {
                    bestPartialH = curH;
                    bestPartialIdx = current;
                }

                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + Dx[d];
                    int nz = cz + Dz[d];
                    if (nx < 0 || nx >= GridWidth || nz < 0 || nz >= GridLength) continue;

                    int nIdx = nz * GridWidth + nx;
                    if (_closedStamp[nIdx] == stamp || _flags[nIdx] != FlagWalkable) continue;

                    // Prevent diagonal corner-cutting through blocked cells
                    if (d >= 4)
                    {
                        if (_flags[cz * GridWidth + nx] != FlagWalkable || _flags[nz * GridWidth + cx] != FlagWalkable)
                            continue;
                    }

                    float cellCost = _baseCosts[nIdx] + _dynamicPenalties[nIdx];
                    if (laneBias != 0)
                    {
                        float sideDot = (nx - sx) * laneNx + (nz - sz) * laneNz;
                        // Gentle preference for left/right lane without forcing huge detours
                        float desiredSign = laneBias > 0 ? 1f : -1f;
                        if (sideDot * desiredSign < 0f)
                        {
                            cellCost += 0.22f;
                        }
                    }

                    float tentativeG = _gScore[current] + StepCost[d] * cellCost;
                    if (_openStamp[nIdx] != stamp || tentativeG < _gScore[nIdx])
                    {
                        _cameFrom[nIdx] = current;
                        _gScore[nIdx] = tentativeG;
                        _openStamp[nIdx] = stamp;
                        float f = tentativeG + Heuristic(nx, nz, gx, gz) * 1.05f;
                        HeapPush(ref heapSize, nIdx, f);
                    }
                }
            }

            int traceIdx = found ? goalIdx : bestPartialIdx;
            if (traceIdx == startIdx)
            {
                outWaypoints.Add(new Vec3(gxW, goal.Y, gzW));
                return found;
            }

            var rawCells = new List<int>(64);
            int safety = 0;
            while (traceIdx != -1 && traceIdx != startIdx && safety++ < GridWidth * GridLength)
            {
                rawCells.Add(traceIdx);
                traceIdx = _cameFrom[traceIdx];
            }
            rawCells.Reverse();

            // Line-of-sight string-pull smoothing on grid
            int anchorX = sx;
            int anchorZ = sz;
            for (int i = 0; i < rawCells.Count; i++)
            {
                int cell = rawCells[i];
                int cx = cell % GridWidth;
                int cz = cell / GridWidth;

                if (i == rawCells.Count - 1)
                {
                    outWaypoints.Add(new Vec3((cx + 0.5f) * CellSize, goal.Y, (cz + 0.5f) * CellSize));
                    break;
                }

                int nextCell = rawCells[i + 1];
                int nx = nextCell % GridWidth;
                int nz = nextCell / GridWidth;

                if (!HasGridLineOfSight(anchorX, anchorZ, nx, nz))
                {
                    outWaypoints.Add(new Vec3((cx + 0.5f) * CellSize, goal.Y, (cz + 0.5f) * CellSize));
                    anchorX = cx;
                    anchorZ = cz;
                }
            }

            if (outWaypoints.Count == 0)
            {
                outWaypoints.Add(new Vec3(gxW, goal.Y, gzW));
            }
            return found;
        }

        private bool HasGridLineOfSight(int x0, int z0, int x1, int z1)
        {
            int dx = Math.Abs(x1 - x0);
            int dz = Math.Abs(z1 - z0);
            int sx = x0 < x1 ? 1 : -1;
            int sz = z0 < z1 ? 1 : -1;
            int err = dx - dz;

            int x = x0;
            int z = z0;
            while (true)
            {
                int idx = z * GridWidth + x;
                if (_flags[idx] != FlagWalkable || _baseCosts[idx] > 1.6f || _dynamicPenalties[idx] > 1.5f)
                {
                    return false;
                }
                if (x == x1 && z == z1) break;
                int e2 = 2 * err;
                if (e2 > -dz) { err -= dz; x += sx; }
                if (e2 < dx) { err += dx; z += sz; }
            }
            return true;
        }

        private static float Heuristic(int x0, int z0, int x1, int z1)
        {
            int dx = Math.Abs(x1 - x0);
            int dz = Math.Abs(z1 - z0);
            int min = dx < dz ? dx : dz;
            int max = dx > dz ? dx : dz;
            return min * 1.4142135f + (max - min);
        }

        private void HeapPush(ref int size, int node, float f)
        {
            int i = size++;
            _heapNodes[i] = node;
            _heapF[i] = f;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (_heapF[p] <= _heapF[i]) break;
                int tn = _heapNodes[p]; _heapNodes[p] = _heapNodes[i]; _heapNodes[i] = tn;
                float tf = _heapF[p]; _heapF[p] = _heapF[i]; _heapF[i] = tf;
                i = p;
            }
        }

        private int HeapPop(ref int size)
        {
            int root = _heapNodes[0];
            size--;
            if (size > 0)
            {
                _heapNodes[0] = _heapNodes[size];
                _heapF[0] = _heapF[size];
                int i = 0;
                while (true)
                {
                    int l = (i << 1) + 1;
                    int r = l + 1;
                    int smallest = i;
                    if (l < size && _heapF[l] < _heapF[smallest]) smallest = l;
                    if (r < size && _heapF[r] < _heapF[smallest]) smallest = r;
                    if (smallest == i) break;
                    int tn = _heapNodes[i]; _heapNodes[i] = _heapNodes[smallest]; _heapNodes[smallest] = tn;
                    float tf = _heapF[i]; _heapF[i] = _heapF[smallest]; _heapF[smallest] = tf;
                    i = smallest;
                }
            }
            return root;
        }

        private int WorldToGridX(float wx) => ClampX((int)Math.Floor(wx / CellSize));
        private int WorldToGridZ(float wz) => ClampZ((int)Math.Floor(wz / CellSize));
        private int ClampX(int gx) => gx < 0 ? 0 : (gx >= GridWidth ? GridWidth - 1 : gx);
        private int ClampZ(int gz) => gz < 0 ? 0 : (gz >= GridLength ? GridLength - 1 : gz);
    }
}
