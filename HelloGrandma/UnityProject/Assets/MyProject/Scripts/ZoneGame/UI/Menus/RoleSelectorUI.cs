using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class RoleSelectorUI : MonoBehaviour
{
    private static readonly WaitForSeconds _waitForSeconds2 = new(2f);

    public static RoleSelectorUI Instance { get; private set; }

    public bool IsPlayerInitialized => player != null;
    
    private CanvasGroup canvasGroup;

    private GameObject background, gardenerRoleObject, builderRoleObject;
    private GameObject roleLobbyUI, startGameObj, player1Box, 
        player2Box, copyCodeBtn, codeSavedObj;
    private TextMeshProUGUI relayCodeText;

    private Player player;
    private Player otherPlayer;

    private bool gameStarted = false, roleSelectorInitialized = false;

    private Coroutine codeSavedCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        roleLobbyUI = transform.Find("RoleLobbyUI").gameObject;
        background = roleLobbyUI.transform.Find("Background").gameObject;
        gardenerRoleObject = roleLobbyUI.transform.Find("GardenerRole").gameObject;
        builderRoleObject = roleLobbyUI.transform.Find("BuilderRole").gameObject;
        copyCodeBtn = roleLobbyUI.transform.Find("CopyCodeBtn").gameObject;
        startGameObj = roleLobbyUI.transform.Find("StartGameButton").gameObject;
        canvasGroup = startGameObj.GetComponentInChildren<CanvasGroup>();
        relayCodeText = roleLobbyUI.transform.Find("RelayCodeText").GetComponent<TextMeshProUGUI>();
        codeSavedObj = roleLobbyUI.transform.Find("CodeSavedText").gameObject;
        player1Box = builderRoleObject.transform.Find("Player1Box").gameObject;
        player2Box = gardenerRoleObject.transform.Find("Player2Box").gameObject;

        roleLobbyUI.SetActive(false);
        codeSavedObj.SetActive(false);
    }

    public void InitPlayer(Player player)
    {
        this.player = player;
    }

    public GameObject GetGardenerRoleObject()
    {
        return gardenerRoleObject;
    }

    public GameObject GetBuilderRoleObject()
    {
        return builderRoleObject;
    }

    public void InitRoleSelector()
    {
        if (player == null)
            return;

        UpdateOtherPlayer();

        if (!roleSelectorInitialized)
        {
            player.SetState(PlayerState.SelectingRole);

            player.Role.OnValueChanged += OnRoleChanged;

            roleLobbyUI.SetActive(true);
            background.SetActive(true);
            startGameObj.SetActive(NetworkManager.Singleton.IsServer);
            relayCodeText.gameObject.SetActive(NetworkManager.Singleton.IsServer);
            copyCodeBtn.SetActive(NetworkManager.Singleton.IsServer);

            if (NetworkManager.Singleton.IsServer)
                RefreshRelayCode();

            roleSelectorInitialized = true;
        }

        RefreshPlayers();
    }

    public void CopyRelayCode()
    {
        GUIUtility.systemCopyBuffer = RelayManager.CurrentJoinCode;
        ShowCodeSavedText();
    }

    private void ShowCodeSavedText()
    {
        if (codeSavedCoroutine != null)
            StopCoroutine(codeSavedCoroutine);

        codeSavedCoroutine = StartCoroutine(ShowCodeSavedTextCoroutine());
    }

    private IEnumerator ShowCodeSavedTextCoroutine()
    {
        codeSavedObj.SetActive(true);
        
        yield return _waitForSeconds2;
        
        codeSavedObj.SetActive(false);
        codeSavedCoroutine = null;
    }

    public void RefreshPlayers()
    {
        if (!roleSelectorInitialized)
            return;

        UpdateOtherPlayer();
        UpdateStartButton();
        UpdatePlayerBoxes();
        RefreshRoleSelections();
    }

    private void RefreshRoleSelections()
    {
        foreach (Player targetPlayer in PlayerManager.Instance.Players)
            RefreshPlayerRole(targetPlayer);
    }

    private void RefreshPlayerRole(Player targetPlayer)
    {
        if (player == null || targetPlayer == null)
            return;

        PlayerRole currentRole = targetPlayer.Role.Value;

        if (currentRole == PlayerRole.None)
        {
            // Keep the initial "not selected" label localized before either player chooses a role.
            CommonActions(
                targetPlayer.OwnerClientId,
                PlayerRole.None,
                SelectionRolType.Deselect
            );
            return;
        }

        // Rebuild the role label for both players. The local player's role
        // can be selected before this UI finishes initializing, so its
        // original selection RPC may have arrived too early to update it.
        CommonActions(
            targetPlayer.OwnerClientId,
            currentRole,
            SelectionRolType.Select
        );

        if (targetPlayer == player)
        {
            targetPlayer.RefreshSamePlayerRole(currentRole);
        }
        else
        {
            player.RefreshDifferentPlayerRole(
                currentRole,
                GetPlayerDisplayName(targetPlayer)
            );
        }
    }

    private void UpdateOtherPlayer()
    {
        PlayerManager playerManager = PlayerManager.Instance;
        Player newOtherPlayer = playerManager?.GetOtherPlayer(player);

        if (newOtherPlayer == null && player != null &&
            playerManager?.GetPlayerById(player.OwnerClientId) == player)
            ClearDisconnectedPlayerRole();

        if (otherPlayer == newOtherPlayer)
            return;

        if (otherPlayer != null)
            otherPlayer.Role.OnValueChanged -= OnRoleChanged;

        otherPlayer = newOtherPlayer;

        if (otherPlayer != null)
            otherPlayer.Role.OnValueChanged += OnRoleChanged;
    }

    private void ClearDisconnectedPlayerRole()
    {
        if (player == null)
            return;

        PlayerRole localRole = player.Role.Value;

        if (localRole != PlayerRole.Gardener)
            SetRoleTextBox(gardenerRoleObject, false);

        if (localRole != PlayerRole.Builder)
            SetRoleTextBox(builderRoleObject, false);

        Player hostPlayer = PlayerManager.Instance.ServerPlayer;
        GameObject disconnectedPlayerBox = hostPlayer == null
            ? player1Box
            : player2Box;

        TextMeshProUGUI roleNameText = disconnectedPlayerBox.transform
            .GetChild(0)
            .Find("RolName")
            .GetComponent<TextMeshProUGUI>();

        roleNameText.text = GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Role.None);
    }

    private void OnRoleChanged(PlayerRole previousValue, PlayerRole newValue)
    {
        UpdateStartButton();
        UpdatePlayerBoxes();
    }

    private void UpdateStartButton()
    {
        bool bothReady = otherPlayer != null &&
                         player.Role.Value != PlayerRole.None &&
                         otherPlayer.Role.Value != PlayerRole.None &&
                         PlayerManager.Instance.ArePlayersMapReady;

        canvasGroup.alpha = bothReady ? 1 : 0.4f;
        canvasGroup.interactable = bothReady;
        canvasGroup.blocksRaycasts = bothReady;
    }

    public void SwapBox(GameObject mainObject, bool selected)
    {
        mainObject.transform.Find("ConfirmButton").gameObject.SetActive(!selected);
        mainObject.transform.Find("CancelButton").gameObject.SetActive(selected);
    }

    public void SetRoleTextBox(GameObject mainObject, bool selected, string text = "")
    {
        TextMeshProUGUI textObject = mainObject.transform.Find("SelectedText").GetComponent<TextMeshProUGUI>();
        textObject.text = text;
        textObject.gameObject.SetActive(selected);
        
        GameObject confirmButton = mainObject.transform.Find("ConfirmButton").gameObject;
        confirmButton.SetActive(!selected);
    }

    public void CommonActions(
        ulong playerId,
        PlayerRole playerRole,
        SelectionRolType selectionRolType)
    {
        Player playerWhoCalled = PlayerManager.Instance.GetPlayerById(playerId);
        if (playerWhoCalled == null)
            return;

        bool isSelectionType = selectionRolType == SelectionRolType.Select;

        bool isPlayer1 = playerWhoCalled.OwnerClientId == NetworkManager.ServerClientId;

        GameObject box = isPlayer1 ? player1Box : player2Box;

        Transform child = box.transform.GetChild(0);

        Transform roleName = child.Find("RolName");

        TextMeshProUGUI playerRolNameText =
            roleName.GetComponent<TextMeshProUGUI>();

        playerRolNameText.text = isSelectionType
            ? GameLocalization.Get(
                LocalizationKeys.UITable,
                playerRole == PlayerRole.Builder
                    ? LocalizationKeys.Role.Builder
                    : LocalizationKeys.Role.Gardener)
            : GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Role.None);
    }

    public void UpdatePlayerBoxes()
    {
        TextMeshProUGUI player1NameText = player1Box.transform.GetChild(0)
            .Find("PlayerName").GetComponent<TextMeshProUGUI>();

        TextMeshProUGUI player2NameText = player2Box.transform.GetChild(0)
            .Find("PlayerName").GetComponent<TextMeshProUGUI>();

        PlayerManager playerManager = PlayerManager.Instance;
        Player player1 = playerManager?.ServerPlayer;
        Player player2 = player1 != null ? playerManager.ClientPlayer : null;

        player1NameText.text = GetPlayerDisplayName(player1);
        player2NameText.text = GetPlayerDisplayName(player2);
    }

    public static string GetPlayerDisplayName(Player targetPlayer)
    {
        if (targetPlayer == null)
        {
            return GameLocalization.Get(
                LocalizationKeys.UITable,
                LocalizationKeys.Role.WaitingPlayer);
        }

        if (!string.IsNullOrWhiteSpace(targetPlayer.name))
            return targetPlayer.name;

        string fallbackKey = targetPlayer.OwnerClientId == NetworkManager.ServerClientId
            ? LocalizationKeys.Role.PlayerOne
            : LocalizationKeys.Role.PlayerTwo;

        return GameLocalization.Get(LocalizationKeys.UITable, fallbackKey);
    }

    public void StartGame()
    {
        if (!gameStarted && NetworkManager.Singleton.IsServer)
            gameStarted = GameManager.Instance.TryStartGame();
    }
    
    public void CloseLobby()
    {
        roleLobbyUI.SetActive(false);
        background.SetActive(false);
    }

    public void SelectGardener()
    {
        player.SelectRoleServerRpc(PlayerRole.Gardener);
    }

    public void SelectBuilder()
    {
        player.SelectRoleServerRpc(PlayerRole.Builder);
    }

    public void DeselectGardener()
    {
        player.DeselectRoleServerRpc(PlayerRole.Gardener);
    }
    public void DeselectBuilder()
    {
        player.DeselectRoleServerRpc(PlayerRole.Builder);
    }

    private void RefreshRelayCode()
    {
        if (relayCodeText == null ||
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer)
            return;

        relayCodeText.text = GameLocalization.Get(
            LocalizationKeys.UITable,
            LocalizationKeys.Role.JoinCode,
            RelayManager.CurrentJoinCode);
    }

    private void OnLocaleChanged(Locale locale)
    {
        RefreshPlayers();
        RefreshRelayCode();
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

        if (player != null)
            player.Role.OnValueChanged -= OnRoleChanged;

        if (otherPlayer != null)
            otherPlayer.Role.OnValueChanged -= OnRoleChanged;

        if (Instance == this)
            Instance = null;
    }
}
