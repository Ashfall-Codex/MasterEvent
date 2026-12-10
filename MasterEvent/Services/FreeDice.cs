using System;
using System.Linq;
using MasterEvent.Localization;

namespace MasterEvent.Services;

// Sa présence dans `rollKeep` marque un jet libre : un jet de stat n'en porte pas.
public static class DiceKeep
{
    public const string Sum = "sum";
    public const string Highest = "high";
    public const string Lowest = "low";

    public static string Normalize(string? keep) => keep is Highest or Lowest ? keep : Sum;
}

public sealed record FreeRoll(int Count, int Faces, string Keep, int Bonus)
{
    public const int MaxCount = 10;
    public const int MinFaces = 2;
    public const int MaxFaces = 1000;
    public const int MaxBonus = 999;

    public string Formula => $"{Count}d{Faces}";

    // Avec un seul dé, garder le meilleur ou le pire ne change rien : le jet reste une somme.
    public FreeRoll Clamped()
    {
        var count = Math.Clamp(Count, 1, MaxCount);
        return new FreeRoll(count, Math.Clamp(Faces, MinFaces, MaxFaces),
            count > 1 ? DiceKeep.Normalize(Keep) : DiceKeep.Sum, Math.Clamp(Bonus, -MaxBonus, MaxBonus));
    }
}

public static class FreeDice
{
    private const int ShownDice = 10;

    public static (int[] Rolls, int Kept) Roll(FreeRoll roll)
    {
        var rolls = new int[roll.Count];
        for (var i = 0; i < rolls.Length; i++)
            rolls[i] = Random.Shared.Next(1, roll.Faces + 1);

        var kept = roll.Keep switch
        {
            DiceKeep.Highest => rolls.Max(),
            DiceKeep.Lowest => rolls.Min(),
            _ => rolls.Sum(),
        };
        return (rolls, kept);
    }

    public static int Max(FreeRoll roll) => roll.Keep == DiceKeep.Sum ? roll.Count * roll.Faces : roll.Faces;

    public static string Label(string formula, string? keep, int bonus)
    {
        var text = bonus == 0 ? formula : formula + StatDisplay.Signed(bonus);
        return DiceKeep.Normalize(keep) switch
        {
            DiceKeep.Highest => string.Format(Loc.Get("Dice.FreeKeepHighestFmt"), text),
            DiceKeep.Lowest => string.Format(Loc.Get("Dice.FreeKeepLowestFmt"), text),
            _ => text,
        };
    }

    // « 2d20, meilleur : (15, 7) = 15 », « 2d6+3 : 4 + 2 + 3 = 9 ».
    public static string Describe(string formula, string? keep, int[]? rolls, int bonus, int total)
    {
        var label = Label(formula, keep, bonus);
        var dice = rolls ?? [];
        var sum = DiceKeep.Normalize(keep) == DiceKeep.Sum;

        if (dice.Length == 0 || (dice.Length == 1 && bonus == 0))
            return $"{label} : {total}";

        var shown = dice.Length > ShownDice ? dice[..ShownDice] : dice;
        var detail = string.Join(sum ? " + " : ", ", shown);
        if (dice.Length > ShownDice) detail += sum ? " + ..." : ", ...";
        if (!sum) detail = $"({detail})";
        if (bonus != 0) detail += bonus > 0 ? $" + {bonus}" : $" - {-bonus}";

        return $"{label} : {detail} = {total}";
    }
}
