using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using MasterEvent.Models;

namespace MasterEvent.Communication;

public class RelayMessage
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("partyId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PartyId { get; set; }

    [JsonPropertyName("playerName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PlayerName { get; set; }

    [JsonPropertyName("playerHash")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PlayerHash { get; set; }

    [JsonPropertyName("isLeader")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsLeader { get; set; }

    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; set; }

    [JsonPropertyName("markers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MarkerData[]? Markers { get; set; }

    [JsonPropertyName("playerCount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PlayerCount { get; set; }

    [JsonPropertyName("roomKey")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RoomKey { get; set; }

    [JsonPropertyName("fileToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FileToken { get; set; }

    [JsonPropertyName("rollMarkerName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RollMarkerName { get; set; }

    [JsonPropertyName("rollResult")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RollResult { get; set; }

    [JsonPropertyName("rollMax")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RollMax { get; set; }

    [JsonPropertyName("players")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PlayerData[]? Players { get; set; }

    [JsonPropertyName("targetHash")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TargetHash { get; set; }

    [JsonPropertyName("canEdit")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanEdit { get; set; }

    [JsonPropertyName("showMpBar")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ShowMpBar { get; set; }

    [JsonPropertyName("showShield")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ShowShield { get; set; }

    [JsonPropertyName("hpMode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HpMode { get; set; }

    [JsonPropertyName("mpMode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MpMode { get; set; }

    [JsonPropertyName("template")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EventTemplate? Template { get; set; }

    [JsonPropertyName("gmIsPlayer")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool GmIsPlayer { get; set; }

    [JsonPropertyName("turnState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TurnState? TurnState { get; set; }

    [JsonPropertyName("statName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StatName { get; set; }

    [JsonPropertyName("statId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StatId { get; set; }

    [JsonPropertyName("rollModifier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RollModifier { get; set; }

    [JsonPropertyName("rollTempModifier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RollTempModifier { get; set; }

    [JsonPropertyName("rollTotal")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int RollTotal { get; set; }

    [JsonPropertyName("rollerHash")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RollerHash { get; set; }

    [JsonPropertyName("diceFormula")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DiceFormula { get; set; }

    [JsonPropertyName("rollDice")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? RollDice { get; set; }

    [JsonPropertyName("rollHistory")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DiceResult[]? RollHistory { get; set; }

    [JsonPropertyName("stats")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StatValue[]? Stats { get; set; }

    [JsonPropertyName("hp")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Hp { get; set; }

    [JsonPropertyName("hpMax")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? HpMax { get; set; }

    [JsonPropertyName("mp")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Mp { get; set; }

    [JsonPropertyName("mpMax")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MpMax { get; set; }

    [JsonPropertyName("counters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CustomCounter[]? Counters { get; set; }

    [JsonPropertyName("abilities")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SharedAbility[]? Abilities { get; set; }

    [JsonPropertyName("weatherId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte WeatherId { get; set; }

    [JsonPropertyName("weatherName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WeatherName { get; set; }

    [JsonPropertyName("eorzeaTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public uint? EorzeaTime { get; set; }

    [JsonPropertyName("groupId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GroupId { get; set; }

    [JsonPropertyName("allianceCode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AllianceCode { get; set; }

    [JsonPropertyName("minVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MinVersion { get; set; }

    [JsonPropertyName("leaderToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LeaderToken { get; set; }

    [JsonPropertyName("leaderHash")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LeaderHash { get; set; }

    [JsonPropertyName("templateCode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TemplateCode { get; set; }

    [JsonPropertyName("templateVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int TemplateVersion { get; set; }

    [JsonPropertyName("templateName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TemplateName { get; set; }

    [JsonPropertyName("announcementText")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AnnouncementText { get; set; }

    [JsonPropertyName("npcs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NpcSyncData[]? Npcs { get; set; }

    [JsonPropertyName("protocol")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Protocol { get; set; }

    [JsonPropertyName("lobbyCode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LobbyCode { get; set; }

    [JsonPropertyName("roster")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Roster { get; set; }

    [JsonPropertyName("pending")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PendingMember[]? Pending { get; set; }

    [JsonPropertyName("members")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PendingMember[]? Members { get; set; }

    [JsonPropertyName("reason")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; set; }

    [JsonPropertyName("moveLeft")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? MoveLeft { get; set; }

    [JsonPropertyName("moveMax")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? MoveMax { get; set; }

    [JsonPropertyName("voluntary")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Voluntary { get; set; }

    [JsonPropertyName("rollTarget")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RollTarget { get; set; }

    [JsonPropertyName("rollSuccess")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? RollSuccess { get; set; }

    // Jet libre seulement. Son bonus voyage dans rollTempModifier.
    [JsonPropertyName("rollKeep")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RollKeep { get; set; }

    // Relie une réponse (statRoll, rollDecline) à la demande du MJ, et rollCancel à ce qu'il retire.
    [JsonPropertyName("requestId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RequestId { get; set; }

    // Demande de groupe : un rollRequest par joueur, tous du même requestId.
    [JsonPropertyName("requestCount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RequestCount { get; set; }

    [JsonPropertyName("rollEdge")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RollEdge { get; set; }

    // Les deux jets d'un avantage. Hors de rollDice, qu'une 3.0.3 lirait comme des dés à additionner.
    [JsonPropertyName("rollEdgeDice")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? RollEdgeDice { get; set; }

    [JsonPropertyName("rollBonus")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RollBonus { get; set; }

    public string Serialize() => JsonSerializer.Serialize(this);

    public static RelayMessage? Deserialize(string json)
    {
        try { return JsonSerializer.Deserialize<RelayMessage>(json); }
        catch (Exception ex)
        {
            Plugin.Log.Debug($"[MasterEvent] Failed to deserialize relay message: {ex.Message}");
            return null;
        }
    }
}
