using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Dalamud.Game.Command;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using MasterEvent.Communication;
using MasterEvent.Localization;
using MasterEvent.Models;
using MasterEvent.Services;
using MasterEvent.Services.Npc;
using MasterEvent.Services.Remote;
using MasterEvent.UI;
using MasterEvent.UI.Components;

namespace MasterEvent;

public sealed class Plugin : IDalamudPlugin
{
    private static IDalamudPluginInterface pluginInterface = null!;
    private static IChatGui chatGuiStatic = null!;
    private static IPluginLog logStatic = null!;
    private readonly ICommandManager commandManager;
    private readonly IChatGui chatGui;
    internal static IObjectTable ObjectTable { get; private set; } = null!;
    internal static IPartyList PartyList { get; private set; } = null!;
    internal static ICondition Condition { get; private set; } = null!;
    internal static IPluginLog Log => logStatic;
    internal static IFramework Framework { get; private set; } = null!;
    internal static ITextureProvider TextureProvider { get; private set; } = null!;
    internal static IToastGui ToastGui { get; private set; } = null!;
    internal static IClientState ClientState { get; private set; } = null!;
    internal static IDataManager DataManager { get; private set; } = null!;
    internal static IGameGui GameGui { get; private set; } = null!;
    internal static INotificationManager NotificationManager { get; private set; } = null!;
    internal static ITargetManager TargetManager { get; private set; } = null!;
    internal static PluginConflictService PluginConflicts { get; private set; } = null!;

    internal static IDalamudPluginInterface PluginInterface => pluginInterface;
    internal static IChatGui ChatGui => chatGuiStatic;
    internal static IFontHandle? CustomIconFont { get; private set; }
    internal static IFontHandle? LargeFont { get; private set; }
    internal static IFontHandle? LargeIconFont { get; private set; }


    internal static FileDialogManager FileDialogManager { get; } = new();

    public Configuration Configuration { get; init; }
    public readonly WindowSystem WindowSystem = new("MasterEvent");

    private readonly IPlayerState playerState;
    private readonly SessionManager sessionManager;
    private readonly PartyWatcher partyWatcher;
    private readonly RelayClient relayClient;
    private readonly ProtocolHandler protocolHandler;
    private readonly GmWindow gmWindow;
    private readonly PlayerWindow playerWindow;
    private readonly RgpdConsentWindow rgpdConsentWindow;
    private readonly TestBuildWarningWindow testBuildWarningWindow;
    private readonly ChangelogWindow changelogWindow;
    private readonly SetupAssistantWindow setupAssistantWindow;
    private readonly RoundAnnouncementOverlay roundAnnouncementOverlay;
    private readonly RollRequestPopup rollRequestPopup;
    private readonly DiceRollOverlay diceRollOverlay;
    private readonly TacticalOverlay tacticalOverlay;
    private readonly PlayerToggleButton playerToggleButton;
    private readonly NpcManager npcManager;
    private readonly NpcSyncCoordinator npcSyncCoordinator;
    private readonly NpcModService npcModService;
    private readonly API.Glamourer glamourerBridge;
    private readonly API.Penumbra penumbraBridge;
    private readonly TacticalCameraService tacticalCameraService;
    private readonly CombatNamePlateService combatNamePlateService;
    private readonly PlayDeadService playDeadService;
    private readonly CloudSyncService cloudSyncService;
    private readonly NotesStore notesStore;
    private readonly GmRemoteBridge remoteBridge;
    private readonly PlayerRemoteBridge playerRemoteBridge;
    private readonly NotesWindow notesWindow;
    private readonly PlayerSheetWindows playerSheetWindows;
    private readonly UmbraProfileIpc umbraProfiles;
    private readonly UmbraPortraitCache umbraPortraits;
    private readonly MasterEventIpcProvider ipcProvider;
    private readonly PartyContextMenu partyContextMenu;
    private readonly RollRequestWindow rollRequestWindow;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IClientState clientState,
        IPlayerState playerState,
        IPartyList partyList,
        ICondition condition,
        IChatGui chatGui,
        IPluginLog pluginLog,
        IFramework framework,
        ITextureProvider textureProvider,
        IToastGui toastGui,
        IObjectTable objectTable,
        IDataManager dataManager,
        ISigScanner sigScanner,
        IGameInteropProvider gameInterop,
        IGameGui gameGui,
        INamePlateGui namePlateGui,
        IContextMenu contextMenu,
        INotificationManager notificationManager,
        ITargetManager targetManager)
    {
        TargetManager = targetManager;
        Plugin.pluginInterface = pluginInterface;
        Plugin.chatGuiStatic = chatGui;
        Plugin.logStatic = pluginLog;
        ClientState = clientState;
        DataManager = dataManager;
        TextureProvider = textureProvider;
        ToastGui = toastGui;
        GameGui = gameGui;
        NotificationManager = notificationManager;
        PluginConflicts = new PluginConflictService(pluginInterface);
        this.commandManager = commandManager;
        this.chatGui = chatGui;
        this.playerState = playerState;
        ObjectTable = objectTable;
        PartyList = partyList;
        Condition = condition;
        Framework = framework;

        Configuration = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        if (Configuration.Migrate()) Configuration.Save();

        MasterEventTheme.AttachConfiguration(Configuration);
        MasterEventTheme.Backdrop = new BackdropBlur(pluginInterface.UiBuilder);
        Loc.Initialize(Configuration.UiLanguage);
        if (!string.Equals(Configuration.UiLanguage, Loc.CurrentLanguage, StringComparison.OrdinalIgnoreCase))
        {
            Configuration.UiLanguage = Loc.CurrentLanguage;
            Configuration.Save();
        }

        sessionManager = new SessionManager(pluginInterface.GetPluginConfigDirectory())
        {
            GmIsPlayer = Configuration.GmIsPlayer,
            ShowDiceAnimation = Configuration.ShowDiceAnimation,
            DiceAnimationSpeed = Configuration.DiceAnimationSpeed,
        };


        LoadActiveTemplate();

        notesStore = new NotesStore(pluginInterface.GetPluginConfigDirectory());
        cloudSyncService = new CloudSyncService(Configuration, pluginInterface.GetPluginConfigDirectory(), notesStore);
        sessionManager.CloudSync = cloudSyncService;
        cloudSyncService.TemplatesReceived = names => _ = Framework.RunOnFrameworkThread(() =>
        {
            foreach (var name in names) sessionManager.ApplyTemplateFromVault(name);
        });
        notesStore.OnFlushed = () => cloudSyncService.QueueNotePush();

        diceRollOverlay = new DiceRollOverlay();
        relayClient = new RelayClient();
        protocolHandler = new ProtocolHandler(sessionManager, diceRollOverlay, Configuration, relayClient);
        sessionManager.SetRelayClient(relayClient);
        sessionManager.SetWeatherService(new WeatherService(sigScanner, gameInterop));

        relayClient.OnMessageReceived += protocolHandler.HandleMessage;
        relayClient.OnConnected += OnRelayConnected;
        relayClient.OnDisconnected += OnRelayDisconnected;

        partyWatcher = new PartyWatcher(partyList, playerState, framework, condition);

        var npcSpawnGuard = new NpcSpawnGuard(condition, clientState);
        npcManager = new NpcManager(npcSpawnGuard, clientState, condition, framework, pluginLog);
        npcSyncCoordinator = new NpcSyncCoordinator(npcManager, clientState, pluginLog,
            () => sessionManager.BroadcastUpdate());
        sessionManager.NpcSyncProvider = npcSyncCoordinator.BuildPayload;

        glamourerBridge = new API.Glamourer(pluginInterface, pluginLog);
        penumbraBridge = new API.Penumbra(pluginInterface, pluginLog);
        npcModService = new NpcModService(Configuration, npcManager,
            new NpcModStore(pluginInterface.GetPluginConfigDirectory()),
            new NpcModTransfer(Configuration, sessionManager),
            glamourerBridge, penumbraBridge, new API.CustomizePlus(pluginInterface, pluginLog), framework, pluginLog);
        npcSyncCoordinator.ModService = npcModService;

        sessionManager.NpcParticipantProvider = () => npcManager.Instances
            .Where(n => !n.IsReplicated && n.IsAlive)
            .Select(n => (n.NetworkId.ToString("N"), n.DisplayName, n.Stats))
            .ToList();
        sessionManager.NpcTemplateApplier = template =>
        {
            foreach (var npc in npcManager.Instances.Where(n => !n.IsReplicated))
            {
                npc.Stats ??= [];
                npc.Counters ??= [];
                TemplateSyncHelper.SyncStatsAndCounters(npc.Stats, npc.Counters, template);
            }
        };

        // Les PNJ moddés importés avant l'adhésion à une room sont publiés dès qu'elle est confirmée.
        sessionManager.RoomJoined += OnRoomJoinedPublishMods;

        // Charger une fiche active son modèle : on en retient le nom pour le prochain démarrage.
        sessionManager.ActiveTemplateFollowed = name =>
        {
            Configuration.SetActiveTemplateName(name);
            Configuration.Save();
        };

        sessionManager.OnRemoteNpcSync = npcSyncCoordinator.ApplyRemote;
        sessionManager.OnCachedNpcRestore = npcSyncCoordinator.RestoreOwned;

        var sceneActions = new SceneActions(sessionManager, npcManager);

        remoteBridge = new GmRemoteBridge(
            new GmSnapshotBuilder(sessionManager, npcManager, () => instanceSuppressed), notesStore,
            () => Configuration.RemoteViewHidePrivate, new RemoteCommandRunner(sessionManager, sceneActions));

        gmWindow = new GmWindow(sessionManager, sceneActions, Configuration, new GmWindowCallbacks
        {
            OnConsentRevoked = OnConsentRevoked,
            OnDebugDisabled = OnDebugDisabled,
            OnEnableAlliance = EnableLobby,
            OnDisableAlliance = DisableLobby,
            OnJoinLobby = JoinLobbyFromUser,
        });
        gmWindow.RemoteBridge = remoteBridge;
        gmWindow.SetNpcManager(npcManager);
        gmWindow.SetNpcModService(npcModService);
        gmWindow.SetNpcPresetStore(new NpcPresetStore(pluginInterface.GetPluginConfigDirectory()));
        playerWindow = new PlayerWindow(sessionManager, Configuration, npcManager,
            () => partyWatcher.InParty, () => instanceSuppressed, new PlayerWindowCallbacks
            {
                OnJoinAlliance = JoinLobbyFromUser,
                OnLeaveAlliance = LeaveLobby,
                OnReconnect = ConnectToRelay,
                OpenSheets = gmWindow.OpenSheets,
                OpenSettings = gmWindow.OpenSettings,
                ToggleMainWindow = ToggleMainWindow,
            });
        playerRemoteBridge = new PlayerRemoteBridge(
            new PlayerSnapshotBuilder(sessionManager, npcManager, () => partyWatcher.InParty, () => instanceSuppressed,
                () => Configuration.IsRgpdConsentValid),
            new PlayerCommandRunner(sessionManager, () => partyWatcher.InParty, () => instanceSuppressed));
        playerWindow.RemoteBridge = playerRemoteBridge;
        gmWindow.PlayerWindowRef = playerWindow;
        gmWindow.OpenPlayerView = () =>
        {
            playerWindow.ShowNow();
            playerWindow.BringToFront();
        };

        notesWindow = new NotesWindow(notesStore, Configuration);
        gmWindow.NotesWindowRef = notesWindow;

        playerToggleButton = new PlayerToggleButton(Configuration)
        {
            PlayerWindowRef = playerWindow,
            NotesWindowRef = notesWindow,
            OnToggleMainWindow = ToggleMainWindow,
            IsInSession = () => partyWatcher.InParty || sessionManager.IsLobbyMode,
        };
        rgpdConsentWindow = new RgpdConsentWindow(Configuration, OnConsentGiven);
        setupAssistantWindow = new SetupAssistantWindow(sessionManager, Configuration, playerState, () =>
        {
            Configuration.SetupCompleted = true;
            Configuration.Save();
            if (!Configuration.IsRgpdConsentValid)
                rgpdConsentWindow.ShowNow();
            else
                gmWindow.IsOpen = true;
        }, () =>
        {
            // L'assistant s'ouvre en jeu, après la connexion discrète qu'il bloquait : l'accord la relance.
            // La fenêtre RGPD, ouverte entre-temps par une invitation, n'a plus rien à demander.
            rgpdConsentWindow.IsOpen = false;
            OnConsentGiven();
        });
        gmWindow.SetupAssistantRef = setupAssistantWindow;
        roundAnnouncementOverlay = new RoundAnnouncementOverlay();
        rollRequestPopup = new RollRequestPopup(sessionManager, () => playerWindow.IsShowing);
        sessionManager.SetRoundOverlay(roundAnnouncementOverlay);
        sessionManager.SetDiceRollOverlay(diceRollOverlay);
        tacticalOverlay = new TacticalOverlay(sessionManager, Configuration)
        {
            MovementTracker = movementTracker,
            // Fonctionne des deux côtés : l'exemplaire du MJ comme la réplique locale d'un
            // joueur portent le même NetworkId.
            NpcPositionResolver = npcId => Guid.TryParse(npcId, out var id)
                ? npcManager.FindByNetworkId(id)?.GetPosition()
                : null,

            // La fiche entière plutôt que ses champs un à un : un champ ajouté à
            // IVitalEntity n'oblige plus à repasser ici.
            NpcEntityResolver = npcId => Guid.TryParse(npcId, out var id)
                ? npcManager.FindByNetworkId(id)
                : null,
        };
        tacticalCameraService = new TacticalCameraService(Configuration, sessionManager, sigScanner, gameInterop);
        combatNamePlateService = new CombatNamePlateService(Configuration, sessionManager, namePlateGui);
        playDeadService = new PlayDeadService(Configuration, sessionManager);

        WindowSystem.AddWindow(gmWindow);
        WindowSystem.AddWindow(playerWindow);
        WindowSystem.AddWindow(notesWindow);
        WindowSystem.AddWindow(rgpdConsentWindow);
        testBuildWarningWindow = new TestBuildWarningWindow(Configuration, pluginInterface);
        WindowSystem.AddWindow(testBuildWarningWindow);
        changelogWindow = new ChangelogWindow(new ChangelogService(), Configuration);
        WindowSystem.AddWindow(changelogWindow);
        gmWindow.ChangelogWindowRef = changelogWindow;

        umbraProfiles = new UmbraProfileIpc(pluginInterface);
        umbraPortraits = new UmbraPortraitCache(umbraProfiles);
        remoteBridge.Portraits = umbraPortraits;
        playerRemoteBridge.Portraits = umbraPortraits;
        gmWindow.UmbraPortraits = umbraPortraits;
        tacticalOverlay.UmbraPortraits = umbraPortraits;
        playerWindow.UmbraPortraits = umbraPortraits;
        playerSheetWindows = new PlayerSheetWindows(WindowSystem, sessionManager, umbraProfiles, umbraPortraits);
        playerWindow.OpenPlayerSheet = player =>
            playerSheetWindows.Show(player, UmbraPortraitCache.ResolveObjectId(player.Name));
        rollRequestWindow = new RollRequestWindow(sessionManager, sceneActions);
        WindowSystem.AddWindow(rollRequestWindow);
        gmWindow.RollRequestWindowRef = rollRequestWindow;
        partyContextMenu = new PartyContextMenu(contextMenu, sessionManager, umbraProfiles,
            playerSheetWindows.Show, rollRequestWindow.Open);
        ipcProvider = new MasterEventIpcProvider(pluginInterface, id => partyContextMenu.HandlesSheetFor(id));
        WindowSystem.AddWindow(setupAssistantWindow);

        partyWatcher.OnPartyJoined += OnPartyJoined;
        partyWatcher.OnPartyLeft += OnPartyLeft;
        partyWatcher.OnLeaderChanged += OnLeaderChanged;
        partyWatcher.OnMembersChanged += OnMembersChanged;
        partyWatcher.OnAllianceChanged += OnAllianceChanged;
        partyWatcher.OnRecruitingChanged += OnRecruitingChanged;
        sessionManager.OnPromotionChanged += OnPromotionChanged;
        sessionManager.OnAllianceKicked = () => LeaveLobby();
        sessionManager.OnAllianceInvite = code => JoinLobby(code);
        sessionManager.OnAllianceDisband = () => LeaveLobby();
        sessionManager.OnRejoinRequested = SwitchRoom;
        sessionManager.OnLobbyMoved = code => JoinLobby(code);
        sessionManager.OnLobbyAdopted = AdoptLobby;
        sessionManager.OnSceneLeaderChanged = OnSceneLeaderChanged;
        sessionManager.OnHandoverPending = ClaimHandoverIfSuccessor;
        sessionManager.OnSceneNpcsHandedOver = npcSyncCoordinator.AdoptHandover;
        condition.ConditionChange += OnConditionChange;

        instanceSuppressed = condition[ConditionFlag.BoundByDuty]
                             || condition[ConditionFlag.BoundByDuty56]
                             || condition[ConditionFlag.BoundByDuty95];

        if (!string.IsNullOrEmpty(Configuration.LobbyCode) && !Configuration.LobbyIsCreator
            && (Configuration.LobbyJoinedAt is not { } joinedAt || DateTime.UtcNow - joinedAt > StaleLobbyAge))
        {
            Plugin.Log.Info($"[MasterEvent] Lobby {Configuration.LobbyCode} oublié : rejoint il y a trop longtemps.");
            ForgetLobby();
        }

        // Rechargé en jeu, le personnage est déjà connu. À l'écran titre, TrackCharacter tranchera.
        ReconcileLobbyOwner(playerState.ContentId);

        // Restaurer le lobby si un code était persisté (auto-rejoin après reload/crash)
        if (!string.IsNullOrEmpty(Configuration.LobbyCode))
        {
            sessionManager.LobbyCode = Configuration.LobbyCode;
            // UpdateRole ne tranche pas en lobby : sans ça, un invité se croit MJ jusqu'à joinConfirm,
            // diffuse un état que le relais rejette et lit « direction refusée ».
            sessionManager.IsGm = Configuration.LobbyIsCreator;
            Plugin.Log.Info($"[MasterEvent] Lobby restauré : {Configuration.LobbyCode}");
        }

        framework.Update += OnFrameworkUpdate;
        clientState.Logout += OnLogout;

        commandManager.AddHandler(Constants.CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = Loc.Get("Command.HelpMessage"),
        });
        // Alias visibles dans le /help Dalamud pour être découvrables par les utilisateurs.
        foreach (var alias in Constants.CommandAliases)
        {
            commandManager.AddHandler(alias, new CommandInfo(OnCommand)
            {
                HelpMessage = string.Format(Loc.Get("Command.AliasHelp"), Constants.CommandName),
                ShowInHelp = true,
            });
        }

        pluginInterface.UiBuilder.Draw += DrawUI;
        pluginInterface.UiBuilder.OpenConfigUi += OnOpenConfigUi;
        pluginInterface.UiBuilder.OpenMainUi += OnOpenMainUi;

        // Load custom icon font (baguette glyph at U+E000)
        CustomIconFont = pluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(e =>
        {
            e.OnPreBuild(tk =>
            {
                var asm = Assembly.GetExecutingAssembly();
                using var stream = asm.GetManifestResourceStream("MasterEvent.Resources.MasterEventIcons.ttf");
                if (stream != null)
                {
                    var fontData = new byte[stream.Length];
                    stream.ReadExactly(fontData, 0, fontData.Length);
                    tk.AddFontFromMemory(fontData, new SafeFontConfig { SizePx = 40, GlyphRanges = [0xE000, 0xE000, 0] }, "MasterEventIcons");
                }
            });
        });

        LargeFont = pluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(e =>
        {
            e.OnPreBuild(tk =>
            {
                tk.AddDalamudDefaultFont(60);
            });
        });

        LargeIconFont = pluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(e =>
            e.OnPreBuild(tk => tk.AddFontAwesomeIconFont(new SafeFontConfig { SizePx = 44f })));
    }

    private bool startupWindowsShown;

    // À l'écran titre, rien ne s'ouvre seul : le plugin se charge avec le jeu, bien avant le
    // personnage. Ce qui doit s'afficher au démarrage attend qu'il soit en jeu, une fois par chargement.
    private void ShowStartupWindowsOnce()
    {
        if (startupWindowsShown || !CharacterReady) return;
        startupWindowsShown = true;

        if (testBuildWarningWindow.IsDue) OpenForCharacter(testBuildWarningWindow);
        if (changelogWindow.IsDue) OpenForCharacter(changelogWindow);
        // Premier démarrage : l'assistant gère le RGPD. Sinon, un consentement révoqué le redemande.
        if (!Configuration.SetupCompleted)
            OpenForCharacter(setupAssistantWindow);
        else if (!Configuration.IsRgpdConsentValid)
            OpenForCharacter(rgpdConsentWindow);
    }

    private static void OpenForCharacter(MasterEventWindowBase window)
    {
        window.BoundToCharacter = true;
        window.IsOpen = true;
    }

    // Faux à l'écran titre et à la sélection du personnage. Pas de LocalPlayer ici : le jeu le retire un
    // instant à chaque changement de zone, et les fenêtres clignoteraient.
    internal static bool HasCharacter => ClientState.IsLoggedIn;

    // Le personnage existe déjà pendant l'écran de chargement de la connexion : on attend qu'il soit levé.
    private static bool CharacterReady => HasCharacter && ObjectTable.LocalPlayer != null
        && !Condition[ConditionFlag.BetweenAreas] && !Condition[ConditionFlag.BetweenAreas51];

    public void Dispose()
    {
        Framework.Update -= OnFrameworkUpdate;
        partyContextMenu.Dispose();
        playerSheetWindows.CloseAll();
        umbraPortraits.Dispose();
        ipcProvider.Dispose();
        pluginInterface.UiBuilder.Draw -= DrawUI;
        MasterEventTheme.Backdrop?.Dispose();
        MasterEventTheme.Backdrop = null;
        pluginInterface.UiBuilder.OpenConfigUi -= OnOpenConfigUi;
        pluginInterface.UiBuilder.OpenMainUi -= OnOpenMainUi;

        partyWatcher.OnPartyJoined -= OnPartyJoined;
        partyWatcher.OnPartyLeft -= OnPartyLeft;
        partyWatcher.OnLeaderChanged -= OnLeaderChanged;
        partyWatcher.OnMembersChanged -= OnMembersChanged;
        partyWatcher.OnAllianceChanged -= OnAllianceChanged;
        partyWatcher.OnRecruitingChanged -= OnRecruitingChanged;
        sessionManager.OnPromotionChanged -= OnPromotionChanged;
        Condition.ConditionChange -= OnConditionChange;

        sessionManager.RoomJoined -= OnRoomJoinedPublishMods;
        relayClient.OnMessageReceived -= protocolHandler.HandleMessage;
        relayClient.OnConnected -= OnRelayConnected;
        relayClient.OnDisconnected -= OnRelayDisconnected;
        ClientState.Logout -= OnLogout;
        relayClient.Dispose();
        remoteBridge.Dispose();
        playerRemoteBridge.Dispose();
        tacticalCameraService.Dispose();
        combatNamePlateService.Dispose();
        notesStore.Dispose();
        cloudSyncService.Dispose();
        npcSyncCoordinator.Dispose();
        npcManager.Dispose();
        npcModService.Dispose();
        glamourerBridge.Dispose();
        penumbraBridge.Dispose();
        sessionManager.DisposeWeatherService();
        PluginConflicts.Dispose();
        partyWatcher.Dispose();
        CustomIconFont?.Dispose();
        LargeFont?.Dispose();
        gmWindow.Dispose();
        WindowSystem.RemoveAllWindows();
        commandManager.RemoveHandler(Constants.CommandName);
        foreach (var alias in Constants.CommandAliases)
            commandManager.RemoveHandler(alias);
    }

    private void OnRoomJoinedPublishMods()
        => _ = Framework.RunOnFrameworkThread(npcModService.PublishPending);

    private bool initialSyncDone;
    private bool defaultSheetApplied;
    private bool instanceSuppressed;
    private ulong boundCharacterId;
    private void LoadActiveTemplate()
    {
        var activeTemplate = sessionManager.LoadTemplate(Configuration.GetActiveTemplateName())
                             ?? sessionManager.LoadTemplate(Configuration.DefaultTemplateName)
                             // Standard supprimé exprès : on prend un modèle restant plutôt que de le recréer.
                             ?? sessionManager.GetTemplateNames().Select(sessionManager.LoadTemplate).FirstOrDefault(t => t != null)
                             ?? sessionManager.GetOrCreateDefaultTemplate();
        sessionManager.ApplyTemplate(activeTemplate);

        if (Configuration.GetActiveTemplateName() != activeTemplate.Name)
        {
            Configuration.SetActiveTemplateName(activeTemplate.Name);
            Configuration.Save();
        }
    }

    private bool? lastIsGm;

    // Les PNJ suivent la direction de la scène. Le MJ qui part garde les siens à l'écran, comme des
    // répliques que son successeur met à jour ; le nouveau MJ prend à son compte ceux qu'il voyait.
    private void TransferNpcsOnRoleChange()
    {
        var isGm = sessionManager.IsGm;
        if (lastIsGm == isGm) return;

        var first = lastIsGm == null;
        lastIsGm = isGm;

        // Les règles reçues de l'ancien MJ (barre d'Éther, modes de PV) cèdent la place à celles
        // de notre modèle actif. Au chargement, on corrige aussi un cache resté sur d'autres règles.
        var rulesChanged = isGm && sessionManager.RealignRulesWithTemplate();
        if (first) return;

        var moved = npcManager.Instances.Where(n => n.IsReplicated == isGm).ToArray();
        if (moved.Length == 0)
        {
            if (rulesChanged) sessionManager.BroadcastUpdate();
            return;
        }

        foreach (var npc in moved)
        {
            npc.SetReplicated(!isGm);
            if (isGm) npcModService.AdoptMods(npc);
        }
        npcManager.NotifyChanged();
        Plugin.Log.Info($"[MasterEvent] Changement de MJ : {moved.Length} PNJ {(isGm ? "repris" : "confiés")}.");
    }

    private string? CoGmHash()
        => sessionManager.PartyMembers
            .FirstOrDefault(p => p.CanEdit && p.IsConnected && p.Hash != sessionManager.LocalPlayerHash)?.Hash;

    private string? PartyLeaderHash()
    {
        var index = (int)PartyList.PartyLeaderIndex;
        if (index < 0 || index >= PartyList.Length || PartyList[index] is not { } leader) return null;
        return GeneratePlayerHash((ulong)leader.ContentId);
    }

    // Le MJ qui s'en va confie sa scène au successeur (ou au premier qui la réclamera). S'il reste
    // dans la salle, il cesse d'être MJ tout de suite au lieu d'attendre la réponse.
    private void HandOverScene(string? target, bool staying)
    {
        sessionManager.SendGmHandover(target);

        var name = target == null
            ? null
            : sessionManager.PartyMembers.FirstOrDefault(p => p.Hash == target)?.Name;
        chatGui.Print(name != null
            ? string.Format(Loc.Get("Chat.SceneHandedOverFmt"), name)
            : Loc.Get("Chat.SceneLeftOpen"));

        if (staying) sessionManager.SceneLeaderHash = target;
    }

    // Une passation est annoncée : le successeur désigné la réclame ; sans désignation, c'est le
    // chef du groupe en jeu qui la prend.
    private void ClaimHandoverIfSuccessor()
    {
        if (!sessionManager.HandoverPending) return;

        var target = sessionManager.HandoverTarget;
        var mine = target != null
            ? target == sessionManager.LocalPlayerHash
            : !sessionManager.IsLobbyMode && partyWatcher.InParty && partyWatcher.IsLeader;
        if (mine) sessionManager.ClaimLeadership(Configuration.EnsureLeaderToken());
    }

    private void OnSceneLeaderChanged()
    {
        var wasGm = sessionManager.IsGm;
        UpdateRole();
        if (wasGm == sessionManager.IsGm) return;

        // Un co-MJ qui reprend un lobby en devient le créateur : c'est lui qui le rouvrira.
        if (sessionManager.IsGm && sessionManager.IsLobbyMode)
        {
            Configuration.LobbyIsCreator = true;
            Configuration.Save();
        }

        // Pas de diffusion ici : les PNJ ne sont pas encore repris, la liste partirait vide et les
        // joueurs les verraient disparaître. Leur reprise, juste après, déclenche la diffusion.
        ShowWindowsForRole();
    }

    private void TrackCharacter()
    {
        var contentId = playerState.ContentId;
        if (contentId == 0 || contentId == boundCharacterId) return;

        if (boundCharacterId != 0)
            ResetCharacterState();

        boundCharacterId = contentId;
        Configuration.BindCharacter(contentId);
        LoadActiveTemplate();

        initialSyncDone = false;
        defaultSheetApplied = false;

        // Le PartyWatcher a pu signaler le groupe avant, avec le lobby hérité : rôle à refaire.
        if (ReconcileLobbyOwner(contentId))
        {
            var wasGm = sessionManager.IsGm;
            UpdateRole();
            if (wasGm != sessionManager.IsGm)
                ShowWindowsForRole();
        }

        ConnectToRelayQuietly();
    }

    private void OnLogout(int type, int code)
    {
        playerRemoteBridge.End();
        ResetCharacterState();
        boundCharacterId = 0;
        Configuration.UnbindCharacter();
    }

    private void ResetCharacterState()
    {
        if (relayClient.IsConnected)
            _ = relayClient.DisconnectAsync();
        joinPending = false;
        sessionManager.IsConnected = false;
        sessionManager.ConnectedPlayerCount = 0;
        sessionManager.IsPromoted = false;
        // Un refus ou une attente valait pour le personnage précédent, pas pour le suivant.
        sessionManager.IsAwaitingApproval = false;
        sessionManager.JoinRejection = JoinRejection.None;
        sessionManager.ReleaseRoomState();
        sessionManager.PartyMembers.Clear();
        // Le plugin reste chargé à l'écran titre : sans ça, l'ambiance suit le personnage suivant.
        sessionManager.ResetAmbiance();
        partyWatcher.Reset();
        playerWindow.ResetSheetSelection();
        initialSyncDone = false;
        defaultSheetApplied = false;
    }

    private void OnFrameworkUpdate(IFramework _)
    {
        TrackCharacter();
        ShowStartupWindowsOnce();
        relayClient.ProcessIncoming();
        sessionManager.FlushStateBroadcast();
        sessionManager.ExpireHeldRoomState();
        TransferNpcsOnRoleChange();

        // Maintient/restaure la caméra tactique selon Configuration.TacticalCamera.
        tacticalCameraService.Tick();
        combatNamePlateService.Tick();
        playDeadService.Tick();
        // Synchronisation cloud : le service décide lui-même s'il y a quelque chose à faire
        // Avant la synchro : un flush du bloc-notes met sa mise en file d'attente à disposition
        // du tick cloud qui suit immédiatement, plutôt qu'au tour d'après.
        TickMovementQuota();

        if (joinPending && ObjectTable.LocalPlayer is not null)
            SendJoinMessage();

        notesStore.Tick();
        playerSheetWindows.PruneClosed();
        umbraPortraits.PruneUnused();
        cloudSyncService.Tick();

        if (!initialSyncDone)
        {
            sessionManager.SyncPartyMembers(PartyList, playerState);
            if (sessionManager.PartyMembers.Count > 0)
                initialSyncDone = true;
        }

        // Charger la fiche par défaut au démarrage
        if (initialSyncDone && !defaultSheetApplied)
        {
            defaultSheetApplied = true;
            var defaultName = Configuration.GetDefaultSheetName();
            if (!string.IsNullOrEmpty(defaultName))
            {
                var sheet = sessionManager.LoadPlayerSheet(defaultName);
                if (sheet != null)
                    sessionManager.ApplyPlayerSheet(sheet);
            }
        }

        if (sessionManager.CanEdit)
        {
            sessionManager.PollWaymarkChanges();
            sessionManager.CheckAutoBroadcast();
        }

        sessionManager.SyncTurnOrderWithField();

        // Maintenir l'heure éorzéenne à la valeur d'override chaque frame
        sessionManager.TickTimeOverride();

        // Comme son bouton : en lobby, pour le MJ ou un co-MJ.
        remoteBridge.Tick(sessionManager.IsLobbyMode && (sessionManager.HasGmAccess || sessionManager.IsPromoted));
        playerRemoteBridge.Tick(HasCharacter);
    }

    private void OnCommand(string command, string args)
    {
        var trimmedArgs = args.Trim().ToLowerInvariant();

        var verb = trimmedArgs.Split(' ', 2)[0];
        if (verb is "join" or "rejoindre")
        {
            JoinLobbyFromCommand(args);
            return;
        }

        switch (trimmedArgs)
        {
            case "config":
                // Les réglages vivent dans la fenêtre principale, rubrique Réglages.
                if (gmWindow.IsShowingSettings) gmWindow.IsOpen = false;
                else gmWindow.OpenSettings();
                break;
            case "help":
                chatGui.Print(Loc.Get("Command.Help.Title"));
                chatGui.Print(Loc.Get("Command.Help.Main"));
                chatGui.Print(Loc.Get("Command.Help.Join"));
                chatGui.Print(Loc.Get("Command.Help.Config"));
                break;
            case "joueur":
                playerWindow.ToggleByUser();
                break;
            case "overlay":
                Configuration.ShowTacticalOverlay = !Configuration.ShowTacticalOverlay;
                Configuration.Save();
                chatGui.Print(Loc.Get(Configuration.ShowTacticalOverlay
                    ? "Chat.TacticalOverlayOn"
                    : "Chat.TacticalOverlayOff"));
                break;
            case "camera":
                Configuration.TacticalCamera = !Configuration.TacticalCamera;
                Configuration.Save();
                chatGui.Print(Loc.Get(Configuration.TacticalCamera
                    ? "Chat.TacticalCameraOn"
                    : "Chat.TacticalCameraOff"));
                break;
            case "mj":
                if (!Configuration.DebugMode)
                {
                    chatGui.Print(Loc.Get("Chat.DebugDisabled"));
                    break;
                }
                playerWindow.IsOpen = false;
                sessionManager.IsGm = true;
                break;
            case "connect":
                if (!Configuration.DebugMode)
                {
                    chatGui.Print(Loc.Get("Chat.DebugDisabled"));
                    break;
                }
                DebugConnect();
                break;
            case "disconnect":
                if (!Configuration.DebugMode)
                {
                    chatGui.Print(Loc.Get("Chat.DebugDisabled"));
                    break;
                }
                sessionManager.ReleaseRoomState();
                _ = relayClient.DisconnectAsync();
                sessionManager.IsConnected = false;
                sessionManager.ConnectedPlayerCount = 0;
                sessionManager.ResetAllPlayerConnections();
                chatGui.Print(Loc.Get("Chat.Disconnected"));
                break;
            default:
                ToggleMainWindow();
                break;
        }
    }

    private void ToggleMainWindow()
    {
        // If RGPD consent not given, show consent window instead
        if (!Configuration.IsRgpdConsentValid)
        {
            rgpdConsentWindow.ShowNow();
            return;
        }

        gmWindow.ToggleByUser();

        UpdateRole();

        // Reprise de la connexion au relais si elle est tombée.
        if (!relayClient.IsConnected && !sessionManager.IsConnected)
            ConnectToRelay();
    }

    private void OnPartyJoined()
    {
        var leftLobby = LeaveLobbyToFollowPartyLeader();

        UpdateRole();

        RealignLobbyRoom("party formée");

        sessionManager.SyncPartyMembers(PartyList, playerState);
        chatGui.Print(string.Format(Loc.Get("Chat.PartyJoined"), sessionManager.IsGm ? Loc.Get("Role.Gm") : Loc.Get("Role.Player")));

        if (!sessionManager.IsGm)
        {
            if (leftLobby) gmWindow.IsOpen = false;
            if (Configuration.AutoOpenPlayerWindow) playerWindow.IsOpen = true;
        }

        // Le lobby quitté a déjà envoyé le join vers la salle du groupe.
        if (leftLobby) return;

        // Déjà dans le lobby : un second join passerait pour un départ aux yeux de la salle.
        if (sessionManager.IsLobbyMode && sessionManager.IsConnected) return;

        // Connecter au relay (en lobby, reconnecter à la salle persistée)
        ConnectToRelay();
    }

    // Invité dans le groupe de quelqu'un qui n'est pas dans notre lobby : c'est le chef du groupe
    // qui mène. Rester rattacherait le groupe au lobby, et le chef y entrerait en simple joueur.
    // Un MJ dont le lobby compte encore d'autres joueurs le garde : on ne coupe pas une session.
    // Hors salle, on ne décide rien : au chargement du plugin ou après un relog, le groupe paraît
    // « rejoint » alors que la liste des présents est encore vide.
    private bool LeaveLobbyToFollowPartyLeader()
    {
        if (!sessionManager.IsLobbyMode || !sessionManager.IsConnected) return false;
        if (!partyWatcher.InParty || partyWatcher.IsLeader) return false;
        if (PartyLeaderHash() is not { } leader) return false;
        if (sessionManager.PartyMembers.Any(p => p.Hash == leader && p.IsConnected)) return false;

        var code = sessionManager.LobbyCode;
        if (sessionManager.IsGm && sessionManager.PartyMembers.Any(p => p.IsLobbyPlayer && p.IsConnected))
        {
            Plugin.Log.Info($"[MasterEvent] Lobby {code} gardé malgré le groupe : d'autres joueurs y sont connectés.");
            return false;
        }

        Plugin.Log.Info($"[MasterEvent] Lobby {code} quitté pour suivre le chef du groupe.");
        chatGui.Print(string.Format(Loc.Get("Chat.LobbyLeftForPartyLeaderFmt"), code));
        DisableLobby();
        return true;
    }

    private void OnPartyLeft()
    {
        if (sessionManager.IsLobbyMode)
        {
            sessionManager.SyncPartyMembers(PartyList, playerState);
            return;
        }

        sessionManager.ReleaseRoomState();
        if (sessionManager.IsConnected && sessionManager.SceneLeaderHash == sessionManager.LocalPlayerHash)
            HandOverScene(CoGmHash(), staying: false);

        sessionManager.IsGm = true;
        sessionManager.IsPromoted = false;
        sessionManager.SyncPartyMembers(PartyList, playerState);
        if (playerWindow.IsOpen)
        {
            playerWindow.IsOpen = false;
            if (Configuration.AutoOpenPlayerWindow)
                gmWindow.IsOpen = true;
        }
        chatGui.Print(Loc.Get("Chat.PartyLeft"));

        LeaveRoomKeepingSocket();
    }

    private void OnLeaderChanged()
    {
        // Le MJ a donné le lead du groupe : sa scène part au nouveau chef avant qu'il redevienne joueur.
        if (!sessionManager.IsLobbyMode && sessionManager.IsConnected && !partyWatcher.IsLeader
            && sessionManager.SceneLeaderHash == sessionManager.LocalPlayerHash)
            HandOverScene(PartyLeaderHash(), staying: true);

        var wasGm = sessionManager.IsGm;
        sessionManager.ClearAllPromotions();
        UpdateRole();
        sessionManager.SyncPartyMembers(PartyList, playerState);
        if (wasGm != sessionManager.IsGm)
            ShowWindowsForRole();

        ClaimHandoverIfSuccessor();
    }

    private void ShowWindowsForRole()
    {
        if (sessionManager.IsGm)
        {
            playerWindow.IsOpen = false;
            if (Configuration.AutoOpenPlayerWindow)
                gmWindow.IsOpen = true;
            chatGui.Print(Loc.Get("Chat.NowGm"));
        }
        else
        {
            gmWindow.IsOpen = false;
            if (Configuration.AutoOpenPlayerWindow)
                playerWindow.IsOpen = true;
            chatGui.Print(Loc.Get("Chat.NowPlayer"));
        }
    }

    private void OnMembersChanged()
    {
        RealignLobbyRoom("effectif modifié");
        sessionManager.SyncPartyMembers(PartyList, playerState);
        PublishRoster();
    }

    private void OnPromotionChanged(bool promoted)
    {
        if (promoted)
        {
            playerWindow.IsOpen = false;
            if (Configuration.AutoOpenPlayerWindow)
                gmWindow.IsOpen = true;
        }
        else
        {
            gmWindow.IsOpen = false;
            if (Configuration.AutoOpenPlayerWindow)
                playerWindow.IsOpen = true;
        }
    }

    private static bool IsInDuty()
    {
        return Condition[ConditionFlag.BoundByDuty]
            || Condition[ConditionFlag.BoundByDuty56]
            || Condition[ConditionFlag.BoundByDuty95];
    }

    private void OnConditionChange(ConditionFlag flag, bool value)
    {
        if (flag is not (ConditionFlag.BoundByDuty or ConditionFlag.BoundByDuty56 or ConditionFlag.BoundByDuty95))
            return;

        // Si l'option est désactivée, ne pas interférer avec la connexion
        if (!Configuration.SuppressInInstance)
            return;

        var inDuty = IsInDuty();

        if (inDuty && !instanceSuppressed)
        {
            // Entrée en instance : déconnecter proprement, sans tentative de reconnexion
            instanceSuppressed = true;
            sessionManager.ReleaseRoomState();

            if (relayClient.IsConnected || sessionManager.IsConnected)
            {
                var wasInSession = sessionManager.IsConnected;
                _ = relayClient.DisconnectAsync();
                sessionManager.IsConnected = false;
                sessionManager.ConnectedPlayerCount = 0;
                sessionManager.ResetAllPlayerConnections();
                if (wasInSession)
                    chatGui.Print(Loc.Get("Chat.InstanceSuspended"));
            }
        }
        else if (!inDuty && instanceSuppressed)
        {
            // Sortie d'instance : reconnecter si en groupe
            instanceSuppressed = false;

            if (!relayClient.IsConnected)
            {
                if (partyWatcher.InParty || sessionManager.IsLobbyMode)
                    chatGui.Print(Loc.Get("Chat.InstanceResumed"));
                ConnectToRelayQuietly();
            }
        }
    }

    private readonly MovementTracker movementTracker = new();
    private DateTime lastMovementBroadcast = DateTime.MinValue;
    private float lastBroadcastRemaining = -1f;
    private bool wasTrackingMovement;
    private const double MovementBroadcastIntervalSeconds = 1.0;
    private const float MovementBroadcastEpsilon = 0.5f;
    private void TickMovementQuota()
    {
        var local = sessionManager.PartyMembers.FirstOrDefault(p => p.Hash == sessionManager.LocalPlayerHash);
        var max = MovementTracker.ResolveMax(sessionManager.ActiveTemplate, local);

        var shouldTrack = max > 0f
                          && sessionManager.CurrentTurnState is { IsActive: true }
                          && sessionManager.IsLocalPlayerTurn
                          && ObjectTable.LocalPlayer is not null;

        movementTracker.Tick(shouldTrack, ObjectTable.LocalPlayer?.Position ?? default);

        if (local == null) return;

        local.MoveMax = shouldTrack ? max : 0f;
        local.MoveLeft = shouldTrack ? movementTracker.Remaining(max) : 0f;

        if (!shouldTrack)
        {
            if (wasTrackingMovement)
            {
                wasTrackingMovement = false;
                lastBroadcastRemaining = -1f;
                sessionManager.SendPlayerStatUpdate(withAbilities: false);
            }
            return;
        }

        if (!wasTrackingMovement)
        {
            wasTrackingMovement = true;
            lastBroadcastRemaining = -1f;
        }

        var now = DateTime.UtcNow;
        if ((now - lastMovementBroadcast).TotalSeconds < MovementBroadcastIntervalSeconds) return;
        if (MathF.Abs(local.MoveLeft - lastBroadcastRemaining) < MovementBroadcastEpsilon) return;

        lastMovementBroadcast = now;
        lastBroadcastRemaining = local.MoveLeft;
        sessionManager.SendPlayerStatUpdate(withAbilities: false);
    }

    private void ConnectToRelay()
    {
        if (!Configuration.IsRgpdConsentValid)
        {
            Plugin.Log.Warning("[MasterEvent] Relay connection blocked: RGPD consent not given.");
            chatGui.Print(Loc.Get("Chat.RgpdRequired"));
            rgpdConsentWindow.ShowNow();
            return;
        }

        if (instanceSuppressed) return;

        // Socket déjà ouverte : seule la room reste à rejoindre (sans effet hors groupe et lobby).
        if (relayClient.IsConnected)
        {
            SendJoinMessage();
            return;
        }

        // Une connexion ou une reprise est en cours : OnRelayConnected enverra le join.
        if (relayClient.IsConnecting || relayClient.IsReconnecting) return;

        Plugin.Log.Info($"[MasterEvent] Connecting to relay: {Configuration.RelayServerUrl}");
        _ = relayClient.ConnectAsync(Configuration.RelayServerUrl);
    }

    private void ConnectToRelayQuietly()
    {
        if (!Configuration.IsRgpdConsentValid) return;
        ConnectToRelay();
    }

    private void LeaveRoomKeepingSocket()
    {
        if (relayClient.IsConnected && sessionManager.IsConnected)
            _ = relayClient.SendAsync(new RelayMessage { Type = MessageType.Leave });

        // Une demande en attente ou refusée portait sur la salle quittée : la vue joueur n'en parle plus.
        sessionManager.IsAwaitingApproval = false;
        sessionManager.JoinRejection = JoinRejection.None;
        sessionManager.ReleaseRoomState();
        sessionManager.IsConnected = false;
        sessionManager.ConnectedPlayerCount = 0;
        sessionManager.ResetAllPlayerConnections();
        sessionManager.SceneLeaderHash = null;
    }

    private void SendJoinMessage()
    {
        if (!relayClient.IsConnected || (!partyWatcher.InParty && !sessionManager.IsLobbyMode)) return;

        if (ObjectTable.LocalPlayer is null)
        {
            joinPending = true;
            return;
        }

        joinPending = false;
        sessionManager.CacheRestored = false;
        var playerName = ObjectTable.LocalPlayer.Name.ToString();
        var playerHash = GeneratePlayerHash(playerState.ContentId);

        // Protocole 2 : la party réelle voyage toujours dans `partyId`, et le lobby dans
        // `lobbyCode`. C'est ce couple qui alimente l'index de découverte du relais, donc ce
        // qui permet aux membres d'un sous-groupe de suivre leur chef dans une alliance sans
        // jamais connaître le code. En 1.x, `partyId` portait le code et l'information de la
        // party d'origine était perdue.
        var partyId = partyWatcher.InParty
            ? partyWatcher.PartyId.ToString()
            // Hors groupe, PartyId vaut 0 pour tout le monde : l'utiliser comme clé ferait
            // collisionner tous les joueurs solo dans une même salle et dans l'index.
            : $"solo-{playerHash}";

        // En lobby, transmettre le vrai party ID comme groupId pour identifier le groupe d'origine
        var groupId = sessionManager.IsLobbyMode ? partyId : null;
        sessionManager.ExpectedRoomKey = sessionManager.IsLobbyMode ? null : partyId;

        // Un seul candidat au leadership par room. En alliance, c'est le créateur : sans ça
        // chaque chef de sous-groupe revendiquerait la room avec son propre jeton, et le premier
        // arrivé la verrouillerait jusqu'à expiration, y compris contre le vrai MJ.
        var claimsLeadership = sessionManager.IsLobbyMode
            ? Configuration.LobbyIsCreator
            : sessionManager.IsGm;

        var joinMsg = new RelayMessage
        {
            Type = MessageType.Join,
            PartyId = partyId,
            PlayerName = playerName,
            PlayerHash = playerHash,
            IsLeader = claimsLeadership,
            Version = Constants.PluginVersion,
            GroupId = groupId,
            LeaderToken = claimsLeadership ? Configuration.EnsureLeaderToken() : null,
            Protocol = ProtocolVersion.Lobby,
            LobbyCode = sessionManager.LobbyCode,
            Roster = BuildPartyRoster(playerHash),
        };
        _ = relayClient.SendAsync(joinMsg);

        // Non-GM players request the current state from the GM
        if (!sessionManager.IsGm)
            sessionManager.RequestUpdate();
    }
    private string[] BuildPartyRoster(string localHash)
    {
        var roster = new List<string> { localHash };

        foreach (var member in PartyList)
        {
            if (member == null) continue;

            var hash = GeneratePlayerHash(member.ContentId);
            if (!roster.Contains(hash))
                roster.Add(hash);
        }

        return roster.ToArray();
    }

    private void PublishRoster()
    {
        if (!relayClient.IsConnected || !sessionManager.IsConnected) return;

        var localHash = GeneratePlayerHash(playerState.ContentId);
        _ = relayClient.SendAsync(new RelayMessage
        {
            Type = MessageType.RosterUpdate,
            Roster = BuildPartyRoster(localHash),
        });
    }


    private void SwitchRoom()
    {
        sessionManager.ReleaseRoomState();
        sessionManager.JoinRejection = JoinRejection.None;
        sessionManager.IsConnected = false;
        sessionManager.ConnectedPlayerCount = 0;
        sessionManager.ResetAllPlayerConnections();

        if (relayClient.IsConnected)
            SendJoinMessage();
        else
            ConnectToRelay();
    }

    internal static string GeneratePlayerHash(ulong contentId)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(contentId.ToString()));
        return Convert.ToHexString(bytes)[..8].ToLowerInvariant();
    }

    private static readonly TimeSpan StaleLobbyAge = TimeSpan.FromHours(12);
    private RelayMessage? pendingDebugJoin;
    private bool joinPending;

    private void DebugConnect()
    {
        if (!Configuration.IsRgpdConsentValid)
        {
            chatGui.Print("[MasterEvent] RGPD consent required.");
            return;
        }

        var playerName = ObjectTable.LocalPlayer?.Name.ToString() ?? "Debug";
        var worldName = ObjectTable.LocalPlayer?.HomeWorld.Value.Name.ExtractText();
        if (!string.IsNullOrEmpty(worldName))
            playerName = $"{playerName}@{worldName}";
        var playerHash = GeneratePlayerHash(playerState.ContentId);

        // Un lobby ouvert reste prioritaire, même en connexion debug. Sans le code, le join
        // debug atterrissait dans une salle « debug-<hash> » pendant que le lobby continuait
        // d'exister ailleurs : le MJ ne recevait plus ni les demandes d'accès ni les états de
        // sa propre salle, tout en voyant son code affiché dans l'onglet Groupe.
        var claimsLeadership = sessionManager.IsLobbyMode
            ? Configuration.LobbyIsCreator
            : sessionManager.IsGm;

        var debugPartyId = "debug-" + playerHash;
        sessionManager.ExpectedRoomKey = sessionManager.IsLobbyMode ? null : debugPartyId;

        pendingDebugJoin = new RelayMessage
        {
            Type = MessageType.Join,
            PartyId = debugPartyId,
            PlayerName = playerName,
            PlayerHash = playerHash,
            IsLeader = claimsLeadership,
            Version = Constants.PluginVersion,
            LeaderToken = claimsLeadership ? Configuration.EnsureLeaderToken() : null,
            Protocol = ProtocolVersion.Lobby,
            LobbyCode = sessionManager.LobbyCode,
            GroupId = sessionManager.IsLobbyMode ? debugPartyId : null,
            Roster = [playerHash],
        };

        _ = relayClient.ConnectAsync(Configuration.RelayServerUrl);
    }

    private void OnRelayConnected()
    {
        Plugin.Log.Info("[MasterEvent] Relay connected.");

        if (pendingDebugJoin != null)
        {
            _ = relayClient.SendAsync(pendingDebugJoin);
            pendingDebugJoin = null;
            Plugin.Log.Info("[MasterEvent] Debug: join message sent.");
            chatGui.Print(Loc.Get("Chat.DebugConnected"));
        }
        else
        {
            SendJoinMessage();
            // Hors groupe et hors lobby, la socket s'ouvre sans rien rejoindre : pas de bruit.
            if (partyWatcher.InParty || sessionManager.IsLobbyMode)
                chatGui.Print(Loc.Get("Chat.Connected"));
        }

        // Vérifie les mises à jour des modèles abonnés (requêtes HTTP /version légères).
        _ = Task.Run(() => sessionManager.CheckAllSubscriptionsAsync(Configuration.RelayServerUrl));
    }

    private void OnRelayDisconnected()
    {
        var wasConnected = sessionManager.IsConnected;
        sessionManager.IsConnected = false;
        sessionManager.ResetAllPlayerConnections();
        Plugin.Log.Info("[MasterEvent] Relay disconnected.");

        // Ne pas afficher "reconnexion en cours" si on a coupé volontairement pour une instance
        if (wasConnected && partyWatcher.InParty && !instanceSuppressed)
            chatGui.Print(Loc.Get("Chat.RelayConnectionLost"));
        else if (Configuration.DebugMode)
            chatGui.Print(Loc.Get("Chat.Disconnected"));
    }

    private void OnConsentGiven()
    {
        Plugin.Log.Info("[MasterEvent] RGPD consent given.");
        ConnectToRelay();
    }

    private void OnConsentRevoked()
    {
        Plugin.Log.Info("[MasterEvent] RGPD consent revoked. Disconnecting from relay.");
        sessionManager.ReleaseRoomState();
        _ = relayClient.DisconnectAsync();
        sessionManager.IsConnected = false;
        sessionManager.ConnectedPlayerCount = 0;
        sessionManager.ResetAllPlayerConnections();
    }

    private void OnDebugDisabled()
    {
        Plugin.Log.Info("[MasterEvent] Debug mode disabled. Cleaning up debug state.");

        // Disconnect debug relay connection
        sessionManager.ReleaseRoomState();
        _ = relayClient.DisconnectAsync();
        sessionManager.IsConnected = false;
        sessionManager.ConnectedPlayerCount = 0;
        sessionManager.ResetAllPlayerConnections();

        // Restore correct role and window based on party state
        playerWindow.IsOpen = false;
        UpdateRole();

        if (partyWatcher.InParty)
        {
            if (sessionManager.IsGm)
                gmWindow.IsOpen = true;
            else
            {
                gmWindow.IsOpen = false;
                playerWindow.IsOpen = true;
            }
            ConnectToRelay();
        }
    }

    private void OnAllianceChanged(bool isAlliance)
    {
        if (!isAlliance)
        {
            if (sessionManager.IsLobbyMode)
                chatGui.Print($"[MasterEvent] {Loc.Get("Lobby.AllianceEnded")}");
            return;
        }

        if (sessionManager.IsLobbyMode)
        {
            RealignLobbyRoom("alliance formée");
            return;
        }

        OpenLobbyForGathering("Lobby.AwaitingCode");
    }

    private void OnRecruitingChanged(bool isRecruiting)
    {

        if (!isRecruiting) return;

        OpenLobbyForGathering(null);
    }

    private void RealignLobbyRoom(string reason)
    {
        if (!sessionManager.IsLobbyMode) return;
        if (!partyWatcher.InParty || partyWatcher.PartyId == 0) return;

        var groupId = partyWatcher.PartyId.ToString();
        if (sessionManager.LocalGroupId == groupId) return;

        Plugin.Log.Info($"[MasterEvent] Réalignement de la salle ({reason}) : groupe {groupId}.");
        sessionManager.LocalGroupId = groupId;
        sessionManager.AssignLocalGroup();
        if (relayClient.IsConnected)
            SendJoinMessage();
    }

    private void OpenLobbyForGathering(string? awaitingKey)
    {
        if (sessionManager.IsLobbyMode) return;

        if (!sessionManager.IsGm)
        {
            if (awaitingKey != null)
                chatGui.Print($"[MasterEvent] {Loc.Get(awaitingKey)}");
            return;
        }

        EnableLobby();
    }

    private void EnableLobby()
    {
        var lobbyCode = SessionManager.GenerateLobbyCode();

        // Message legacy : un client 1.4.1 du même groupe n'entend que celui-ci.
        if (relayClient.IsConnected)
        {
            var inviteMsg = new RelayMessage
            {
                Type = MessageType.AllianceInvite,
                AllianceCode = lobbyCode,
            };
            _ = relayClient.SendAsync(inviteMsg);
        }

        sessionManager.LobbyCode = lobbyCode;
        sessionManager.LocalGroupId = partyWatcher.PartyId.ToString();
        Configuration.LobbyCode = sessionManager.LobbyCode;
        Configuration.LobbyIsCreator = true;
        Configuration.LobbyCharacterId = playerState.ContentId;
        Configuration.Save();
        // Assigner le groupe local aux membres existants
        sessionManager.AssignLocalGroup();
        // Le créateur reste MJ : IsLobbyMode neutralise UpdateRole, on fixe le rôle ici.
        sessionManager.IsGm = true;
        SwitchRoom();
        chatGui.Print(string.Format(Loc.Get("Lobby.OpenedFmt"), lobbyCode));
    }

    private void DisableLobby()
    {
        // De retour dans la salle de son groupe, le joueur reçoit de nouveau l'ambiance de son MJ.
        sessionManager.ReleaseRoomState();

        // Le MJ qui s'en va confie le lobby à son co-MJ ; sans co-MJ, il le ferme pour tous.
        var successor = Configuration.LobbyIsCreator && sessionManager.IsGm && sessionManager.IsConnected
            ? CoGmHash()
            : null;

        if (relayClient.IsConnected && sessionManager.IsLobbyMode && successor != null)
        {
            HandOverScene(successor, staying: false);
        }
        else if (relayClient.IsConnected && sessionManager.IsLobbyMode && sessionManager.IsGm)
        {
            // Message legacy, pour les clients 1.4.1 encore dans la salle. Un co-MJ qui s'en va
            // ne ferme pas le lobby des autres.
            var disbandMsg = new RelayMessage
            {
                Type = MessageType.AllianceDisband,
            };
            _ = relayClient.SendAsync(disbandMsg);
        }

        ForgetLobby();

        // L'alliance quittée, le rôle redevient celui du groupe FFXIV. Le MJ du lobby ne dit
        // plus rien : gardé, il ferait revendiquer ou refuser la direction de la salle suivante.
        sessionManager.SceneLeaderHash = null;
        UpdateRole();

        if (partyWatcher.InParty)
        {
            SwitchRoom();
        }
        else
        {
            LeaveRoomKeepingSocket();
        }
    }

    private void ForgetLobby()
    {
        sessionManager.IsAwaitingApproval = false;
        sessionManager.JoinRejection = JoinRejection.None;
        sessionManager.LobbyCode = null;
        sessionManager.LocalGroupId = null;
        sessionManager.ClearLobbyPlayers();
        Configuration.LobbyCode = null;
        Configuration.LobbyIsCreator = false;
        Configuration.LobbyJoinedAt = null;
        Configuration.LobbyCharacterId = 0;
        Configuration.Save();
    }

    // Vrai si le lobby appartenait à un autre personnage du compte et vient d'être oublié.
    // Fait à la liaison du personnage : à la déconnexion, rien ne distingue un relog d'un reroll.
    private bool ReconcileLobbyOwner(ulong contentId)
    {
        if (contentId == 0 || string.IsNullOrEmpty(Configuration.LobbyCode)) return false;
        if (Configuration.LobbyCharacterId == contentId) return false;

        // Code persisté avant que le propriétaire ne soit retenu : le premier personnage l'adopte.
        if (Configuration.LobbyCharacterId == 0)
        {
            Configuration.LobbyCharacterId = contentId;
            Configuration.Save();
            return false;
        }

        Plugin.Log.Info($"[MasterEvent] Lobby {Configuration.LobbyCode} oublié : ouvert ou rejoint par un autre personnage.");
        ForgetLobby();
        return true;
    }

    private void JoinLobby(string code)
    {
        EnterLobbyAsPlayer(code);
        SwitchRoom();
        chatGui.Print($"[MasterEvent] {Loc.Get("Lobby.Connected")} {sessionManager.LobbyCode}");
    }

    // Membre du groupe du MJ : le relais l'a déjà placé dans le lobby, sans nouveau join.
    private void AdoptLobby(string code)
    {
        EnterLobbyAsPlayer(code);
        Plugin.Log.Info($"[MasterEvent] Lobby {code} suivi avec le groupe.");
        chatGui.Print(string.Format(Loc.Get("Chat.LobbyJoinedWithParty"), code));
    }

    private void EnterLobbyAsPlayer(string code)
    {
        sessionManager.LobbyCode = code.ToUpperInvariant();
        sessionManager.LocalGroupId = partyWatcher.PartyId.ToString();
        Configuration.LobbyCode = sessionManager.LobbyCode;
        Configuration.LobbyIsCreator = false;
        Configuration.LobbyJoinedAt = DateTime.UtcNow;
        Configuration.LobbyCharacterId = playerState.ContentId;
        Configuration.Save();
        sessionManager.AssignLocalGroup();
        sessionManager.IsGm = false;
    }

    // Code saisi par le joueur (fenêtres ou commande) : il entre en joueur, la vue joueur s'ouvre.
    private void JoinLobbyFromUser(string code)
    {
        JoinLobby(code);
        gmWindow.IsOpen = false;
        playerWindow.ShowNow();
    }

    private void JoinLobbyFromCommand(string args)
    {
        if (!SessionManager.TryParseLobbyCode(args, out var code))
        {
            chatGui.Print(string.Format(Loc.Get("Chat.LobbyCodeInvalid"), SessionManager.FormatLobbyInvitation("ABC234")));
            return;
        }

        if (sessionManager.LobbyCode == code)
        {
            chatGui.Print(Loc.Get("Chat.LobbyAlreadyIn"));
            playerWindow.IsOpen = true;
            return;
        }

        JoinLobbyFromUser(code);
    }

    private void LeaveLobby()
    {
        DisableLobby();
    }

    private void UpdateRole()
    {
        // Le relais connaît le MJ de la salle : après une passation, c'est lui qui fait foi, avant
        // le chef du groupe en jeu comme avant le créateur du lobby.
        if (sessionManager.IsConnected && sessionManager.SceneLeaderHash is { } leader)
        {
            sessionManager.IsGm = leader == sessionManager.LocalPlayerHash;
            return;
        }

        if (sessionManager.IsLobbyMode) return;

        sessionManager.IsGm = partyWatcher.IsLeader || !partyWatcher.InParty;
    }

    private void DrawUI()
    {
        if (MasterEventTheme.Backdrop is { } backdrop)
            backdrop.Strength = MasterEventTheme.BlurStrength;
        WindowSystem.Draw();
        MasterEventTheme.Backdrop?.ReleaseIfIdle();
        FileDialogManager.Draw();
        if (!ClientState.IsLoggedIn || ObjectTable.LocalPlayer == null) return;

        roundAnnouncementOverlay.Draw();
        diceRollOverlay.Draw();
        tacticalOverlay.Draw();
        playerToggleButton.Draw();
        rollRequestPopup.Draw();
    }

    // L'engrenage de l'installateur ouvre la fenêtre principale sur Réglages.
    private void OnOpenConfigUi()
    {
        gmWindow.OpenSettings();
    }

    private void OnOpenMainUi()
    {
        ToggleMainWindow();
    }
}
