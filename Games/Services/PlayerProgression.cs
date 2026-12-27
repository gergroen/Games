namespace Games.Services;

/// <summary>How experience turns into levels, and what a level gives the player.</summary>
public static class PlayerProgression
{
    private const int XpStep = 25;

    /// <summary>Total XP needed to reach a level: 0, 50, 150, 300, 500, ...</summary>
    public static int XpForLevel(int level) => XpStep * level * (level - 1);

    public static int LevelForXp(int xp)
    {
        int level = 1;
        while (xp >= XpForLevel(level + 1)) level++;
        return level;
    }

    // The bonuses are capped, because XP is kept between games.
    public static int MaxHp(int level) => 100 + 10 * Math.Min(level - 1, 15);
    public static double Speed(int level) => 130 + 4 * Math.Min(level - 1, 15);
    public static double FireInterval(int level) => 0.35 - 0.01 * Math.Min(level - 1, 15);

    // Drones also fire faster, because they follow the fire interval of the tank
    public static double DroneTime(int level) => 15 + 0.5 * Math.Min(level - 1, 15);
    public static double DroneRange(int level) => 320 + 5 * Math.Min(level - 1, 15);
}
