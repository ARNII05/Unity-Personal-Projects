using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Video;

public class RadarUI : MonoBehaviour
{
    public static RadarUI Instance { get; private set; }

    private GameObject radarUI;
    
    private AudioSource radarAudioSource;
    private VideoPlayer videoPlayer;
    private TextMeshProUGUI infoText, enemyStatusText;

    private Player playerWithRadar, otherPlayer;

    private Wolf wolf;

    private Owl owl;

    private int totalFragments = 0;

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

        radarUI = transform.Find("RadarUI").gameObject;
        radarUI.SetActive(false);
        radarAudioSource = radarUI.transform.Find("AudioSource").GetComponent<AudioSource>();
        videoPlayer = radarUI.transform.Find("ScreenMask").GetComponent<VideoPlayer>();
        infoText = videoPlayer.transform.Find("InfoText").GetComponent<TextMeshProUGUI>();
        enemyStatusText = videoPlayer.transform.Find("StatusText").GetComponent<TextMeshProUGUI>();
        videoPlayer.Prepare();
    }

    public void Init(Player player)
    {
        playerWithRadar = player;
        otherPlayer = MapManager.instance.GetOtherPlayer(player);
        UpdateRadar();

        playerWithRadar.NetworkMapPos.OnValueChanged += OnPlayerAndWolfPosChanged;

        if (MapManager.instance.enemyType == EnemyType.Wolf)
        {
            wolf.NetworkPosition.OnValueChanged += OnPlayerAndWolfPosChanged;
            wolf.wolfState.OnValueChanged += OnWolfStateChanged;
            return;
        }

        owl.State.OnValueChanged += OnOwlStateChanged;
    }

    private void OnPlayerAndWolfPosChanged(Vector2Int oldPos, Vector2Int newPos)
    {
        UpdateRadar();
    }

    private void OnWolfStateChanged(WolfState oldState, WolfState newState)
    {
        UpdateRadar();
    }

    private void OnOwlStateChanged(OwlState oldState, OwlState newState)
    {
        UpdateRadar();
    }

    private void OnVideoPrepared(VideoPlayer vp)
    {
        vp.Play();
        radarAudioSource.Play();
        vp.prepareCompleted -= OnVideoPrepared;
    }

    public void ToggleRadar()
    {
        if (radarUI.activeSelf)
            OnClose();
        else
            OnOpen();
    }

    private void OnOpen()
    {
        playerWithRadar.SetState(PlayerState.UsingRadar);

        radarUI.SetActive(true);

        if (videoPlayer.isPrepared)
        {
            videoPlayer.Play();
            radarAudioSource.Play();
        }
        else
        {
            videoPlayer.prepareCompleted += OnVideoPrepared;
            videoPlayer.Prepare();
        }
    }

    private void OnClose()
    {
        radarUI.SetActive(false);

        videoPlayer.Pause();
        radarAudioSource.Pause();

        playerWithRadar.SetState(PlayerState.Normal);
    }

    public void StopVideoAndSound()
    {
        videoPlayer.Pause();
        radarAudioSource.Pause();
    }

    public void PlayVideoAndSound()
    {
        videoPlayer.Play();
        radarAudioSource.Play();
    }

    private void UpdateRadar()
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
        UpdateWolfDistanceText();
        UpdateWolfStatusText();
    }

    private void UpdateOwlInfo()
    {
        infoText.color = Color.white;
        videoPlayer.playbackSpeed = 1f;
        radarAudioSource.pitch = 1f;

        UpdateOwlStatus();
        UpdateOwlExtraInfo();

        playerWithRadar.GetPurificationsFragmentsRpc();
    }

    private void UpdateOwlStatus()
    {
        enemyStatusText.color = Color.white;

        switch (owl.State.Value)
        {
            case OwlState.Resting:
                enemyStatusText.text = "Descansando";
                break;

            case OwlState.WaitingForPurification:
                enemyStatusText.text = "Esperando la purificación";
                enemyStatusText.color = Color.purple;
                break;
        }
    }

    private void UpdateOwlExtraInfo()
    {
        bool isCurseActive = owl.State.Value == OwlState.WaitingForPurification;

        infoText.text = !isCurseActive
            ? "Sin maldición"
            : $"{totalFragments} / {CraftingSystem.purificationFragmentsForPurificationAmulet}";
    }

    public void SetTotalFragments(int totalFragments)
    {
        this.totalFragments = totalFragments;
        UpdateOwlExtraInfo();
    }

    private void UpdateWolfDistanceText()
    {
        int distance = Mathf.Abs(playerWithRadar.NetworkMapPos.Value.y - wolf.NetworkPosition.Value.y)
            + Mathf.Abs(playerWithRadar.NetworkMapPos.Value.x - wolf.NetworkPosition.Value.x);

        infoText.text = distance switch
        {
            <= 1 => "Al acecho",
            <= 3 => "Cerca",
            <= 5 => "Lobo detectado",
            _ => "Sin rastro"
        };
        infoText.color = distance switch
        {
            <= 1 => Color.red,
            <= 3 => Color.orange,
            <= 5 => Color.yellow,
            _ => Color.green
        };
        videoPlayer.playbackSpeed = distance switch
        {
            <= 1 => 2,
            <= 3 => 1.5f,
            <= 5 => 1.25f,
            _ => 1
        };
        radarAudioSource.pitch = distance switch
        {
            <= 1 => 2,
            <= 3 => 1.5f,
            <= 5 => 1.25f,
            _ => 1
        };
    }

    private void UpdateWolfStatusText()
    {
        enemyStatusText.color = Color.white;
        
        switch (wolf.wolfState.Value)
        {
            case WolfState.MovingRandom:
                enemyStatusText.text = "Merodeando";
                break;

            case WolfState.MovingToPlayer:
                enemyStatusText.text = "Persiguiendo a un jugador";
                enemyStatusText.color = Color.red;
                break;

            case WolfState.MovingToDen:
                enemyStatusText.text = "Regresando a la cueva";
                enemyStatusText.color = new Color32(229, 173, 69, 255);
                break;
        }
    }
}
