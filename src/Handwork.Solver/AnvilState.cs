namespace Handwork.Solver;

public enum VoxelMaterial : byte
{
    Empty = 0,
    Metal = 1,
    Slag = 2
}

/// <summary>
/// 16 x 6 x 16 anvil voxel grid (same layout as BlockEntityAnvil.Voxels[x, y, z]).
/// </summary>
public sealed class AnvilState
{
    public const int SizeX = 16;
    public const int SizeY = 6;
    public const int SizeZ = 16;
    public const int CellCount = SizeX * SizeY * SizeZ;
    public const byte Empty = 0;
    public const byte Metal = 1;
    public const byte Slag = 2;

    private readonly byte[] _cells;

    public AnvilState() => _cells = new byte[CellCount];

    private AnvilState(byte[] cells) => _cells = cells;

    public AnvilState Clone() => new((byte[])_cells.Clone());

    public static int Index(int x, int y, int z) => (x * SizeY + y) * SizeZ + z;

    public static bool InBounds(int x, int y, int z) =>
        x >= 0 && x < SizeX && y >= 0 && y < SizeY && z >= 0 && z < SizeZ;

    public static bool InBounds(Cell3 p) => InBounds(p.X, p.Y, p.Z);

    public byte Get(int x, int y, int z)
    {
        if (!InBounds(x, y, z)) return Empty;
        return _cells[Index(x, y, z)];
    }

    public byte Get(Cell3 p) => Get(p.X, p.Y, p.Z);

    public void Set(int x, int y, int z, byte value)
    {
        if (!InBounds(x, y, z)) return;
        _cells[Index(x, y, z)] = value;
    }

    public void Set(Cell3 p, byte value) => Set(p.X, p.Y, p.Z, value);

    public byte[,,] ToArray()
    {
        var arr = new byte[SizeX, SizeY, SizeZ];
        for (int x = 0; x < SizeX; x++)
        for (int y = 0; y < SizeY; y++)
        for (int z = 0; z < SizeZ; z++)
            arr[x, y, z] = _cells[Index(x, y, z)];
        return arr;
    }

    public static AnvilState FromArray(byte[,,] arr)
    {
        var s = new AnvilState();
        for (int x = 0; x < SizeX; x++)
        for (int y = 0; y < SizeY; y++)
        for (int z = 0; z < SizeZ; z++)
            s._cells[Index(x, y, z)] = arr[x, y, z];
        return s;
    }

    public static AnvilState FromVoxelBool(bool[,,] voxels)
    {
        var s = new AnvilState();
        for (int x = 0; x < SizeX; x++)
        for (int y = 0; y < SizeY; y++)
        for (int z = 0; z < SizeZ; z++)
            if (voxels[x, y, z]) s._cells[Index(x, y, z)] = Metal;
        return s;
    }

    public int CountMetal()
    {
        int n = 0;
        foreach (byte b in _cells) if (b == Metal) n++;
        return n;
    }

    public int CountSlag()
    {
        int n = 0;
        foreach (byte b in _cells) if (b == Slag) n++;
        return n;
    }

    public bool ContentEquals(AnvilState other)
    {
        if (ReferenceEquals(this, other)) return true;
        var a = _cells.AsSpan();
        var b = other._cells.AsSpan();
        return a.SequenceEqual(b);
    }

    public ulong Hash()
    {
        // FNV-1a 64-bit
        ulong h = 14695981039346656037UL;
        foreach (byte b in _cells)
        {
            h ^= b;
            h *= 1099511628211UL;
        }
        return h;
    }

    public byte[] RawCellViewUnsafe() => _cells;

    public static AnvilState FromRaw(byte[] cells)
    {
        if (cells.Length != CellCount) throw new ArgumentException("Invalid cell count", nameof(cells));
        return new AnvilState((byte[])cells.Clone());
    }
}

public static class AnvilRules
{
    private const double Deg2Rad = Math.PI / 180.0;
    private const double AtanTolerance = 25.0 * Deg2Rad;

    private static readonly Direction[] Horizontals =
    {
        Direction.North, Direction.East, Direction.South, Direction.West
    };

    public static int CountMissing(AnvilState state, bool[,,] target)
    {
        int n = 0;
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
            if (target[x, y, z] && state.Get(x, y, z) != AnvilState.Metal) n++;
        return n;
    }

    public static int CountExtra(AnvilState state, bool[,,] target)
    {
        int n = 0;
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
            if (!target[x, y, z] && state.Get(x, y, z) != AnvilState.Empty) n++;
        return n;
    }

    public static int CountTarget(bool[,,] target)
    {
        int n = 0;
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
            if (target[x, y, z]) n++;
        return n;
    }

    public static bool MatchesRecipe(AnvilState state, bool[,,] target)
    {
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 6; y++)
        for (int z = 0; z < 16; z++)
        {
            byte desired = target[x, y, z] ? AnvilState.Metal : AnvilState.Empty;
            if (state.Get(x, y, z) != desired) return false;
        }
        return true;
    }

    public static bool[,,] RotateRecipe(bool[,,] original, int rotation)
    {
        var orig = (bool[,,])original.Clone();
        if (rotation == 0) return orig;

        var rot = new bool[16, 6, 16];
        int turns = ((rotation % 360) + 360) % 360 / 90;
        for (int i = 0; i < turns; i++)
        {
            for (int x = 0; x < 16; x++)
            for (int y = 0; y < 6; y++)
            for (int z = 0; z < 16; z++)
                rot[z, y, x] = orig[16 - x - 1, y, z];
            orig = (bool[,,])rot.Clone();
        }
        return rot;
    }

    public static void CreateVoxelsFromIngot(AnvilState state, bool blisterSteel = false, Random? rng = null)
    {
        for (int x = 0; x < 7; x++)
        for (int y = 0; y < 2; y++)
        for (int z = 0; z < 3; z++)
        {
            state.Set(4 + x, y, 6 + z, AnvilState.Metal);
            if (blisterSteel)
            {
                int r1 = rng is null ? 1 : rng.Next(2);
                if (r1 == 0) state.Set(4 + x, y + 1, 6 + z, AnvilState.Metal);
                int r2 = rng is null ? 1 : rng.Next(2);
                if (r2 == 0) state.Set(4 + x, y + 1, 6 + z, AnvilState.Slag);
            }
        }
    }

    public static int AddVoxelsFromIngot(AnvilState state)
    {
        int totalAdded = 0;
        for (int x = 0; x < 7; x++)
        for (int z = 0; z < 3; z++)
        {
            int y = 0;
            int added = 0;
            while (y < 6 && added < 2)
            {
                if (state.Get(4 + x, y, 6 + z) == AnvilState.Empty)
                {
                    state.Set(4 + x, y, 6 + z, AnvilState.Metal);
                    added++;
                    totalAdded++;
                }
                y++;
            }
        }
        return totalAdded;
    }

    public static AnvilState FromIngots(int ingots, bool blisterSteel = false, Random? rng = null)
    {
        var state = new AnvilState();
        if (ingots <= 0) return state;
        CreateVoxelsFromIngot(state, blisterSteel, rng);
        for (int i = 1; i < ingots; i++)
        {
            if (AddVoxelsFromIngot(state) == 0) break;
        }
        return state;
    }

    public static void Apply(AnvilState state, AnvilStep step)
    {
        switch (step.Kind)
        {
            case AnvilActionKind.Hit:
                ApplyHit(state, step.Voxel);
                break;
            case AnvilActionKind.Upset:
                ApplyUpset(state, step.Voxel, step.Face);
                break;
            case AnvilActionKind.Split:
                ApplySplit(state, step.Voxel);
                break;
            case AnvilActionKind.AddIngot:
                AddVoxelsFromIngot(state);
                break;
        }
    }

    public static void ApplySplit(AnvilState state, Cell3 voxelPos)
    {
        if (!AnvilState.InBounds(voxelPos)) return;
        if (state.Get(voxelPos) == AnvilState.Slag)
        {
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                int x = voxelPos.X + dx;
                int z = voxelPos.Z + dz;
                if (x < 0 || z < 0 || x >= 16 || z >= 16) continue;
                if (state.Get(x, voxelPos.Y, z) == AnvilState.Slag)
                    state.Set(x, voxelPos.Y, z, AnvilState.Empty);
            }
        }
        state.Set(voxelPos, AnvilState.Empty);
    }

    public static void ApplyUpset(AnvilState state, Cell3 voxelPos, Direction towardsFace)
    {
        if (!AnvilState.InBounds(voxelPos)) return;
        if (state.Get(voxelPos) != AnvilState.Metal) return;
        if (voxelPos.Y < 5 && state.Get(voxelPos.X, voxelPos.Y + 1, voxelPos.Z) != AnvilState.Empty) return;

        var (dx, dz) = Directions.Delta(towardsFace);
        var (odx, odz) = Directions.Delta(Directions.Opposite(towardsFace));

        int npx = voxelPos.X + dx;
        int npy = voxelPos.Y;
        int npz = voxelPos.Z + dz;

        if (npx < 0 || npx >= 16 || npy < 0 || npy >= 6 || npz < 0 || npz >= 16) return;

        if (voxelPos.Y > 0)
        {
            if (state.Get(npx, npy, npz) == AnvilState.Empty &&
                state.Get(npx, npy - 1, npz) != AnvilState.Empty)
            {
                if (npx < 0 || npx >= 16 || npy < 0 || npy >= 6 || npz < 0 || npz >= 16) return;
                state.Set(npx, npy, npz, AnvilState.Metal);
                state.Set(voxelPos, AnvilState.Empty);
                return;
            }
            else
            {
                int upY = npy + 1;
                if (voxelPos.X + odx < 0 || voxelPos.X + odx >= 16 ||
                    voxelPos.Z + odz < 0 || voxelPos.Z + odz >= 16) return;

                if (upY < 6 &&
                    state.Get(npx, upY, npz) == AnvilState.Empty &&
                    state.Get(npx, upY - 1, npz) != AnvilState.Empty &&
                    state.Get(voxelPos.X + odx, voxelPos.Y, voxelPos.Z + odz) == AnvilState.Empty)
                {
                    state.Set(npx, upY, npz, AnvilState.Metal);
                    state.Set(voxelPos, AnvilState.Empty);
                    return;
                }

                if (!MoveVoxelDownwards(state, voxelPos, towardsFace, 1))
                {
                    MoveVoxelDownwards(state, voxelPos, towardsFace, 2);
                }
            }
            return;
        }

        int y1 = npy + 1; // npos.Y++ (from 0 to 1)
        if (npx < 0 || npx >= 16 || y1 < 0 || y1 >= 6 || npz < 0 || npz >= 16) return;
        if (voxelPos.X + odx < 0 || voxelPos.X + odx >= 16 ||
            voxelPos.Z + odz < 0 || voxelPos.Z + odz >= 16) return;

        if (y1 < 6 &&
            state.Get(npx, y1, npz) == AnvilState.Empty &&
            state.Get(npx, y1 - 1, npz) != AnvilState.Empty &&
            state.Get(voxelPos.X + odx, voxelPos.Y, voxelPos.Z + odz) == AnvilState.Empty)
        {
            state.Set(npx, y1, npz, AnvilState.Metal);
            state.Set(voxelPos, AnvilState.Empty);
        }
    }

    private static Cell3? GetClosestBfs(AnvilState state, Cell3 voxelPos, Direction? towardsFace, int maxDist)
    {
        var nodesToVisit = new Queue<Cell3>();
        var nodesVisited = new HashSet<Cell3>();

        nodesToVisit.Enqueue(voxelPos);

        while (nodesToVisit.Count > 0)
        {
            var node = nodesToVisit.Dequeue();
            foreach (var face in Horizontals)
            {
                var (fdx, fdz) = Directions.Delta(face);
                var nnode = new Cell3(node.X + fdx, node.Y, node.Z + fdz);

                if (nnode.X < 0 || nnode.X >= 16 || nnode.Y < 0 || nnode.Y >= 6 ||
                    nnode.Z < 0 || nnode.Z >= 16) continue;
                if (nodesVisited.Contains(nnode)) continue;
                nodesVisited.Add(nnode);

                double vx = nnode.X - voxelPos.X;
                double vz = nnode.Z - voxelPos.Z;
                double len = Math.Sqrt(vx * vx + vz * vz);
                if (len > maxDist) continue;

                vx /= len;
                vz /= len;

                bool inCone = true;
                if (towardsFace != null)
                {
                    var (tdx, tdz) = Directions.Delta(towardsFace.Value);
                    double dot = tdx * vx + tdz * vz;
                    if (dot > 1.0) dot = 1.0;
                    if (dot < -1.0) dot = -1.0;
                    inCone = Math.Abs(Math.Acos(dot)) < AtanTolerance;
                }

                if (inCone && state.Get(nnode) == AnvilState.Empty)
                    return nnode;

                if (state.Get(nnode) == AnvilState.Metal)
                    nodesToVisit.Enqueue(nnode);
            }
        }
        return null;
    }

    private static bool MoveVoxelDownwards(AnvilState state, Cell3 voxelPos, Direction? towardsFace, int maxDist)
    {
        int origy = voxelPos.Y;
        int x = voxelPos.X;
        int z = voxelPos.Z;
        int y = voxelPos.Y;

        while (y > 0)
        {
            y--;
            var spos = GetClosestBfs(state, new Cell3(x, y, z), towardsFace, maxDist);
            if (spos == null) continue;

            state.Set(x, origy, z, AnvilState.Empty);
            for (int yy = 0; yy <= spos.Value.Y; yy++)
            {
                if (state.Get(spos.Value.X, yy, spos.Value.Z) == AnvilState.Empty)
                {
                    state.Set(spos.Value.X, yy, spos.Value.Z, AnvilState.Metal);
                    return true;
                }
            }
            return true;
        }
        return false;
    }

    public static void ApplyHit(AnvilState state, Cell3 voxelPos)
    {
        if (!AnvilState.InBounds(voxelPos)) return;
        if (state.Get(voxelPos) != AnvilState.Metal) return;

        if (voxelPos.Y > 0)
        {
            int voxelsMoved = 0;

            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (dx == 0 && dz == 0) continue;
                int bx = voxelPos.X + dx;
                int bz = voxelPos.Z + dz;
                if (bx < 0 || bx >= 16 || bz < 0 || bz >= 16) continue;

                if (state.Get(bx, voxelPos.Y, bz) == AnvilState.Metal)
                {
                    if (MoveVoxelDownwards(state, new Cell3(bx, voxelPos.Y, bz), null, 1))
                        voxelsMoved++;
                }
            }

            if (state.Get(voxelPos) == AnvilState.Metal)
            {
                if (MoveVoxelDownwards(state, voxelPos, null, 1)) voxelsMoved++;
            }

            if (voxelsMoved == 0)
            {
                Cell3? emptySpot = null;

                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    if (voxelPos.X + 2 * dx < 0 || voxelPos.X + 2 * dx >= 16 ||
                        voxelPos.Z + 2 * dz < 0 || voxelPos.Z + 2 * dz >= 16) continue;

                    bool spotEmpty = state.Get(voxelPos.X + 2 * dx, voxelPos.Y,
                        voxelPos.Z + 2 * dz) == AnvilState.Empty;

                    if (state.Get(voxelPos.X + dx, voxelPos.Y, voxelPos.Z + dz) == AnvilState.Metal &&
                        spotEmpty)
                    {
                        state.Set(voxelPos.X + dx, voxelPos.Y, voxelPos.Z + dz, AnvilState.Empty);

                        if (state.Get(voxelPos.X + 2 * dx, voxelPos.Y - 1, voxelPos.Z + 2 * dz) == AnvilState.Empty)
                        {
                            state.Set(voxelPos.X + 2 * dx, voxelPos.Y - 1, voxelPos.Z + 2 * dz, AnvilState.Metal);
                        }
                        else
                        {
                            state.Set(voxelPos.X + 2 * dx, voxelPos.Y, voxelPos.Z + 2 * dz, AnvilState.Metal);
                        }
                    }
                    else
                    {
                        if (spotEmpty) emptySpot = new Cell3(voxelPos.X + dx, voxelPos.Y, voxelPos.Z + dz);
                    }
                }

                if (emptySpot != null && state.Get(voxelPos) == AnvilState.Metal)
                {
                    state.Set(voxelPos, AnvilState.Empty);
                    var es = emptySpot.Value;
                    if (state.Get(es.X, es.Y - 1, es.Z) == AnvilState.Empty)
                        state.Set(es.X, es.Y - 1, es.Z, AnvilState.Metal);
                    else
                        state.Set(es, AnvilState.Metal);
                }
            }
        }
    }
}
