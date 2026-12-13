using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MasterEvent.Services;

namespace MasterEvent.Models;

// Capacité d'une fiche v2 telle que le joueur l'envoie au MJ en séance.
public sealed class SharedAbility
{
    // Le relais coupe une connexion au-delà de 256 Kio par message.
    public const int MaxPerPlayer = 20;

    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("effect")] public string Effect { get; set; } = string.Empty;
    [JsonPropertyName("uses")] public string Uses { get; set; } = string.Empty;

    public static List<SharedAbility> FromSheet(PlayerSheet? sheet)
    {
        if (sheet?.ExtensionData is not { } data
            || !data.TryGetValue(ProgressionRules.Key, out var block)
            || block.ValueKind != JsonValueKind.Object
            || !block.TryGetProperty("Abilities", out var list)
            || list.ValueKind != JsonValueKind.Array)
            return [];
        return Clean(list.EnumerateArray().Where(a => a.ValueKind == JsonValueKind.Object)
            .Select(a => new SharedAbility { Name = Text(a, "Name"), Effect = Text(a, "Effect"), Uses = Text(a, "Uses") }));
    }

    // Bornes de la fiche, appliquées aussi à ce qui arrive du relais.
    public static List<SharedAbility> Clean(IEnumerable<SharedAbility?> abilities) =>
        abilities.OfType<SharedAbility>()
            .Select(a => new SharedAbility
            {
                Name = Cut(a.Name, Progression.NameMax),
                Effect = Cut(a.Effect, Progression.EffectMax),
                Uses = Cut(a.Uses, Progression.UsesMax),
            })
            .Where(a => a.Name.Length > 0)
            .Take(MaxPerPlayer)
            .ToList();

    // Empreinte que le MJ rediffuse à la place des capacités : le joueur sait s'il doit les renvoyer.
    public static string Key(IReadOnlyCollection<SharedAbility>? abilities)
    {
        if (abilities is not { Count: > 0 }) return string.Empty;
        var text = string.Join('\u001e', abilities.Select(a => $"{a.Name}\u001f{a.Effect}\u001f{a.Uses}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)), 0, 8);
    }

    private static string Text(JsonElement row, string key) =>
        row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : string.Empty;

    private static string Cut(string? text, int max)
    {
        var s = (text ?? string.Empty).Trim();
        return s.Length <= max ? s : s[..max];
    }
}
