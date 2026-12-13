using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterEvent.Models;

namespace MasterEvent.Services;

// Règles de progression d'Ashfall Connect (bloc « Ashfall » du modèle) : ce qui fait d'une fiche une
// fiche v2. Le calcul reprend celui du portail ligne pour ligne et se vérifie contre ses cas de
// référence : un écart afficherait en jeu d'autres totaux que sur le portail.
public sealed class ProgressionRules
{
    public const string Key = "Ashfall";
    public const int Version = 1;
    // Pas encore d'inventaire : le bonus d'équipement vaut 0, son plafond s'applique déjà.
    public const int EquipmentBonus = 0;
    public const string ClassBase = "class";
    private const int ValueLimit = 1_000_000;

    public sealed record Attribute(string Id, string Name, string Abbr, int Default);
    public sealed record CombatValue(string Id, string Name, string Abbr, string Base, int Cap);
    public sealed record Skill(string Id, string Name, string AttributeId);
    public sealed record Role(string Id, string Name, int BaseHp);
    public sealed record CharacterClass(string Id, string Name, string RoleId, string AttackAttributeId);
    public sealed record Rank(string Id, string Name, int Xp, int Abilities);
    public sealed record Milestone(int Xp, int AttributePoints, int SkillPoints);

    public List<Attribute> Attributes { get; private init; } = [];
    public List<CombatValue> Combat { get; private init; } = [];
    public List<Skill> Skills { get; private init; } = [];
    public List<Role> Roles { get; private init; } = [];
    public List<CharacterClass> Classes { get; private init; } = [];
    public List<Rank> Ranks { get; private init; } = [];
    public List<Milestone> Milestones { get; private init; } = [];
    public int AttributePoints { get; private init; }
    public int SkillPoints { get; private init; }
    public int SkillCap { get; private init; }
    public bool HasHp { get; private init; }
    public string HpAttributeId { get; private init; } = string.Empty;
    public string? XpCounterId { get; private init; }

    public static ProgressionRules? Of(EventTemplate? template) =>
        template?.ExtensionData is { } data && data.TryGetValue(Key, out var block) ? Parse(block) : null;

    // Vérification légère, sans lire les règles : modèle v2 ou non.
    public static bool IsOn(EventTemplate? template) =>
        template?.ExtensionData is { } data && data.TryGetValue(Key, out var block) && block.ValueKind == JsonValueKind.Object
        && !(block.TryGetProperty("Enabled", out var enabled) && enabled.ValueKind == JsonValueKind.False);

    // Null hors d'un bloc objet ou quand le MJ a coupé les règles.
    public static ProgressionRules? Parse(JsonElement block)
    {
        if (block.ValueKind != JsonValueKind.Object) return null;
        if (block.TryGetProperty("Enabled", out var enabled) && enabled.ValueKind == JsonValueKind.False) return null;

        var hp = block.TryGetProperty("Hp", out var h) && h.ValueKind == JsonValueKind.Object ? h : (JsonElement?)null;
        return new ProgressionRules
        {
            Attributes = Rows(block, "Attributes", r => new Attribute(RowId(r), Text(r, "Name"), Text(r, "Abbr"), Int(r, "Default"))),
            Combat = Rows(block, "Combat", r => new CombatValue(RowId(r), Text(r, "Name"), Text(r, "Abbr"), Text(r, "Base"), Int(r, "Cap"))),
            Skills = Rows(block, "Skills", r => new Skill(RowId(r), Text(r, "Name"), Text(r, "AttributeId"))),
            Roles = Rows(block, "Roles", r => new Role(RowId(r), Text(r, "Name"), Int(r, "BaseHp"))),
            Classes = Rows(block, "Classes", r => new CharacterClass(RowId(r), Text(r, "Name"), Text(r, "RoleId"), Text(r, "AttackAttributeId"))),
            Ranks = Rows(block, "Ranks", r => new Rank(RowId(r), Text(r, "Name"), Int(r, "Xp"), Int(r, "Abilities"))).OrderBy(r => r.Xp).ToList(),
            Milestones = Rows(block, "Milestones", r => new Milestone(Int(r, "Xp"), Int(r, "AttributePoints"), Int(r, "SkillPoints"))),
            AttributePoints = Int(block, "AttributePoints"),
            SkillPoints = Int(block, "SkillPoints"),
            SkillCap = Int(block, "SkillCap"),
            HasHp = hp is not null,
            HpAttributeId = hp is { } hpRow ? Text(hpRow, "AttributeId") : string.Empty,
            XpCounterId = Text(block, "XpCounterId") is { Length: > 0 } xp ? xp : null,
        };
    }

    // Stats que les règles écrivent sur la fiche, dans l'ordre du portail : combat, compétences, attributs.
    public IEnumerable<(string Id, string Name)> Generated() =>
        Combat.Select(c => (c.Id, c.Name.Trim()))
            .Concat(Skills.Select(s => (s.Id, s.Name.Trim())))
            .Concat(Attributes.Select(a => (a.Id, a.Name.Trim())));

    public HashSet<string> GeneratedIds() => Generated().Select(g => g.Id).ToHashSet();

    // Règles du modèle actif de la séance, relues à chaque changement de modèle.
    public static ProgressionRules? Active { get; set; }

    public Rank? RankAt(int xp) => Ranks.LastOrDefault(r => r.Xp <= xp);
    public Rank? NextRankAt(int xp) => Ranks.FirstOrDefault(r => r.Xp > xp);
    // Maximum du compteur d'expérience : le seuil du rang suivant, l'expérience elle-même au rang maximal.
    public int XpMaxAt(int xp) => Math.Max(Math.Max(xp, NextRankAt(xp)?.Xp ?? xp), 1);

    // Comme l'enregistrement du portail : les stats calculées ouvrent la liste du modèle, au nom et à la valeur
    // des règles, et n'en disparaissent pas. Vrai si la liste a changé.
    public bool EnsureDefinitions(EventTemplate template)
    {
        var defs = template.StatDefinitions ?? [];
        static string Shape(IEnumerable<StatDefinition> list) => string.Join("|", list.Select(d => $"{d.Id}:{d.Name}:{d.DefaultValue}"));
        var before = Shape(defs);
        var defaults = Attributes.ToDictionary(a => a.Id, a => a.Default);
        var ids = new HashSet<string>();
        var result = new List<StatDefinition>();
        foreach (var (id, name) in Generated())
        {
            if (!ids.Add(id)) continue;
            var def = defs.FirstOrDefault(d => d.Id == id) ?? new StatDefinition { Id = id };
            def.Name = name;
            def.DefaultValue = defaults.GetValueOrDefault(id);
            result.Add(def);
        }
        result.AddRange(defs.Where(d => !ids.Contains(d.Id)));
        if (Shape(result) == before) return false;
        template.StatDefinitions = result;
        return true;
    }

    public Attribute? FindAttribute(string id) => Attributes.FirstOrDefault(a => a.Id == id);

    // « Acrobaties (Dex) » et « acrobaties » désignent la même stat : clé des anciennes stats d'une fiche.
    public static string LegacyKey(string? name)
    {
        var bare = Regex.Replace(name ?? string.Empty, @"\s*\([^)]*\)\s*$", string.Empty).Normalize(NormalizationForm.FormD);
        var kept = new StringBuilder(bare.Length);
        foreach (var c in bare)
            if (c is < '̀' or > 'ͯ') kept.Append(c);
        return kept.ToString().Trim().ToLower(CultureInfo.GetCultureInfo("fr-FR"));
    }

    internal static int Number(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Number) return 0;
        if (value.TryGetInt64(out var whole)) return (int)Math.Clamp(whole, -ValueLimit, ValueLimit);
        var real = value.GetDouble();
        return double.IsFinite(real) ? (int)Math.Clamp(Math.Truncate(real), -ValueLimit, ValueLimit) : 0;
    }

    private static int Int(JsonElement row, string key) => row.TryGetProperty(key, out var v) ? Number(v) : 0;

    private static string Text(JsonElement row, string key) =>
        row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;

    private static string RowId(JsonElement row) => Text(row, "Id") is { Length: > 0 } id ? id : Guid.NewGuid().ToString("N")[..8];

    private static List<T> Rows<T>(JsonElement block, string key, Func<JsonElement, T> read) =>
        block.TryGetProperty(key, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Object).Select(read).ToList()
            : [];
}

public sealed class ProgressionAbility
{
    public string Name = string.Empty;
    public string Effect = string.Empty;
    public string Uses = string.Empty;
}

// Choix d'une fiche v2 (classe, rôle, points placés, capacités) et totaux qui en découlent.
public sealed class Progression
{
    public const int MaxAbilities = 50;
    public const int NameMax = 64, EffectMax = 2000, UsesMax = 40, OriginMax = 64;

    public ProgressionRules Rules { get; }
    public string ClassId = string.Empty;
    public string RoleId = string.Empty;
    public string Origin = string.Empty;
    public Dictionary<string, int> Attributes = new();
    public Dictionary<string, int> Skills = new();
    public List<ProgressionAbility> Abilities = [];
    private int xp;

    public int Xp
    {
        get => xp;
        set => xp = Math.Max(0, value);
    }

    public Progression(ProgressionRules rules) => Rules = rules;

    public static Progression? Of(PlayerSheet sheet, EventTemplate? template) =>
        ProgressionRules.Of(template) is { } rules ? Read(rules, sheet) : null;

    public static Progression Read(ProgressionRules rules, PlayerSheet sheet)
    {
        var xpValue = rules.XpCounterId is { } id ? sheet.Counters?.FirstOrDefault(c => c.Id == id)?.Value ?? 0 : 0;
        JsonElement? block = sheet.ExtensionData is { } data && data.TryGetValue(ProgressionRules.Key, out var b) ? b : null;
        return Read(rules, block, xpValue);
    }

    public static Progression Read(ProgressionRules rules, JsonElement? block, int xpValue)
    {
        var p = new Progression(rules) { Xp = xpValue };
        if (block is not { ValueKind: JsonValueKind.Object } b) return p;
        p.ClassId = Text(b, "ClassId");
        p.RoleId = Text(b, "RoleId");
        p.Origin = Text(b, "Origin");
        p.Attributes = Points(b, "Attributes");
        p.Skills = Points(b, "Skills");
        if (b.TryGetProperty("Abilities", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            p.Abilities = list.EnumerateArray().Where(a => a.ValueKind == JsonValueKind.Object)
                .Select(a => new ProgressionAbility { Name = Text(a, "Name"), Effect = Text(a, "Effect"), Uses = Text(a, "Uses") })
                .ToList();
        }
        return p;
    }

    public int Attribute(string id) =>
        Rules.FindAttribute(id) is { } a ? a.Default + Attributes.GetValueOrDefault(id) : 0;

    public ProgressionRules.CharacterClass? Class => Rules.Classes.FirstOrDefault(c => c.Id == ClassId);

    // Le rôle choisi sur la fiche l'emporte ; à défaut, celui de la classe.
    public ProgressionRules.Role? Role => FindRole(RoleId) ?? FindRole(Class?.RoleId);

    private ProgressionRules.Role? FindRole(string? id) =>
        string.IsNullOrEmpty(id) ? null : Rules.Roles.FirstOrDefault(r => r.Id == id);

    public ProgressionRules.Rank? Rank => Rules.RankAt(Xp);
    public ProgressionRules.Rank? NextRank => Rules.NextRankAt(Xp);
    public int AllowedAbilities => Rank?.Abilities ?? 0;
    public int XpMax => Rules.XpMaxAt(Xp);

    public int AttributePointsAvailable => Rules.AttributePoints + Rules.Milestones.Where(m => m.Xp <= Xp).Sum(m => m.AttributePoints);
    public int SkillPointsAvailable => Rules.SkillPoints + Rules.Milestones.Where(m => m.Xp <= Xp).Sum(m => m.SkillPoints);
    public int AttributePointsUsed => Rules.Attributes.Sum(a => Attributes.GetValueOrDefault(a.Id));
    public int SkillPointsUsed => Rules.Skills.Sum(s => Skills.GetValueOrDefault(s.Id));
    public bool HasPointsPlaced => AttributePointsUsed != 0 || SkillPointsUsed != 0;

    public int CombatBase(ProgressionRules.CombatValue c)
    {
        if (c.Base != ProgressionRules.ClassBase) return Attribute(c.Base);
        return Class is { } cls ? Attribute(cls.AttackAttributeId) : 0;
    }

    public int Combat(ProgressionRules.CombatValue c) => CombatBase(c) + Math.Min(ProgressionRules.EquipmentBonus, c.Cap);

    public int Skill(ProgressionRules.Skill s) =>
        Attribute(s.AttributeId) + Skills.GetValueOrDefault(s.Id) + Math.Min(ProgressionRules.EquipmentBonus, Rules.SkillCap);

    // Null sans rôle : la fiche garde alors son PV max.
    public int? HpMax => Rules.HasHp && Role is { } role ? Math.Max(0, role.BaseHp + Attribute(Rules.HpAttributeId)) : null;

    public List<StatValue> Stats() =>
        Rules.Combat.Select(c => new StatValue { Id = c.Id, Name = c.Name.Trim(), Modifier = Combat(c) })
            .Concat(Rules.Skills.Select(s => new StatValue { Id = s.Id, Name = s.Name.Trim(), Modifier = Skill(s) }))
            .Concat(Rules.Attributes.Select(a => new StatValue { Id = a.Id, Name = a.Name.Trim(), Modifier = Attribute(a.Id) }))
            .Where(s => s.Name.Length > 0)
            .ToList();

    // Fiche remplie avant les règles : ses anciennes stats (« Force », « Acrobaties (Dex) ») donnent la
    // répartition, tant qu'aucun point n'est placé. Une compétence y est un total, l'attribut lié en est retiré.
    public (Dictionary<string, int> Attributes, Dictionary<string, int> Skills)? LegacyValues(IEnumerable<StatValue> otherStats)
    {
        if (HasPointsPlaced) return null;
        var old = new Dictionary<string, int>();
        foreach (var s in otherStats) old[ProgressionRules.LegacyKey(s.Name)] = s.Modifier;

        var attributes = new Dictionary<string, int>();
        foreach (var a in Rules.Attributes)
        {
            if ((old.TryGetValue(ProgressionRules.LegacyKey(a.Name), out var v) || old.TryGetValue(ProgressionRules.LegacyKey(a.Abbr), out v))
                && v - a.Default > 0)
                attributes[a.Id] = v - a.Default;
        }
        var skills = new Dictionary<string, int>();
        foreach (var s in Rules.Skills)
        {
            if (!old.TryGetValue(ProgressionRules.LegacyKey(s.Name), out var v)) continue;
            var linked = Rules.FindAttribute(s.AttributeId);
            var points = v - (linked is null ? 0 : linked.Default + attributes.GetValueOrDefault(linked.Id))
                         - Math.Min(ProgressionRules.EquipmentBonus, Rules.SkillCap);
            if (points > 0) skills[s.Id] = points;
        }
        return attributes.Count + skills.Count > 0 ? (attributes, skills) : null;
    }

    // Écrit les choix et leurs totaux sur la fiche, comme le portail à l'enregistrement. hpFollow : une
    // fiche en pleine santé suit son nouveau maximum, les autres sont seulement ramenées sous lui.
    public void WriteTo(PlayerSheet sheet, bool hpFollow)
    {
        sheet.ExtensionData ??= new Dictionary<string, JsonElement>();
        JsonElement? previous = sheet.ExtensionData.TryGetValue(ProgressionRules.Key, out var p) ? p : null;
        sheet.ExtensionData[ProgressionRules.Key] = JsonSerializer.SerializeToElement(Block(previous));
        ApplyTotals(sheet, hpFollow);
    }

    // Attribut dont découle une compétence ou une valeur de combat ; celui de la classe pour l'attaque.
    public ProgressionRules.Attribute? BasisOf(string id)
    {
        if (Rules.Skills.FirstOrDefault(s => s.Id == id) is { } skill) return Rules.FindAttribute(skill.AttributeId);
        if (Rules.Combat.FirstOrDefault(c => c.Id == id) is not { } combat) return null;
        return Rules.FindAttribute(combat.Base == ProgressionRules.ClassBase ? Class?.AttackAttributeId ?? "" : combat.Base);
    }

    // Nom porté en séance : « Acrobaties (Dex) », « Attaque (For) ». La parenthèse s'affiche en suffixe discret,
    // comme pour les stats d'avant les règles, en jeu comme sur la page joueur.
    public string SessionName(string id, string name)
    {
        if (name.EndsWith(')') || BasisOf(id) is not { } attribute) return name;
        var tag = AttributeTag(attribute);
        return tag.Length == 0 ? name : $"{name} ({tag})";
    }

    // « DEX » devient « Dex » ; une abréviation déjà en casse mixte reste telle quelle, à défaut le nom.
    private static string AttributeTag(ProgressionRules.Attribute attribute)
    {
        var abbr = attribute.Abbr.Trim();
        if (abbr.Length == 0) return attribute.Name.Trim();
        if (abbr.Any(char.IsLower)) return abbr;
        return abbr[..1] + abbr[1..].ToLowerInvariant();
    }

    // Totaux seuls, sans toucher au bloc de la fiche. Rend le nombre de valeurs changées.
    public int ApplyTotals(PlayerSheet sheet, bool hpFollow)
    {
        var changes = 0;
        var computed = Stats();
        foreach (var stat in computed) stat.Name = SessionName(stat.Id, stat.Name);
        var ids = computed.Select(s => s.Id).ToHashSet();
        var existing = sheet.Stats ?? [];
        var merged = new List<StatValue>(computed.Count + existing.Count);
        foreach (var stat in computed)
        {
            var current = existing.FirstOrDefault(s => s.Id == stat.Id);
            if (current is null || current.Modifier != stat.Modifier || current.Name != stat.Name) changes++;
            if (current is null) current = stat;
            else
            {
                current.Name = stat.Name;
                current.Modifier = stat.Modifier;
            }
            merged.Add(current);
        }
        merged.AddRange(existing.Where(s => !ids.Contains(s.Id)));
        sheet.Stats = merged;

        if (HpMax is { } max)
        {
            var hp = hpFollow ? max : Math.Min(sheet.Hp, max);
            if (sheet.HpMax != max || sheet.Hp != hp) changes++;
            sheet.HpMax = max;
            sheet.Hp = hp;
        }

        if (Rules.XpCounterId is { } xpId && sheet.Counters?.FirstOrDefault(c => c.Id == xpId) is { } counter)
        {
            if (counter.Value != Xp || counter.Max != XpMax) changes++;
            counter.Value = Xp;
            counter.Max = XpMax;
        }
        return changes;
    }

    // Bloc nettoyé comme celui du portail ; les champs qu'il ne connaît pas encore sont gardés.
    private JsonObject Block(JsonElement? previous)
    {
        var block = previous is { ValueKind: JsonValueKind.Object } old
            ? JsonNode.Parse(old.GetRawText())!.AsObject()
            : new JsonObject();
        JsonObject Keep(Dictionary<string, int> map, IEnumerable<string> ids)
        {
            var kept = new JsonObject();
            foreach (var id in ids)
                if (map.GetValueOrDefault(id) is var v and not 0) kept[id] = v;
            return kept;
        }
        block["Version"] = ProgressionRules.Version;
        block["ClassId"] = ClassId.Length > 0 ? ClassId : null;
        block["RoleId"] = RoleId.Length > 0 ? RoleId : null;
        block["Origin"] = Origin.Trim();
        block["Attributes"] = Keep(Attributes, Rules.Attributes.Select(a => a.Id));
        block["Skills"] = Keep(Skills, Rules.Skills.Select(s => s.Id));
        var abilities = new JsonArray();
        foreach (var a in Abilities.Where(a => a.Name.Trim().Length > 0))
            abilities.Add(new JsonObject { ["Name"] = a.Name.Trim(), ["Effect"] = a.Effect.Trim(), ["Uses"] = a.Uses.Trim() });
        block["Abilities"] = abilities;
        return block;
    }

    private static string Text(JsonElement row, string key) =>
        row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;

    private static Dictionary<string, int> Points(JsonElement block, string key)
    {
        var map = new Dictionary<string, int>();
        if (!block.TryGetProperty(key, out var obj) || obj.ValueKind != JsonValueKind.Object) return map;
        foreach (var entry in obj.EnumerateObject())
            if (entry.Value.ValueKind == JsonValueKind.Number) map[entry.Name] = ProgressionRules.Number(entry.Value);
        return map;
    }
}
