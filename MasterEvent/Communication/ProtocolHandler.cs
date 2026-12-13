using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Text.SeStringHandling;
using MasterEvent.Localization;
using MasterEvent.Models;
using MasterEvent.Services;
using MasterEvent.UI.Components;

namespace MasterEvent.Communication;

public class ProtocolHandler(SessionManager session, DiceRollOverlay diceRollOverlay, Configuration configuration, RelayClient relayClient)
{
    private static readonly TimeSpan PresenceNoticeInterval = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, DateTime> lastPresenceNotice = new(StringComparer.Ordinal);
    private bool versionMismatchShown;

    public void HandleMessage(RelayMessage msg)
    {
        switch (msg.Type)
        {
            case MessageType.Update:
                HandleUpdate(msg);
                break;
            case MessageType.Clear:
                HandleClear();
                break;
            case MessageType.RequestUpdate:
                HandleRequestUpdate();
                break;
            case MessageType.JoinConfirm:
                HandleJoinConfirm(msg);
                break;
            case MessageType.PlayerJoined:
                HandlePlayerJoined(msg);
                break;
            case MessageType.PlayerLeft:
                HandlePlayerLeft(msg);
                break;
            case MessageType.VersionMismatch:
                HandleVersionMismatch(msg);
                break;
            case MessageType.Roll:
                HandleRoll(msg);
                break;
            case MessageType.PlayerUpdate:
                HandlePlayerUpdate(msg);
                break;
            case MessageType.Promote:
                HandlePromote(msg);
                break;
            case MessageType.TemplateShare:
                HandleTemplateShare(msg);
                break;
            case MessageType.CachedState:
                HandleCachedState(msg);
                break;
            case MessageType.TurnUpdate:
                HandleTurnUpdate(msg);
                break;
            case MessageType.TurnClear:
                HandleTurnClear();
                break;
            case MessageType.StatRoll:
                HandleStatRoll(msg);
                break;
            case MessageType.PlayerStatUpdate:
                HandlePlayerStatUpdate(msg);
                break;
            case MessageType.WeatherUpdate:
                HandleWeatherUpdate(msg);
                break;
            case MessageType.TimeUpdate:
                HandleTimeUpdate(msg);
                break;
            case MessageType.AllianceKick:
                HandleAllianceKick(msg);
                break;
            case MessageType.AllianceInvite:
                HandleAllianceInvite(msg);
                break;
            case MessageType.AllianceDisband:
                HandleAllianceDisband();
                break;
            case MessageType.VersionRejected:
                HandleVersionRejected(msg);
                break;
            case MessageType.TemplateUpdated:
                HandleTemplateUpdated(msg);
                break;
            case MessageType.GmAnnouncement:
                HandleGmAnnouncement(msg);
                break;
            case MessageType.JoinRejected:
                HandleJoinRejected(msg);
                break;
            case MessageType.JoinPending:
                HandleJoinPending();
                break;
            case MessageType.JoinAdmitted:
                HandleJoinAdmitted();
                break;
            case MessageType.LobbyPending:
                HandleLobbyPending(msg);
                break;
            case MessageType.LobbyMoved:
                HandleLobbyMoved(msg);
                break;
            case MessageType.TurnEndSelf:
                HandleTurnEndSelf(msg);
                break;
            case MessageType.RollRequest:
                if (session.IsConnected) session.ReceiveRollRequest(msg);
                break;
            case MessageType.RollDecline:
                session.ReceiveRollDecline(msg);
                break;
            case MessageType.RollCancel:
                session.ReceiveRollCancel(msg);
                break;
            case MessageType.RollReveal:
                if (session.IsConnected && SessionManager.FormatRollReveal(msg) is { } reveal) Plugin.ChatGui.Print(reveal);
                break;
            case MessageType.RoomMembers:
                HandleRoomMembers(msg);
                break;
            case MessageType.HandoverPending:
                if (session.IsConnected) session.ReceiveHandoverPending(msg.TargetHash, msg.PlayerName);
                break;
            case MessageType.SceneHandover:
                ApplyMarkersFromMessage(msg);
                session.AcceptSceneHandover(msg.Npcs, msg.PlayerName);
                break;
            case MessageType.LeaderChanged:
                if (msg.PlayerHash != null) session.SetSceneLeader(msg.PlayerHash, msg.PlayerName);
                AskNewGmForState(msg.PlayerHash);
                break;
        }
    }

    /// Un joueur signale la fin de son tour. Seul le MJ traite la demande, et `ApplyTurnEndRequest`
    /// revérifie que le demandeur est bien l'acteur courant avant de rediffuser l'état.
    private void HandleTurnEndSelf(RelayMessage msg)
    {
        if (msg.PlayerHash == null) return;
        session.ApplyTurnEndRequest(msg.PlayerHash);
    }

    // Le relais a sorti le client de sa salle avant de le mettre en file ou de le refuser.
    private void HandleJoinRejected(RelayMessage msg)
    {
        session.ReleaseRoomState();
        session.IsAwaitingApproval = false;
        session.IsConnected = false;

        session.JoinRejection = msg.Reason switch
        {
            "roomLimit" => JoinRejection.RoomLimit,
            "rateLimited" => JoinRejection.RateLimited,
            "denied" => JoinRejection.Denied,
            _ => JoinRejection.Invalid,
        };
        var key = session.JoinRejection switch
        {
            JoinRejection.RoomLimit => "Chat.JoinRejectedRoomLimit",
            JoinRejection.RateLimited => "Chat.JoinRejectedRateLimited",
            JoinRejection.Denied => "Chat.JoinRejectedDenied",
            _ => "Chat.JoinRejectedInvalid",
        };

#pragma warning disable CA1508
        Plugin.Log.Warning($"[MasterEvent] Adhésion refusée par le relais : {msg.Reason ?? "?"}");
#pragma warning restore CA1508
        Plugin.ChatGui.Print(Loc.Get(key));
    }

    private void HandleJoinPending()
    {
        session.ReleaseRoomState();
        session.IsAwaitingApproval = true;
        session.IsConnected = false;
        session.JoinRejection = JoinRejection.None;
        Plugin.ChatGui.Print(Loc.Get("Chat.JoinPending"));
    }

    private void HandleJoinAdmitted()
    {
        session.IsAwaitingApproval = false;
        Plugin.ChatGui.Print(Loc.Get("Chat.JoinAdmitted"));
        session.OnRejoinRequested?.Invoke();
    }

    // Rattrapage de ce qu'on a manqué, pas des arrivées : ni chat, ni rediffusion d'état. Hors lobby,
    // la liste vient du groupe en jeu : seule la présence est à reprendre, sans quoi le MJ déjà là
    // passerait pour déconnecté aux yeux d'un joueur arrivé après lui.
    private void HandleRoomMembers(RelayMessage msg)
    {
        if (msg.Members is not { Length: > 0 } members) return;

        var added = 0;
        foreach (var member in members)
        {
            if (string.IsNullOrEmpty(member.Hash) || member.Hash == session.LocalPlayerHash) continue;

            if (session.IsLobbyMode) session.AddLobbyPlayer(member.Hash, member.Name, member.GroupId);
            session.UpdatePlayerConnection(member.Hash, true);
            added++;
        }

        if (added > 0)
            Plugin.Log.Info($"[MasterEvent] {added} membre(s) déjà présent(s) retrouvé(s) dans la salle.");
    }

    private void HandleLobbyPending(RelayMessage msg)
    {
        var incoming = msg.Pending ?? [];

        if (session.IsGm || session.IsPromoted)
        {
            string? firstNew = null;
            foreach (var member in incoming)
            {
                if (session.PendingMembers.Any(p => p.Hash == member.Hash)) continue;
                Plugin.ChatGui.Print(string.Format(Loc.Get("Chat.LobbyAccessRequest"), member.Name));
                firstNew ??= member.Name;
            }

            // Le chat défile et peut passer inaperçu en pleine scène : un toast rend la
            // demande visible tout de suite, le badge de l'onglet Groupe prenant le relais.
            // Un seul toast par lot, même si plusieurs demandes arrivent ensemble.
            if (firstNew != null)
                Plugin.ToastGui.ShowQuest(string.Format(Loc.Get("Lobby.AccessRequestToast"), firstNew));
        }

        session.PendingMembers.Clear();
        session.PendingMembers.AddRange(incoming);
    }


    private void HandleLobbyMoved(RelayMessage msg)
    {
        if (string.IsNullOrEmpty(msg.LobbyCode)) return;
        if (session.LobbyCode == msg.LobbyCode) return;

        Plugin.Log.Info($"[MasterEvent] Redirection vers le lobby {msg.LobbyCode}.");
        session.OnLobbyMoved?.Invoke(msg.LobbyCode);
    }

    // Annonce libre du MJ : affiche l'overlay rouge + ligne dans le chat.
    // Le sender ne reçoit pas son propre message (le serveur exclut l'émetteur du broadcast),
    // donc ce handler ne tourne que chez les destinataires.
    private void HandleGmAnnouncement(RelayMessage msg)
    {
        if (string.IsNullOrWhiteSpace(msg.AnnouncementText) || !session.IsConnected) return;
        session.ApplyGmAnnouncement(msg.AnnouncementText);
    }
    private void HandleTemplateUpdated(RelayMessage msg)
    {
        if (string.IsNullOrEmpty(msg.TemplateCode) || msg.TemplateVersion <= 0) return;

        var subscribed = session.FindSubscribedTemplateByCode(msg.TemplateCode);
        if (subscribed == null) return;
        if (msg.TemplateVersion <= subscribed.SourceVersion) return;

        _ = session.PullSubscribedTemplateAsync(subscribed.Name, configuration.RelayServerUrl);
    }

    private void HandleUpdate(RelayMessage msg)
    {
        if (!session.IsGm && msg.Npcs != null) session.ApplyRemoteNpcs(msg.Npcs);

        if (session.CanEdit) return;

        if (msg.Markers == null) return;
        ApplyMarkersFromMessage(msg);

        session.RemoveWithdrawnWaymarks();
        if (configuration.AutoApplyWaymarks)
            session.ApplyWaymarks();
    }

    private void HandleClear()
    {
        if (session.CanEdit) return;
        session.CurrentMarkers.ResetAll();
        session.RemoveWithdrawnWaymarks();
    }

    private void HandleRequestUpdate()
    {
        if (!session.IsGm) return;
        session.ScheduleStateBroadcast(fullState: true);
    }

    private void HandleJoinConfirm(RelayMessage msg)
    {
        var previousRoom = session.RelayRoomKey;
        session.IsConnected = true;
        session.IsAwaitingApproval = false;
        session.JoinRejection = JoinRejection.None;
        session.RejectedMinVersion = null;
        session.ConnectedPlayerCount = msg.PlayerCount;
        session.RelayRoomKey = msg.RoomKey;
        session.RoomFileToken = msg.FileToken;
        session.SceneLeaderHash = msg.LeaderHash;
        session.UpdatePlayerConnection(session.LocalPlayerHash, true);
        Plugin.Log.Info($"[MasterEvent] Joined relay room. Players: {msg.PlayerCount}");

        if (!session.IsLobbyMode && session.ExpectedRoomKey is { } expected && msg.RoomKey is { } roomKey
            && roomKey != expected && SessionManager.TryParseLobbyCode(roomKey, out var lobbyCode) && lobbyCode == roomKey)
            session.OnLobbyAdopted?.Invoke(roomKey);

        if (session.IsGm && !msg.IsLeader)
        {
            if (session.IsLobbyMode)
            {
                Plugin.Log.Info("[MasterEvent] Invité dans le lobby : le leadership reste au MJ en place.");
                session.IsGm = false;
            }
            else
            {
                Plugin.Log.Warning("[MasterEvent] Leadership refusé par le relais pour cette salle.");
            }

            Plugin.ChatGui.Print(Loc.Get("Chat.LeadershipDenied"));
        }

        // Un joueur qui change de salle repart de zéro : le MJ renvoie son état complet, mais ni la fin
        // d'un combat ni l'ambiance rendue au jeu pendant qu'on était absent. De retour dans la même
        // salle, ce que le MJ ne renvoie pas tombe un peu plus tard.
        if (!session.IsGm)
        {
            if (msg.RoomKey != null && msg.RoomKey == previousRoom) session.HoldRoomStateForRefresh();
            else session.ReleaseRoomState();
            session.SheetSyncPending = true;
        }

        // Fallback: if GM and no server cache was restored, try local cache
        if (session.IsGm && !session.CacheRestored)
        {
            var cache = session.LoadGmCache();
            if (cache != null)
            {
                session.RestoreFromCache(cache);
                session.CacheRestored = true;
                Plugin.ChatGui.Print(Loc.Get("Chat.CacheRestoredLocal"));
                Plugin.Log.Info("[MasterEvent] Session restored from local cache.");
                session.BroadcastUpdate();
            }
        }

        session.NotifyRoomJoined();
    }

    private const string UnresolvedPlayerName = "Unknown";

    private static bool IsNameUsable(string? name)
        => !string.IsNullOrWhiteSpace(name)
           && !string.Equals(name, UnresolvedPlayerName, StringComparison.Ordinal);

    private void HandlePlayerJoined(RelayMessage msg)
    {
        session.ConnectedPlayerCount = msg.PlayerCount;

        if (session.IsLobbyMode && msg.PlayerHash != null && msg.PlayerName != null)
            session.AddLobbyPlayer(msg.PlayerHash, msg.PlayerName, msg.GroupId);

        if (msg.PlayerHash != null)
            session.UpdatePlayerConnection(msg.PlayerHash, true);
        PrintPresenceNotice("Chat.PlayerJoined", msg);

        // Auto-send current state to new player
        if (session.IsGm)
        {
            if (msg.PlayerHash != null)
                session.AddPlayerToEncounter(msg.PlayerHash, msg.PlayerName);

            session.ScheduleStateBroadcast(fullState: true);
        }
    }

    private void HandlePlayerLeft(RelayMessage msg)
    {
        session.ConnectedPlayerCount = msg.PlayerCount;
        if (msg.PlayerHash != null)
            session.UpdatePlayerConnection(msg.PlayerHash, false);

        if (session.IsLobbyMode && msg.PlayerHash != null)
            session.RemoveLobbyPlayer(msg.PlayerHash);
        var key = msg.Voluntary switch
        {
            true => "Chat.PlayerLeft",
            false => "Chat.PlayerDropped",
            null => "Chat.PlayerLeft",
        };

        PrintPresenceNotice(key, msg);
    }

    private void PrintPresenceNotice(string key, RelayMessage msg)
    {
        if (!IsNameUsable(msg.PlayerName)) return;

        if (msg.PlayerHash != null)
        {
            var now = DateTime.UtcNow;
            if (lastPresenceNotice.TryGetValue(msg.PlayerHash, out var last) && now - last < PresenceNoticeInterval)
                return;
            lastPresenceNotice[msg.PlayerHash] = now;
        }

        Plugin.ChatGui.Print(string.Format(Loc.Get(key), msg.PlayerName));
    }

    // Orange de la table UIColor du jeu, au plus près de MasterEventTheme.WarningColor.
    private const ushort WarningChatColor = 32;

    private void HandleVersionMismatch(RelayMessage _)
    {
        if (versionMismatchShown) return;
        versionMismatchShown = true;

        Plugin.ChatGui.Print(new SeStringBuilder()
            .AddUiForeground(Loc.Get("Chat.VersionMismatch"), WarningChatColor)
            .Build());
    }

    private void HandleVersionRejected(RelayMessage msg)
    {
        var minVersion = msg.MinVersion ?? "?";
        session.RejectedMinVersion = minVersion;
        session.ReleaseRoomState();
        Plugin.ChatGui.PrintError(string.Format(Loc.Get("Chat.VersionRejected"), Constants.PluginVersion, minVersion));
        relayClient.SuppressReconnect = true;
        _ = relayClient.DisconnectAsync();
    }

    private void HandleRoll(RelayMessage msg)
    {
        if (session.CanEdit || msg.RollMarkerName == null) return;

        // Store roll result on the matching marker
        for (var i = 0; i < Constants.WaymarkCount; i++)
        {
            var marker = session.CurrentMarkers.Markers[i];
            if (marker.Name == msg.RollMarkerName)
            {
                marker.LastRollResult = msg.RollResult;
                marker.LastRollMax = msg.RollMax;
                break;
            }
        }

        Plugin.ChatGui.Print(string.Format(Loc.Get("Chat.Roll"), msg.RollMarkerName, msg.RollResult, msg.RollMax));
    }

    private void HandlePromote(RelayMessage msg)
    {
        if (msg.TargetHash == null) return;

        // Update player's CanEdit in party list
        var player = session.PartyMembers.FirstOrDefault(p => p.Hash == msg.TargetHash);
        // ReSharper disable once UseNullPropagation — null propagation inapplicable sur un setter
        if (player != null)
            player.CanEdit = msg.CanEdit;

        // If this promotion targets us, update local promoted state
        if (msg.TargetHash == session.LocalPlayerHash)
        {
            session.SetPromoted(msg.CanEdit);
            Plugin.ChatGui.Print(Loc.Get(msg.CanEdit ? "Chat.Promoted" : "Chat.Demoted"));
        }
    }

    private void HandleTemplateShare(RelayMessage msg)
    {
        if (session.IsGm || msg.Template == null) return;

        var alreadyActive = string.Equals(session.ActiveTemplate?.Name, msg.Template.Name,
            StringComparison.Ordinal);

        // Le MJ rediffuse son modèle à chaque arrivée : le réappliquer effacerait la fiche de chacun.
        if (alreadyActive)
        {
            session.SwitchActiveTemplate(msg.Template);
            return;
        }

        session.ApplyTemplate(msg.Template);

        // Le joueur retrouve sa fiche pour ce modèle plutôt que les valeurs par défaut.
        if (session.LoadFirstSheetFor(msg.Template.Name) == null)
            session.ReapplyLoadedSheetFor(msg.Template.Name);

        Plugin.ChatGui.Print(string.Format(Loc.Get("Chat.TemplateReceived"), msg.Template.Name));
    }

    private void HandlePlayerUpdate(RelayMessage msg)
    {
        if (session.IsGm || msg.Players == null) return;

        session.GmIsPlayer = msg.GmIsPlayer;

        var sheetUnknownToGm = false;
        foreach (var incoming in msg.Players)
        {
            var local = session.PartyMembers.FirstOrDefault(p => p.Hash == incoming.Hash);
            if (local != null)
            {
                var mine = incoming.Hash == session.LocalPlayerHash;
                var keepSheet = mine && session.TakeSheetSync(local, incoming);
                sheetUnknownToGm |= keepSheet || (mine && session.AbilitiesUnknownToGm(incoming.AbilitiesKey));
                if (!keepSheet)
                {
                    local.Hp = incoming.Hp;
                    local.HpMax = incoming.HpMax;
                    local.Mp = incoming.Mp;
                    local.MpMax = incoming.MpMax;
                    local.Counters = incoming.Counters?.Select(c => c.DeepCopy()).ToList();
                    local.Stats = incoming.Stats?.Select(s => s.DeepCopy()).ToList();
                }
                local.Shield = incoming.Shield;
                local.TempModifier = incoming.TempModifier;
                local.TempModTurns = incoming.TempModTurns;
                local.IsGm = incoming.IsGm;
                local.MoveBonus = incoming.MoveBonus;
            }
            else if (session.IsLobbyMode)
            {
                // Joueur d'un autre groupe en mode alliance : l'ajouter localement
                session.PartyMembers.Add(new PlayerData
                {
                    Hash = incoming.Hash,
                    Name = incoming.Name,
                    Hp = incoming.Hp,
                    HpMax = incoming.HpMax,
                    Mp = incoming.Mp,
                    MpMax = incoming.MpMax,
                    Shield = incoming.Shield,
                    Counters = incoming.Counters?.Select(c => c.DeepCopy()).ToList(),
                    Stats = incoming.Stats?.Select(s => s.DeepCopy()).ToList(),
                    TempModifier = incoming.TempModifier,
                    TempModTurns = incoming.TempModTurns,
                    IsGm = incoming.IsGm,
                    IsLobbyPlayer = true,
                    IsConnected = true,
                });
            }
        }

        if (sheetUnknownToGm) session.SendPlayerStatUpdate();
    }

    // Un MJ arrivé après nous ne diffuse l'état des joueurs qu'à la prochaine arrivée : sans demande,
    // il garderait nos stats par défaut jusque-là.
    private void AskNewGmForState(string? leaderHash)
    {
        if (leaderHash == null || leaderHash == session.LocalPlayerHash) return;
        if (session.IsGm || !session.IsConnected || session.LoadedSheetName == null) return;

        session.SheetSyncPending = true;
        session.RequestUpdate();
    }

    private void HandleTurnUpdate(RelayMessage msg)
    {
        // Hors salle, un message resté dans la file de l'ancienne rétablirait le combat levé.
        if (session.CanEdit || msg.TurnState == null || !session.IsConnected) return;

        session.NoteTurnUpdate();
        var wasMyTurn = session.IsLocalPlayerTurn;
        var oldState = session.CurrentTurnState;
        var oldRound = oldState?.Round ?? 0;
        var newRound = msg.TurnState.Round;

        // Detect newly checked participant → announce next unchecked
        List<string>? nextNames = null;
        if (oldState != null && newRound == oldRound
            && oldState.Entries.Count == msg.TurnState.Entries.Count)
        {
            // Détection "quelqu'un vient d'agir" résolu au niveau bloc (groupe ou solo).
            // On compare le HasActed résolu (via group) entre ancien et nouvel état, par identifiant stable.
            var someoneJustActed = false;
            foreach (var newEntry in msg.TurnState.Entries)
            {
                var oldEntry = FindMatchingEntry(oldState, newEntry);
                if (oldEntry == null) continue;
                var oldActed = oldState.HasEntryActed(oldEntry);
                var newActed = msg.TurnState.HasEntryActed(newEntry);
                if (!oldActed && newActed)
                {
                    someoneJustActed = true;
                    break;
                }
            }

            if (someoneJustActed)
                nextNames = SessionManager.GetNextBlockNames(msg.TurnState);
        }

        session.CurrentTurnState = msg.TurnState.DeepCopy();

        // Le tour qui s'ouvre pour soi, premier bloc d'une manche ou d'un combat compris, n'a qu'un
        // toast : celui qui s'adresse au joueur, pas celui qui le nomme.
        var myTurnStarts = !wasMyTurn && session.IsLocalPlayerTurn;
        if (myTurnStarts)
            SessionManager.ShowYourTurnToast();
        else if (nextNames is { Count: > 0 })
            SessionManager.ShowTurnToast(SessionManager.FormatNameList(nextNames));
        else if (nextNames != null)
            SessionManager.ShowRoundEndToast(newRound);

        if (oldState == null && msg.TurnState is { IsActive: true })
            SessionManager.PrintInitiativeOrder(msg.TurnState);
        if (newRound > oldRound && oldRound > 0)
            session.ShowRoundToast(newRound);
    }

    private void HandleTurnClear()
    {
        if (session.CanEdit) return;
        session.NoteTurnUpdate();
        session.CurrentTurnState = null;
    }

    private static TurnEntry? FindMatchingEntry(TurnState state, TurnEntry target)
    {
        if (target.PlayerHash != null)
            return state.Entries.FirstOrDefault(e => e.PlayerHash == target.PlayerHash);
        if (target.WaymarkIndex.HasValue)
            return state.Entries.FirstOrDefault(e => e.WaymarkIndex == target.WaymarkIndex);
        return state.Entries.FirstOrDefault(e => e.Name == target.Name);
    }

    private void HandleStatRoll(RelayMessage msg)
    {
        if (msg.RollMarkerName == null) return;

        session.NoteRollAnswered(msg);

        if (msg.RollKeep != null)
        {
            HandleFreeRoll(msg, msg.RollMarkerName);
            return;
        }

        // Ajouter à l'historique
        var rolls = msg.RollDice is { Length: > 1 } ? msg.RollDice : null;
        // Modifier additionne stat et bonus, comme un jet fait sur place.
        var result = new DiceResult
        {
            RollerName = msg.RollMarkerName,
            RollerHash = msg.RollerHash,
            StatName = msg.StatName,
            RawRoll = msg.RollResult,
            Modifier = msg.RollModifier + msg.RollTempModifier,
            StatModifier = msg.StatName != null ? msg.RollModifier : null,
            TempModifier = msg.RollTempModifier != 0 ? msg.RollTempModifier : null,
            Total = msg.RollTotal,
            DiceMax = msg.RollMax,
            Target = msg.RollTarget,
            Success = msg.RollSuccess,
            IndividualRolls = rolls,
            Edge = RollEdge.Normalize(msg.RollEdge),
            EdgeRolls = msg.RollEdgeDice,
        };
        session.AddRollToHistory(result);
        session.NoteOwnRoll(result, configuration.ShowDiceAnimation ? diceRollOverlay : null);

        var rollMarkerName = msg.RollMarkerName;
        var rollTotal = msg.RollTotal;
        var rollMax = msg.RollMax;
        var chatMsg = SessionManager.WithEdge(BuildStatRollChat(msg, rollMarkerName, rolls), msg.RollEdge, msg.RollEdgeDice);

        // Mise à jour du marqueur (immédiate ou différée selon l'animation)
        void UpdateMarkerResult()
        {
            for (var i = 0; i < Constants.WaymarkCount; i++)
            {
                var marker = session.CurrentMarkers.Markers[i];
                if (marker.Name == rollMarkerName)
                {
                    marker.LastRollResult = rollTotal;
                    marker.LastRollMax = rollMax;
                    break;
                }
            }
        }

        if (configuration.ShowDiceAnimation)
        {
            // Mode seuil : le total est le dé brut, pas de modificateurs à animer.
            var targetMode = msg.RollTarget != null && msg.RollTotal == msg.RollResult;
            diceRollOverlay.Show(msg.RollMarkerName, msg.RollTotal, msg.RollMax, msg.RollResult,
                targetMode ? 0 : msg.RollModifier, targetMode ? 0 : msg.RollTempModifier, msg.StatName, rolls,
                session.ActiveTemplate?.CriticalSuccessThreshold ?? 0,
                session.ActiveTemplate?.CriticalFailureThreshold ?? 0,
                session.ActiveTemplate?.RollLowerIsBetter ?? false,
                msg.RollTarget, msg.RollSuccess, msg.RollEdgeDice);
            diceRollOverlay.DeferAction(UpdateMarkerResult);
            diceRollOverlay.DeferChatMessage(chatMsg);
        }
        else
        {
            UpdateMarkerResult();
            Plugin.ChatGui.Print(chatMsg);
        }
    }

    private void HandleFreeRoll(RelayMessage msg, string name)
    {
        var result = new DiceResult
        {
            RollerName = name,
            RollerHash = msg.RollerHash,
            RawRoll = msg.RollResult,
            Modifier = msg.RollTempModifier,
            TempModifier = msg.RollTempModifier != 0 ? msg.RollTempModifier : null,
            Total = msg.RollTotal,
            DiceMax = msg.RollMax,
            IndividualRolls = msg.RollDice,
            DiceFormula = msg.DiceFormula ?? $"{msg.RollDice?.Length ?? 1}d{msg.RollMax}",
            Keep = DiceKeep.Normalize(msg.RollKeep),
        };
        session.AddRollToHistory(result);
        session.NoteOwnRoll(result, configuration.ShowDiceAnimation ? diceRollOverlay : null);

        var chatMsg = SessionManager.FormatFreeRollChat(result);
        if (configuration.ShowDiceAnimation)
        {
            diceRollOverlay.ShowFree(result);
            diceRollOverlay.DeferChatMessage(chatMsg);
        }
        else
        {
            Plugin.ChatGui.Print(chatMsg);
        }
    }

    private static string BuildStatRollChat(RelayMessage msg, string name, int[]? rolls)
    {
        var totalMod = msg.RollModifier + msg.RollTempModifier;
        var modifierStr = totalMod >= 0 ? $"+{totalMod}" : totalMod.ToString();
        var breakdown = rolls != null ? string.Join(" + ", rolls.Length > 6 ? rolls[..5].Append(0).ToArray() : rolls).Replace(" + 0", " + ...") : "";

        if (msg is { RollTarget: { } target, RollSuccess: { } success })
        {
            var chatMsg = SessionManager.FormatThresholdChat(name, msg.RollResult,
                msg.RollMax, modifierStr, msg.RollTotal, msg.StatName, target, success);
            return breakdown.Length > 0 ? $"{chatMsg} {breakdown}" : chatMsg;
        }

        if (msg.StatName != null)
        {
            return breakdown.Length > 0
                ? string.Format(Loc.Get("Chat.StatRollMulti"), name, msg.RollResult, msg.RollMax, modifierStr, msg.RollTotal, msg.StatName, breakdown)
                : string.Format(Loc.Get("Chat.StatRoll"), name, msg.RollResult, msg.RollMax, modifierStr, msg.RollTotal, msg.StatName);
        }

        return breakdown.Length > 0
            ? string.Format(Loc.Get("Chat.RollMulti"), name, msg.RollResult, msg.RollMax, breakdown)
            : string.Format(Loc.Get("Chat.Roll"), name, msg.RollTotal, msg.RollMax);
    }

    private void HandlePlayerStatUpdate(RelayMessage msg)
    {
        // Seul le DM traite les mises à jour de stats des joueurs
        if (!session.IsGm || msg.PlayerHash == null) return;

        var player = session.PartyMembers.FirstOrDefault(p => p.Hash == msg.PlayerHash);
        if (player == null) return;

        // Appliquer PV / PE depuis la fiche du joueur
        if (msg.HpMax is > 0)
        {
            player.HpMax = msg.HpMax.Value;
            player.Hp = msg.Hp ?? player.Hp;
            if (player.Hp > player.HpMax) player.Hp = player.HpMax;
        }
        if (msg.MpMax is > 0)
        {
            player.MpMax = msg.MpMax.Value;
            player.Mp = msg.Mp ?? player.Mp;
            if (player.Mp > player.MpMax) player.Mp = player.MpMax;
        }


        if (msg.MoveMax is { } moveMax)
        {
            player.MoveMax = moveMax;
            player.MoveLeft = msg.MoveLeft ?? 0f;
        }

        // Appliquer les stats
        if (msg.Stats != null)
            player.Stats = msg.Stats.Select(s => s.DeepCopy()).ToList();

        // Appliquer les compteurs
        if (msg.Counters != null)
            player.Counters = msg.Counters.Select(c => c.DeepCopy()).ToList();

        // Absentes d'un envoi de déplacement ou d'un plugin plus ancien : on garde les précédentes.
        if (msg.Abilities != null)
            player.Abilities = SharedAbility.Clean(msg.Abilities);

        session.BroadcastPlayerUpdate();
    }

    private void HandleCachedState(RelayMessage msg)
    {
        if (!session.IsGm) return;

        // Les PNJ sont restaurés avant le test sur les marqueurs : une session dont seuls des
        // PNJ étaient posés a un cache sans marqueurs, et sortir ici les aurait perdus.
        session.RestoreCachedNpcs(msg.Npcs);

        if (msg.Markers == null) return;
        ApplyMarkersFromMessage(msg);

        // Le cache du relais garde les dernières règles diffusées, parfois reçues d'un autre MJ :
        // celles de notre modèle actif l'emportent, et la salle les reçoit.
        if (session.RealignRulesWithTemplate()) session.BroadcastUpdate();

        session.CacheRestored = true;
        Plugin.ChatGui.Print(Loc.Get("Chat.CacheRestoredServer"));
        Plugin.Log.Info("[MasterEvent] Session restored from server cache.");
    }

    private void ApplyMarkersFromMessage(RelayMessage msg)
    {
        if (msg.Markers == null) return;

        for (var i = 0; i < msg.Markers.Length && i < Constants.WaymarkCount; i++)
        {
            var src = msg.Markers[i];
            var dst = session.CurrentMarkers.Markers[i];
            dst.CopyFrom(src);
        }

        if (msg.HpMode != null && Enum.TryParse<HpMode>(msg.HpMode, out var hpMode))
            session.HpMode = hpMode;
        if (msg.MpMode != null && Enum.TryParse<HpMode>(msg.MpMode, out var mpMode))
            session.MpMode = mpMode;
        session.ShowMpBar = msg.ShowMpBar;
        session.ShowShield = msg.ShowShield;
    }

    private void HandleWeatherUpdate(RelayMessage msg)
    {
        // Hors salle, un message resté dans la file de l'ancienne rétablirait l'ambiance levée.
        if (session.CanEdit || !session.IsConnected) return;
        session.NoteWeatherRefreshed();

        if (msg.WeatherId == 0)
        {
            session.ApplyWeather(0, received: true);
            session.CurrentWeatherName = null;
            Plugin.ChatGui.Print(Loc.Get("Chat.WeatherReset"));
            return;
        }

        var changed = session.CurrentWeatherId != msg.WeatherId;
        session.ApplyWeather(msg.WeatherId, received: true);
        session.CurrentWeatherName = msg.WeatherName;
        if (!changed) return;

        var weatherName = msg.WeatherName ?? msg.WeatherId.ToString();
        Plugin.ChatGui.Print(string.Format(Loc.Get("Chat.WeatherApplied"), weatherName));
        // Le conflit se joue sur la machine du joueur : c'est là qu'il faut l'avertir.
        Plugin.PluginConflicts.NotifyWeatherConflict();
    }

    private void HandleTimeUpdate(RelayMessage msg)
    {
        if (session.CanEdit || !session.IsConnected) return;
        session.NoteTimeRefreshed();

        // Champ absent = retour à l'heure du jeu ; 0 reste une heure valide (minuit).
        if (msg.EorzeaTime is not { } eorzeaSeconds)
        {
            session.ClearTime();
            Plugin.ChatGui.Print(Loc.Get("Chat.TimeReset"));
            return;
        }

        var changed = session.CurrentEorzeaTime != eorzeaSeconds;
        session.ApplyTime(eorzeaSeconds, received: true);
        if (!changed) return;

        var hour = WeatherService.SecondsToHour(eorzeaSeconds);
        Plugin.ChatGui.Print(string.Format(Loc.Get("Chat.TimeApplied"), $"{hour:00}:00"));
        Plugin.PluginConflicts.NotifyWeatherConflict();
    }

    private void HandleAllianceKick(RelayMessage msg)
    {
        // Le joueur kické vérifie si c'est lui qui est ciblé
        if (msg.TargetHash == null || msg.TargetHash != session.LocalPlayerHash) return;

        Plugin.ChatGui.Print(Loc.Get("Chat.AllianceKicked"));
        session.OnAllianceKicked?.Invoke();
    }

    private void HandleAllianceInvite(RelayMessage msg)
    {
        // Ignorer si déjà en mode alliance ou si le code est manquant
        if (session.IsLobbyMode || string.IsNullOrEmpty(msg.AllianceCode)) return;

        Plugin.ChatGui.Print(string.Format(Loc.Get("Chat.AllianceInvite"), msg.AllianceCode));
        session.OnAllianceInvite?.Invoke(msg.AllianceCode);
    }

    private void HandleAllianceDisband()
    {
        // Ignorer si pas en mode alliance ou si on est le GM
        if (!session.IsLobbyMode || session.IsGm) return;

        Plugin.ChatGui.Print(Loc.Get("Chat.AllianceDisband"));
        session.OnAllianceDisband?.Invoke();
    }
}
