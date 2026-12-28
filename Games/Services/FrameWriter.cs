using Games.Models.Tanks;

namespace Games.Services;

/// <summary>
/// Writes a frame as a row of numbers into memory that JavaScript can read directly. That is several times faster
/// than JSON, which matters on a phone. The order must be the same as in wwwroot/js/tanks/bridge.js.
/// </summary>
public sealed class FrameWriter
{
    private static readonly int EnemyKinds = Enum.GetValues<EnemyBehavior>().Length;

    private double[] _values = new double[2048];
    private int _length;

    /// <summary>The memory with the numbers. A large frame can replace it by a bigger one.</summary>
    public ArraySegment<double> Buffer => new(_values);

    /// <summary>Returns how many numbers the frame has.</summary>
    public int Write(FrameState frame)
    {
        _length = 0;
        Add((int)frame.Phase);
        Add(frame.MapId);
        Add(frame.Darkness);
        Add(frame.Player);
        AddList(frame.Enemies, Add);
        AddList(frame.Allies, Add);
        AddList(frame.Shots, shot =>
        {
            Add(shot.X);
            Add(shot.Y);
            Add(shot.Angle);
            Add((int)shot.Team);
            Add(shot.Missile);
            Add(shot.FromAir);
        });
        AddList(frame.PowerUps, powerUp =>
        {
            Add(powerUp.X);
            Add(powerUp.Y);
            Add((int)powerUp.Type);
            Add(powerUp.RemainingTime);
        });
        AddList(frame.Mines, mine =>
        {
            Add(mine.X);
            Add(mine.Y);
            Add(mine.Armed);
        });
        AddList(frame.Strikes, strike =>
        {
            Add(strike.X);
            Add(strike.Y);
            Add(strike.Radius);
            Add(strike.Progress);
        });
        AddList(frame.Drones, drone =>
        {
            Add(drone.X);
            Add(drone.Y);
            Add(drone.Angle);
        });
        AddList(frame.Jets, jet =>
        {
            Add(jet.X);
            Add(jet.Y);
            Add(jet.Angle);
        });
        AddList(frame.Markers, marker =>
        {
            Add(marker.X);
            Add(marker.Y);
            Add((int)marker.Kind);
            Add(marker.Radius);
            Add(marker.IsTracked);
        });
        AddList(frame.Events, gameEvent =>
        {
            Add((int)gameEvent.Type);
            Add(gameEvent.X);
            Add(gameEvent.Y);
        });
        return _length;
    }

    private void Add(TankView tank)
    {
        Add(tank.Id);
        Add(tank.X);
        Add(tank.Y);
        Add(tank.Angle);
        Add(tank.BarrelAngle);
        Add(tank.Radius);
        Add(tank.Hp);
        Add(tank.MaxHp);
        Add(KindOf(tank));
        Add(tank.Boss);
        Add(tank.Shielded);
        Add(tank.Warning);
        Add(tank.Cloaked);
        Add(tank.Stunned);
    }

    /// <summary>The index in the names of all kinds, see <see cref="KindNames"/>.</summary>
    private static int KindOf(TankView tank) =>
        tank.Kind is { } enemy ? TankType.All.Count + (int)enemy
        : tank.Ally is { } ally ? TankType.All.Count + EnemyKinds + (int)ally
        : (int)tank.OwnKind;

    public static string[] KindNames => [.. Enum.GetNames<TankKind>(), .. Enum.GetNames<EnemyBehavior>(), .. Enum.GetNames<AllyKind>()];

    private void AddList<T>(T[] items, Action<T> add)
    {
        Add(items.Length);
        foreach (var item in items) add(item);
    }

    private void Add(bool value) => Add(value ? 1.0 : 0.0);

    private void Add(double value)
    {
        if (_length == _values.Length) Array.Resize(ref _values, 2 * _length);
        _values[_length++] = value;
    }
}
