namespace Handwork.Solver;

public readonly record struct Cell2(int X, int Z);

public readonly record struct Cell3(int X, int Y, int Z)
{
    public Cell3 Add(int dx, int dy, int dz) => new(X + dx, Y + dy, Z + dz);
}

public enum Direction
{
    North = 0,
    East = 1,
    South = 2,
    West = 3
}

public static class Directions
{
    public static readonly Direction[] Horizontals =
    {
        Direction.North, Direction.East, Direction.South, Direction.West
    };

    public static (int dx, int dz) Delta(Direction dir) => dir switch
    {
        Direction.North => (0, -1),
        Direction.East => (1, 0),
        Direction.South => (0, 1),
        Direction.West => (-1, 0),
        _ => (0, 0)
    };

    public static Direction Opposite(Direction dir) => dir switch
    {
        Direction.North => Direction.South,
        Direction.East => Direction.West,
        Direction.South => Direction.North,
        Direction.West => Direction.East,
        _ => dir
    };
}
