using System.Collections.Generic;
using System.Linq;
using MasterEvent.Models;

namespace MasterEvent.Services;

public static class TemplateSyncHelper
{
    public record SheetSyncReport(
        int StatsAdded,
        int StatsRemoved,
        int StatsRenamed,
        int CountersAdded,
        int CountersRemoved,
        int CountersRenamed,
        int ValuesRecomputed = 0)
    {
        public bool HasStructureChanges =>
            StatsAdded > 0 || StatsRemoved > 0 || StatsRenamed > 0 ||
            CountersAdded > 0 || CountersRemoved > 0 || CountersRenamed > 0;

        public bool HasChanges => HasStructureChanges || ValuesRecomputed > 0;
    }

    // Aligne la fiche avec les définitions du modèle, sans toucher à HpMax/MpMax ni aux valeurs
    public static SheetSyncReport SyncSheetWithTemplate(PlayerSheet sheet, EventTemplate template)
    {
        sheet.Stats ??= new List<StatValue>();
        sheet.Counters ??= new List<CustomCounter>();
        var report = SyncStatsAndCounters(sheet.Stats, sheet.Counters, template);
        // Fiche v2 : une stat ajoutée par le modèle prend son total d'après les règles, pas la valeur par défaut.
        if (ProgressionRules.Of(template) is { } rules)
            report = report with { ValuesRecomputed = Progression.Read(rules, sheet).ApplyTotals(sheet, sheet.Hp >= sheet.HpMax) };
        return report;
    }

    public static SheetSyncReport SyncStatsAndCounters(
        List<StatValue> stats, List<CustomCounter> counters, EventTemplate template)
    {
        var statsAdded = 0;
        var statsRenamed = 0;

        var templateStatIds = (template.StatDefinitions ?? new List<StatDefinition>())
            .Select(d => d.Id).ToHashSet();

        // 1. Retirer les stats orphelines (Id plus présent côté template)
        var statsRemoved = stats.RemoveAll(s => !templateStatIds.Contains(s.Id));

        // 2. Ajouter les nouvelles stats et renommer celles dont le nom a changé
        if (template.StatDefinitions != null)
        {
            foreach (var def in template.StatDefinitions)
            {
                var existing = stats.FirstOrDefault(s => s.Id == def.Id);
                if (existing == null)
                {
                    stats.Add(def.ToStatValue());
                    statsAdded++;
                }
                else if (existing.Name != def.Name)
                {
                    existing.Name = def.Name;
                    statsRenamed++;
                }
            }
        }

        //  Counters
        var countersAdded = 0;
        var countersRenamed = 0;

        var templateCounterIds = (template.CounterDefinitions ?? new List<CounterDefinition>())
            .Select(d => d.Id).ToHashSet();

        var countersRemoved = counters.RemoveAll(c => !templateCounterIds.Contains(c.Id));

        if (template.CounterDefinitions != null)
        {
            foreach (var def in template.CounterDefinitions)
            {
                var existing = counters.FirstOrDefault(c => c.Id == def.Id);
                if (existing == null)
                {
                    counters.Add(def.ToCounter());
                    countersAdded++;
                }
                else if (existing.Name != def.Name)
                {
                    existing.Name = def.Name;
                    countersRenamed++;
                }
            }
        }

        return new SheetSyncReport(
            statsAdded, statsRemoved, statsRenamed,
            countersAdded, countersRemoved, countersRenamed);
    }
}
