using TMPro;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class BestiaryUI : MonoBehaviour
{
    public static BestiaryUI Instance { get; private set; }

    private GameObject bestiaryUI, owlObj, wolfObj;
    
    private TextMeshProUGUI infoText, enemyStatusText, extraInfoText;

    private Player playerWithBestiary;
    private Player otherPlayer;

    private Wolf wolf;

    private Owl owl;

    private int totalFragments = 0;

    private Inventory wolfDenInventory;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        wolf = EnemyManager.Instance.Wolf;
        owl = EnemyManager.Instance.Owl;

        bestiaryUI = transform.Find("BestiaryUI").gameObject;
        owlObj = bestiaryUI.transform.Find("Owl").gameObject;
        wolfObj = bestiaryUI.transform.Find("Wolf").gameObject;

        bestiaryUI.SetActive(false);
        owlObj.SetActive(false);
        wolfObj.SetActive(false);
    }

    public void Init(Player player)
    {
        UnsubscribeEvents();

        playerWithBestiary = player;
        SetupEnemyUI();
        otherPlayer = PlayerManager.Instance.GetOtherPlayer(playerWithBestiary);
        UpdateBestiary();
        UpdatePurificationFragments();

        playerWithBestiary.NetworkMapPos.OnValueChanged += OnNetworkVariableChanged;
        otherPlayer.NetworkMapPos.OnValueChanged += OnNetworkVariableChanged;

        if (MapManager.Instance.enemyType == EnemyType.Wolf)
        {
            InitWolfDenInventory();

            wolf.NetworkPosition.OnValueChanged += OnNetworkVariableChanged;
            wolf.wolfState.OnValueChanged += OnNetworkVariableChanged;
            return;
        }

        owl.State.OnValueChanged += OnNetworkVariableChanged;
        owl.OnCursedZonesCountChanged += OnNetworkVariableChanged;
        
        playerWithBestiary.inventory.OnInventoryChanged += UpdatePurificationFragments;
        otherPlayer.inventory.OnInventoryChanged += UpdatePurificationFragments;
    }

    private void SetupEnemyUI()
    {
        bool isWolf = MapManager.Instance.enemyType == EnemyType.Wolf;

        wolfObj.SetActive(isWolf);
        owlObj.SetActive(!isWolf);

        Transform enemyObj = isWolf
            ? wolfObj.transform
            : owlObj.transform;

        infoText = enemyObj.Find("InfoText").GetComponent<TextMeshProUGUI>();

        enemyStatusText = enemyObj.Find("EnemyStatusText")
            .GetComponent<TextMeshProUGUI>();

        extraInfoText = enemyObj.Find("ExtraInfoText")
            .GetComponent<TextMeshProUGUI>();
    }

    private void InitWolfDenInventory()
    {
        Vector2Int pos = MapManager.Instance.wolfDenPos;

        wolfDenInventory =
            MapManager.Instance.map[pos.y, pos.x].chestInventory;

        wolfDenInventory.OnInventoryChanged -= UpdateWolfExtraInfo;
        wolfDenInventory.OnInventoryChanged += UpdateWolfExtraInfo;

        UpdateWolfExtraInfo();
    }

    private void UpdatePurificationFragments()
    {
        if (playerWithBestiary != null && playerWithBestiary.IsOwner)
            playerWithBestiary.GetPurificationsFragmentsRpc();
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (playerWithBestiary != null)
            UpdateBestiary();
    }

    private void OnNetworkVariableChanged<T>(T oldValue, T newValue)
    {
        UpdateBestiary();
    }

    public void ToggleBestiary()
    {
        if (bestiaryUI.activeSelf)
            OnClose();
        else
            OnOpen();
    }

    private void OnOpen()
    {
        AudioManager.Instance.PlaySFXSound(GameSounds.GetSFXSound(SFXType.BestiaryOpen));

        playerWithBestiary.SetState(PlayerState.UsingBestiary);

        bestiaryUI.SetActive(true);
    }

    private void OnClose()
    {
        bestiaryUI.SetActive(false);

        playerWithBestiary.SetState(PlayerState.Normal);
    }

    private void UpdateBestiary()
    {
        switch (MapManager.Instance.enemyType)
        {
            case EnemyType.Wolf:
                UpdateWolfInfo();
                break;
            
            case EnemyType.Owl:
                UpdateOwlInfo();
                break;

            default:
                Debug.LogWarning("Main enemy is None");
                break;
        }
    }

    private void UpdateWolfInfo()
    {
        UpdateWolfStatusText();
        UpdateWolfDistanceText();
        UpdateWolfExtraInfo();
    }

    private void UpdateOwlInfo()
    {
        UpdateOwlStatus();
        UpdateOwlExtraInfo();
    }

    private void UpdateOwlStatus()
    {
        bool isCurseActive = owl.State.Value is OwlState.WaitingForPurification;
        bool isCursing = owl.State.Value is OwlState.Cursing;

        enemyStatusText.text = owl.State.Value switch
        {
            OwlState.Resting => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.OwlResting),
            OwlState.WaitingForPurification => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.OwlWaiting),
            OwlState.Cursing => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.OwlCursing),
            _ => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.OwlUnknown)
        };

        enemyStatusText.color = isCurseActive || isCursing
            ? new Color32(217, 75, 168, 255)
            : Color.white;

        infoText.SetText("{0}", owl.CursedZonesCount);

        infoText.color = Color.white;
    }

    private void UpdateOwlExtraInfo()
    {
        extraInfoText.SetText(
            "{0} / {1}",
            totalFragments,
            CraftingSystem.purificationFragmentsForPurificationAmulet
        );

        extraInfoText.color = Color.white;
    }

    public void SetTotalFragments(int totalFragments)
    {
        this.totalFragments = totalFragments;
        UpdateOwlExtraInfo();
    }

    private void UpdateWolfStatusText()
    {
        enemyStatusText.text = wolf.wolfState.Value switch
        {
            WolfState.MovingRandom => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.WolfRoaming),
            WolfState.MovingToPlayer => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.WolfChasing),
            WolfState.MovingToDen => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.WolfReturning),
            _ => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.WolfUnknown)
        };

        enemyStatusText.color = wolf.wolfState.Value switch
        {
            WolfState.MovingToPlayer => new Color32(196, 60, 60, 255),
            WolfState.MovingToDen => new Color32(199, 122, 22, 255),
            _ => Color.white
        };
    }

    private void UpdateWolfDistanceText()
    {
        int distance = GridUtils.ManhattanDistance(
            playerWithBestiary.NetworkMapPos.Value,
            wolf.NetworkPosition.Value
        );

        infoText.text = distance switch
        {
            <= 1 => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.WolfStalking),
            <= 3 => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.WolfNear),
            <= 5 => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.WolfDetected),
            _ => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Bestiary.WolfNoTrace)
        };

        infoText.color = distance switch
        {
            <= 1 => new Color32(196, 60, 60, 255),
            <= 5 => new Color32(199, 122, 22, 255),
            _ => Color.white
        };
    }

    private void UpdateWolfExtraInfo()
    {
        if (wolfDenInventory == null)
            return;

        int totalItems = 0;

        foreach (InventorySlot slot in wolfDenInventory.Items)
            totalItems += slot.Amount;

        extraInfoText.SetText("{0}", totalItems);
        extraInfoText.color = Color.white;
    }

    private void UnsubscribeEvents()
    {
        if (playerWithBestiary != null)
        {
            playerWithBestiary.NetworkMapPos.OnValueChanged -= OnNetworkVariableChanged;
            playerWithBestiary.inventory.OnInventoryChanged -= UpdatePurificationFragments;
        }

        if (otherPlayer != null)
        {
            otherPlayer.NetworkMapPos.OnValueChanged -= OnNetworkVariableChanged;
            otherPlayer.inventory.OnInventoryChanged -= UpdatePurificationFragments;
        }

        if (wolf != null)
        {
            wolf.NetworkPosition.OnValueChanged -= OnNetworkVariableChanged;
            wolf.wolfState.OnValueChanged -= OnNetworkVariableChanged;
        }

        if (owl != null)
        {
            owl.State.OnValueChanged -= OnNetworkVariableChanged;
            owl.OnCursedZonesCountChanged -= OnNetworkVariableChanged;
        }

        if (wolfDenInventory != null)
        {
            wolfDenInventory.OnInventoryChanged -= UpdateWolfExtraInfo;
            wolfDenInventory = null;
        }
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        UnsubscribeEvents();
    }
}
