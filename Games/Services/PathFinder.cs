using Games.Models.Tanks;

namespace Games.Services;

/// <summary>
/// Finds the way to one goal for a few tanks at once. It searches the map cell by cell from the goal until it has found
/// all of them, so it is fast when they are near.
/// </summary>
public sealed class PathFinder(ObstacleMap map)
{
    private const double CellSize = 40;
    private const double Clearance = 21; // a tank fits, also through the gate of a camp
    private const int LookAhead = 8; // cells, to drive in a straight line instead of from cell to cell
    private const int None = -1;

    private readonly int _size = (int)(map.Size / CellSize);
    private readonly Dictionary<int, bool> _isFree = [];
    private readonly Dictionary<int, int> _next = []; // cell -> the next cell on the way to the goal
    private readonly Queue<int> _todo = [];
    private Point _goal;

    /// <param name="buildings">Enemies that stand still and are in the way.</param>
    public void Search(Point goal, IEnumerable<Tank> tanks, IEnumerable<Tank> buildings)
    {
        _goal = goal;
        _next.Clear();
        _todo.Clear();
        var blocked = buildings.SelectMany(b => CellsAround(b.X, b.Y, b.Radius + Clearance)).ToHashSet();
        var wanted = tanks.Select(t => CellOf(t.X, t.Y)).ToHashSet();

        int start = CellOf(goal.X, goal.Y);
        _next[start] = None;
        _todo.Enqueue(start);
        while (wanted.Count > 0 && _todo.TryDequeue(out int cell))
        {
            wanted.Remove(cell);
            foreach (int neighbour in Neighbours(cell))
            {
                // A tank can touch a wall, so its own cell always counts
                if (_next.ContainsKey(neighbour) || !wanted.Contains(neighbour) && (blocked.Contains(neighbour) || !IsFree(neighbour))) continue;
                _next[neighbour] = cell;
                _todo.Enqueue(neighbour);
            }
        }
    }

    /// <summary>Where a tank has to drive to now.</summary>
    public Point NextPoint(Tank tank)
    {
        if (CanDrive(tank, _goal)) return _goal;
        int cell = CellOf(tank.X, tank.Y);
        if (!_next.ContainsKey(cell)) cell = Neighbours(cell).FirstOrDefault(_next.ContainsKey, None);
        if (cell == None) return _goal;

        var best = CenterOf(_next[cell] == None ? cell : _next[cell]);
        for (int i = 0; i < LookAhead && cell != None; i++, cell = _next[cell])
        {
            var center = CenterOf(cell);
            if (i > 0 && CanDrive(tank, center)) best = center;
        }
        return best;
    }

    private bool CanDrive(Tank tank, Point goal)
    {
        const double step = 16;
        double distance = goal.DistanceTo(tank.X, tank.Y);
        if (distance > LookAhead * CellSize) return false;
        for (double done = step; done < distance; done += step)
        {
            double share = done / distance;
            if (!map.IsFree(tank.X + (goal.X - tank.X) * share, tank.Y + (goal.Y - tank.Y) * share, tank.Radius)) return false;
        }
        return true;
    }

    private bool IsFree(int cell)
    {
        if (_isFree.TryGetValue(cell, out bool isFree)) return isFree;
        var center = CenterOf(cell);
        return _isFree[cell] = map.IsFree(center.X, center.Y, Clearance);
    }

    private IEnumerable<int> Neighbours(int cell)
    {
        int x = cell % _size, y = cell / _size;
        if (x > 0) yield return cell - 1;
        if (x < _size - 1) yield return cell + 1;
        if (y > 0) yield return cell - _size;
        if (y < _size - 1) yield return cell + _size;
    }

    private IEnumerable<int> CellsAround(double x, double y, double radius)
    {
        for (double dy = -radius; dy <= radius; dy += CellSize / 2)
        {
            for (double dx = -radius; dx <= radius; dx += CellSize / 2)
            {
                int cell = CellOf(x + dx, y + dy);
                if (CenterOf(cell).DistanceTo(x, y) < radius) yield return cell;
            }
        }
    }

    private int CellOf(double x, double y) =>
        Math.Clamp((int)(y / CellSize), 0, _size - 1) * _size + Math.Clamp((int)(x / CellSize), 0, _size - 1);

    private Point CenterOf(int cell) => new((cell % _size + 0.5) * CellSize, (cell / _size + 0.5) * CellSize);
}
