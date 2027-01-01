public static class LocalizationKeys
{
    public const string ItemsTable = "Items";
    public const string ZonesTable = "Zones";
    public const string UITable = "UI";
    public const string InventoryTable = "Inventory";
    public const string ShopsTable = "Shops";

    public static class UI
    {
        public const string CommonApply = "common.apply";
        public const string CommonConfirm = "common.confirm";
        public const string CommonAccept = "common.accept";
        public const string CommonBack = "common.back";
        public const string CommonReject = "common.reject";
        public const string CommonEnabled = "common.enabled";
        public const string CommonDisabled = "common.disabled";
        public const string CommonCancel = "common.cancel";
        public const string MenuCredit = "menu.credit";
        public const string MenuVersion = "menu.version";
        public const string MenuOptions = "menu.options";
        public const string MenuQuit = "menu.quit";
        public const string MenuCreate = "menu.create";
        public const string MenuJoin = "menu.join";
        public const string MenuPlay = "menu.play";
        public const string MenuCustom = "menu.custom";
        public const string MenuSeed = "menu.seed";
        public const string MenuSeedHint = "menu.seed_hint";
        public const string MenuEnemy = "menu.enemy";
        public const string MenuRandom = "menu.random";
        public const string MenuWolf = "menu.wolf";
        public const string MenuOwl = "menu.owl";
        public const string MenuJoinPrompt = "menu.join_prompt";
        public const string MenuNamePrompt = "menu.name_prompt";
        public const string MenuNamePlaceholder = "menu.name_placeholder";
        public const string MenuSeedError = "menu.seed_error";
        public const string MenuInvalidSeed = "menu.invalid_seed";
        public const string MenuInvalidCode = "menu.invalid_code";
        public const string JoinServicesFailed = "join.services_failed";
        public const string JoinCreateFailed = "join.create_failed";
        public const string JoinServicesNotReady = "join.services_not_ready";
        public const string JoinCodeRequired = "join.code_required";
        public const string JoinNotFound = "join.not_found";
        public const string HostLeft = "network.host_left";
        public const string PlayerLeft = "network.player_left";
        public const string JoinConnectFailed = "join.connect_failed";
        public const string OptionsTitle = "options.title";
        public const string OptionsAudio = "options.audio";
        public const string OptionsControls = "options.controls";
        public const string OptionsPlayer = "options.player";
        public const string OptionsVideo = "options.video";
        public const string OptionsPerformance = "options.performance";
        public const string OptionsLanguage = "options.language";
        public const string OptionsName = "options.name";
        public const string OptionsPlayerLocked = "options.player_locked";
        public const string OptionsExitHint = "options.exit_hint";
        public const string AudioMaster = "audio.master";
        public const string AudioSfx = "audio.sfx";
        public const string AudioAmbience = "audio.ambience";
        public const string VideoResolution = "video.resolution";
        public const string VideoScreenMode = "video.screen_mode";
        public const string VideoVsync = "video.vsync";
        public const string VideoFpsLimit = "video.fps_limit";
        public const string VideoFullscreen = "video.fullscreen";
        public const string VideoBorderless = "video.borderless";
        public const string VideoWindowed = "video.windowed";
        public const string VideoVsyncEvery = "video.vsync_every";
        public const string VideoVsyncHalf = "video.vsync_half";
        public const string VideoUnlimited = "video.unlimited";
        public const string VideoConfirm = "video.confirm";
        public const string VideoRevertOne = "video.revert_one";
        public const string VideoRevert = "video.revert";
        public const string PerformanceShowFps = "performance.show_fps";
        public const string PerformanceShowPing = "performance.show_ping";
        public const string PerformanceFps = "performance.fps";
        public const string PerformancePingHost = "performance.ping_host";
        public const string PerformancePingUnknown = "performance.ping_unknown";
        public const string PerformancePing = "performance.ping";
        public const string ControlsPickAll = "controls.pick_all";
        public const string ControlsPickOne = "controls.pick_one";
        public const string ControlsInteract = "controls.interact";
        public const string ControlsMove = "controls.move";
        public const string ControlsInventory = "controls.inventory";
        public const string ControlsBuffs = "controls.buffs";
        public const string ControlsInitial = "controls.initial";
        public const string ControlsPanels = "controls.panels";
    }

    public static class Shops
    {
        public const string TradePrompt = "interaction.trade";
        public const string Greeting = "dialogue.greeting";
        public const string DialogueBuy = "dialogue.buy_items";
        public const string DialogueSell = "dialogue.sell_items";
        public const string BuyTitle = "trade.buy_title";
        public const string SellTitle = "trade.sell_title";
        public const string BuyButton = "trade.buy_button";
        public const string SellButton = "trade.sell_button";
        public const string InventoryFull = "trade.inventory_full";
        public const string OutOfStock = "trade.out_of_stock";
        public const string InvalidAmount = "trade.invalid_amount";
        public const string BuySuccess = "trade.buy_success";
        public const string SellSuccess = "trade.sell_success";
        public const string InsufficientCoins = "trade.insufficient_coins";
        public const string InsufficientItems = "trade.insufficient_items";
        public const string Error = "trade.error";
    }

    public static class Bestiary
    {
        public const string OwlResting = "bestiary.owl.resting";
        public const string OwlWaiting = "bestiary.owl.waiting";
        public const string OwlCursing = "bestiary.owl.cursing";
        public const string OwlUnknown = "bestiary.owl.unknown";
        public const string WolfRoaming = "bestiary.wolf.roaming";
        public const string WolfChasing = "bestiary.wolf.chasing";
        public const string WolfReturning = "bestiary.wolf.returning";
        public const string WolfUnknown = "bestiary.wolf.unknown";
        public const string WolfStalking = "bestiary.wolf.stalking";
        public const string WolfNear = "bestiary.wolf.near";
        public const string WolfDetected = "bestiary.wolf.detected";
        public const string WolfNoTrace = "bestiary.wolf.no_trace";
        public const string State = "bestiary.state";
        public const string OwlName = "bestiary.owl_name";
        public const string WolfName = "bestiary.wolf_name";
        public const string Proximity = "bestiary.proximity";
        public const string FragmentsTitle = "bestiary.fragments_title";
        public const string DenItemsTitle = "bestiary.den_items_title";
    }

    public static class Role
    {
        public const string Builder = "role.builder";
        public const string Gardener = "role.gardener";
        public const string None = "role.none";
        public const string WaitingPlayer = "role.waiting_player";
        public const string PlayerOne = "role.player_one";
        public const string PlayerTwo = "role.player_two";
        public const string SelectionMessage = "role.selection_message";
        public const string BuilderDescription = "role.builder_description";
        public const string GardenerDescription = "role.gardener_description";
        public const string BestiaryHint = "role.bestiary_hint";
        public const string StartGame = "role.start_game";
        public const string JoinCode = "role.join_code";
        public const string CodeCopied = "role.code_copied";
    }

    public static class Pause
    {
        public const string ConfirmExit = "pause.confirm_exit";
        public const string ConfirmMenu = "pause.confirm_menu";
    }

    public static class Endgame
    {
        public const string Congratulations = "endgame.congratulations";
        public const string Completed = "endgame.completed";
        public const string Thanks = "endgame.thanks";
        public const string TotalTime = "endgame.total_time";
    }

    public static class Swamp
    {
        public const string NoItemsToRecover = "swamp.no_items_to_recover";
        public const string RecoveryFailed = "swamp.recovery_failed";
        public const string InventoryFull = "swamp.inventory_full";
        public const string NothingStolen = "swamp.nothing_stolen";
        public const string StolenMessage = "swamp.stolen_message";
        public const string RecoveredMessage = "swamp.recovered_message";
    }

    public static class Recovery
    {
        public const string Activated = "recovery.activated";
    }

    public static class GrandmaDialogue
    {
        public const string Greeting = "grandma.greeting";
        public const string Requirements = "grandma.requirements";
        public const string Enter = "grandma.enter";
        public const string Leave = "grandma.leave";
    }

    public static class WolfDialogue
    {
        public const string NoSpaceTease = "wolf.no_space_tease";
        public const string DenFull = "wolf.den_full";
        public const string NothingToSteal = "wolf.nothing_to_steal";
        public const string WastedTime = "wolf.wasted_time";
        public const string NextTime = "wolf.next_time";
        public const string Stolen = "wolf.stolen";
        public const string ExitHint = "wolf.exit_hint";
    }

    public static class Dialogue
    {
        public const string ExitHint = "dialogue.exit_hint";
    }

    public static class Map
    {
        public const string EnemyWolf = "map.enemy_wolf";
        public const string EnemyFragment = "map.enemy_fragment";
        public const string NoFragments = "map.no_fragments";
        public const string TeleportUnavailable = "map.teleport_unavailable";
        public const string TeleportCooldown = "map.teleport_cooldown";
        public const string TeleportAvailable = "map.teleport_available";
        public const string TeleportButton = "map.teleport_button";
        public const string ChestOpen = "map.chest_open";
        public const string NoChest = "map.no_chest";
        public const string ChestUnopened = "map.chest_unopened";
    }

    public static class Interaction
    {
        public const string TalkToGrandma = "interaction.talk_grandma";
        public const string OpenMap = "interaction.open_map";
        public const string UnlockPath = "interaction.unlock_path";
    }

    public static class Inventory
    {
        public const string CraftingTitle = "crafting.title";
        public const string Craft = "crafting.craft";
        public const string BouquetsReady = "crafting.bouquets_ready";
        public const string BridgeReady = "crafting.bridge_ready";
        public const string ChestTitle = "chest.title";
        public const string TransferOne = "inventory.transfer_one";
        public const string TransferAll = "inventory.transfer_all";
        public const string NoBuffs = "inventory.no_buffs";
        public const string BridgeBuilt = "crafting.bridge_built";
        public const string MissingLogsOne = "crafting.missing_logs_one";
        public const string MissingLogsMany = "crafting.missing_logs_many";
        public const string AncientRelicOne = "chest.ancient_relic_one";
        public const string AncientRelicMany = "chest.ancient_relic_many";
        public const string OpenChest = "interaction.open_chest";
        public const string BuildBridge = "interaction.build_bridge";
        public const string ItemsCollected = "summary.items_collected";
        public const string ItemsCrafted = "summary.items_crafted";
        public const string ItemsLost = "summary.items_lost";
    }

    public static class Items
    {
        public const string Flower = "flower.name";
        public const string Branch = "branch.name";
        public const string Coin = "coin.name";
        public const string Meat = "meat.name";
        public const string Bouquet = "bouquet.name";
        public const string Log = "log.name";
        public const string PurificationFragment = "purification_fragment.name";
        public const string RunicKey = "runic_key.name";
        public const string AncestralTalisman = "ancestral_talisman.name";
        public const string Bestiary = "bestiary.name";
        public const string Map = "map.name";
        public const string AncientRelic = "ancient_relic.name";
        public const string AncestralNecklace = "ancestral_necklace.name";
        public const string AgilityPotion = "agility_potion.name";
        public const string LuckPotion = "luck_potion.name";

        public static class Descriptions
        {
            public const string Flower = "flower.description";
            public const string Branch = "branch.description";
            public const string Coin = "coin.description";
            public const string Meat = "meat.description";
            public const string Bouquet = "bouquet.description";
            public const string Log = "log.description";
            public const string PurificationFragment = "purification_fragment.description";
            public const string RunicKey = "runic_key.description";
            public const string AncestralTalisman = "ancestral_talisman.description";
            public const string Bestiary = "bestiary.description";
            public const string Map = "map.description";
            public const string AncientRelic = "ancient_relic.description";
            public const string AncestralNecklace = "ancestral_necklace.description";
            public const string AgilityPotion = "agility_potion.description";
            public const string LuckPotion = "luck_potion.description";
        }

        public static class Categories
        {
            public const string CraftingResource = "category.crafting_resource";
            public const string SaleItem = "category.sale_item";
            public const string Consumable = "category.consumable";
            public const string QuestItem = "category.quest_item";
            public const string PurificationItem = "category.purification_item";
            public const string HelpItem = "category.help_item";
            public const string ProtectionItem = "category.protection_item";
            public const string PermanentUpgrade = "category.permanent_upgrade";
        }
    }

    public static class Zones
    {
        public const string MomHouse = "mom_house";
        public const string Forest = "forest";
        public const string GrandmaHouse = "grandma_house";
        public const string ForgottenCrossroads = "forgotten_crossroads";
        public const string FlowerField = "flower_field";
        public const string Ruins = "ruins";
        public const string Swamp = "swamp";
        public const string Village = "village";
        public const string Camp = "camp";
        public const string River = "river";
        public const string WolfDen = "wolf_den";
        public const string Unknown = "unknown";
        public const string NameSuffix = ".name";
        public const string TypeSuffix = ".type";
        public const string DescriptionSuffix = ".description";
        public const string CampWolf = "camp.description.wolf";
        public const string CampOwl = "camp.description.owl";
        public const string CampOther = "camp.description.other";
    }
}

