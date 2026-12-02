using TMPro;
using UnityEngine;
using UnityEngine.Video;

public class BookUI : MonoBehaviour
{
    public static BookUI Instance { get; private set; }

    private GameObject bookUI, owlObj, wolfObj;
    
    private TextMeshProUGUI infoText, enemyStatusText, extraInfoText;

    private Player playerWithBook;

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

    void Start()
    {
        wolf = GameObject.Find("WolfManager").GetComponent<Wolf>();
        owl = GameObject.Find("OwlManager").GetComponent<Owl>();

        bookUI = transform.Find("BookUI").gameObject;
        owlObj = bookUI.transform.Find("Owl").gameObject;
        wolfObj = bookUI.transform.Find("Wolf").gameObject;
        
        bookUI.SetActive(false);
        owlObj.SetActive(false);
        wolfObj.SetActive(false);

        if (MapManager.instance.enemyType == EnemyType.Wolf)
        {
            wolfObj.SetActive(true);
            infoText = wolfObj.transform.Find("InfoText").GetComponent<TextMeshProUGUI>();
            enemyStatusText = wolfObj.transform.Find("EnemyStatusText").GetComponent<TextMeshProUGUI>();
            extraInfoText = wolfObj.transform.Find("ExtraInfoText").GetComponent<TextMeshProUGUI>();
            return;
        }
        
        if (MapManager.instance.enemyType == EnemyType.Owl)
        {
            owlObj.SetActive(true);
            infoText = owlObj.transform.Find("InfoText").GetComponent<TextMeshProUGUI>();
            enemyStatusText = owlObj.transform.Find("EnemyStatusText").GetComponent<TextMeshProUGUI>();
            extraInfoText = owlObj.transform.Find("ExtraInfoText").GetComponent<TextMeshProUGUI>();
        }
    }

    public void Init(Player player)
    {
        playerWithBook = player;
        Player otherPlayer = MapManager.instance.GetOtherPlayer(playerWithBook);
        UpdateBook();

        playerWithBook.NetworkMapPos.OnValueChanged += OnPlayerAndWolfPosChanged;
        otherPlayer.NetworkMapPos.OnValueChanged += OnPlayerAndWolfPosChanged;

        if (MapManager.instance.enemyType == EnemyType.Wolf)
        {
            InitWolfDenInventory();

            wolf.NetworkPosition.OnValueChanged += OnPlayerAndWolfPosChanged;
            wolf.wolfState.OnValueChanged += OnWolfStateChanged;
            return;
        }

        owl.State.OnValueChanged += OnOwlStateChanged;
    }

    private void InitWolfDenInventory()
    {
        Vector2Int pos = MapManager.Instance.wolfDenPos;

        wolfDenInventory =
            MapManager.Instance.map[pos.y, pos.x].chestInventory;

        wolfDenInventory.OnInventoryChanged += UpdateWolfExtraInfo;

        UpdateWolfExtraInfo();
    }

    private void OnPlayerAndWolfPosChanged(Vector2Int oldPos, Vector2Int newPos)
    {
        UpdateBook();
    }

    private void OnWolfStateChanged(WolfState oldState, WolfState newState)
    {
        UpdateBook();
    }

    private void OnOwlStateChanged(OwlState oldState, OwlState newState)
    {
        UpdateBook();
    }

    public void ToggleRadar()
    {
        if (bookUI.activeSelf)
            OnClose();
        else
            OnOpen();
    }

    private void OnOpen()
    {
        playerWithBook.SetState(PlayerState.UsingBook);

        bookUI.SetActive(true);
    }

    private void OnClose()
    {
        bookUI.SetActive(false);

        playerWithBook.SetState(PlayerState.Normal);
    }

    private void UpdateBook()
    {
        switch (MapManager.instance.enemyType)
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

        playerWithBook.GetPurificationsFragmentsRpc();
    }

    private void UpdateOwlStatus()
    {
        bool isCurseActive = owl.State.Value == OwlState.WaitingForPurification;

        enemyStatusText.text = owl.State.Value switch
        {
            OwlState.Resting => "Descansando",
            OwlState.WaitingForPurification => "Esperando la purificación",
            _ => "Desconocido"
        };

        enemyStatusText.color = isCurseActive
            ? new Color32(217, 75, 168, 255)
            : Color.white;

        infoText.text = isCurseActive ? "Activa" : "Inactiva";

        infoText.color = isCurseActive
            ? new Color32(217, 75, 168, 255)
            : Color.white;
    }

    private void UpdateOwlExtraInfo()
    {
        extraInfoText.text =
            $"{totalFragments} / {CraftingSystem.purificationFragmentsForPurificationAmulet}";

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
            WolfState.MovingRandom => "Merodeando",
            WolfState.MovingToPlayer => "Persiguiendo a un jugador",
            WolfState.MovingToDen => "Regresando a la cueva",
            _ => "Desconocido"
        };

        enemyStatusText.color = wolf.wolfState.Value switch
        {
            WolfState.MovingToPlayer => new Color32(196, 60, 60, 255),
            WolfState.MovingToDen => new Color32(255, 213, 79, 255),
            _ => Color.white
        };
    }

    private void UpdateWolfDistanceText()
    {
        int distance =
            Mathf.Abs(playerWithBook.NetworkMapPos.Value.y - wolf.NetworkPosition.Value.y) +
            Mathf.Abs(playerWithBook.NetworkMapPos.Value.x - wolf.NetworkPosition.Value.x);

        infoText.text = distance switch
        {
            <= 1 => "Al acecho",
            <= 3 => "Cerca",
            <= 5 => "Lobo detectado",
            _ => "Sin rastro"
        };

        infoText.color = distance switch
        {
            <= 1 => new Color32(196, 60, 60, 255),
            <= 5 => new Color32(255, 213, 79, 255),
            _ => Color.white
        };
    }

    private void UpdateWolfExtraInfo()
    {
        if (wolfDenInventory == null)
            return;

        int totalItems = 0;

        foreach (InventorySlot slot in wolfDenInventory.items)
            totalItems += slot.Amount;

        extraInfoText.text = totalItems.ToString();

        extraInfoText.color = Color.white;
    }

    private void OnDestroy()
    {
        if (wolfDenInventory != null)
            wolfDenInventory.OnInventoryChanged -= UpdateWolfExtraInfo;
    }
}
