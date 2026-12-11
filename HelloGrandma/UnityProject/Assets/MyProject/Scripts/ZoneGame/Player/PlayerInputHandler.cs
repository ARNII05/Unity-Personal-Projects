using Unity.VisualScripting;
using UnityEngine;

[RequireComponent(typeof(Player))]
public class PlayerInputHandler : MonoBehaviour
{
    private Player player;
    private ZoneGameControls controls;

    private void Awake()
    {
        player = GetComponent<Player>();
    }

    public void Initialize(ZoneGameControls playerControls)
    {
        controls = playerControls;
    }

    public void HandleInput()
    {
        if (controls == null)
            return;

        if (ClosePanelsWithEsc())
            return;

        switch (player.LocalState)
        {
            case PlayerState.Normal:
                HandleNormalInput();
                break;

            case PlayerState.ChestInventory:
                if (controls.Gameplay.Interact.WasPressedThisFrame())
                    player.CloseChest();
                break;

            case PlayerState.ForgottenCrossroadsMapUI:
                if (controls.Gameplay.Interact.WasPressedThisFrame())
                    ForgottenCrossroadsMapUI.Instance.CloseMap();
                break;

            case PlayerState.Inventory:
                if (controls.Gameplay.Inventory.WasPressedThisFrame())
                    player.CloseInventory();
                break;

            case PlayerState.BuffsUI:
                if (controls.Gameplay.Buffs.WasPressedThisFrame())
                    player.CloseBuffsUI();
                break;

            case PlayerState.UsingMap:
                if (controls.Gameplay.InitialObj.WasPressedThisFrame())
                    MapUI.Instance.ToggleMap();
                break;

            case PlayerState.UsingBestiary:
                if (controls.Gameplay.InitialObj.WasPressedThisFrame())
                    BestiaryUI.Instance.ToggleRadar();
                break;
        }
    }

    private bool ClosePanelsWithEsc()
    {
        if (!controls.Gameplay.Esc.WasPressedThisFrame())
            return false;

        switch (player.LocalState)
        {
            case PlayerState.Normal:
                player.OpenPauseMenu();
                break;

            case PlayerState.PauseMenu:
                player.ClosePauseMenu();
                break;

            case PlayerState.ChestInventory:
                player.CloseChest();
                break;

            case PlayerState.Inventory:
                player.CloseInventory();
                break;

            case PlayerState.BuffsUI:
                player.CloseBuffsUI();
                break;

            case PlayerState.UsingMap:
                MapUI.Instance.ToggleMap();
                break;

            case PlayerState.UsingBestiary:
                BestiaryUI.Instance.ToggleRadar();
                break;

            case PlayerState.ForgottenCrossroadsMapUI:
                ForgottenCrossroadsMapUI.Instance.CloseMap();
                break;

            case PlayerState.CaughtByWolf:
                player.CloseWolfUI();
                break;

            case PlayerState.Trade:
                TradeUI.Instance.CloseUI();
                break;

            case PlayerState.InSwamp:
                SwampNetwork.Instance.CloseUI(player);
                break;

            case PlayerState.AncientChestUI:
                AncientChestUI.Instance.HidePanel();
                break;

            case PlayerState.SelectingRole:
                player.OpenPauseMenu();
                break;
            
            case PlayerState.MissingLogsUI:
                MissingLogsUI.Instance.Close();
                break;

            case PlayerState.GrandmaDialogueInteraction:
                GrandmaUI.Instance.CloseUI();
                break;
        }

        return true;
    }

    private void HandleNormalInput()
    {
        if (controls.Gameplay.InitialObj.WasPressedThisFrame() && HandleTabInput())
            return;

        if (controls.Gameplay.Interact.WasPressedThisFrame() && HandleInteractionInput())
            return;

        if (controls.Gameplay.Inventory.WasPressedThisFrame())
        {
            player.OpenInventory();
            return;
        }

        if (controls.Gameplay.Buffs.WasPressedThisFrame())
        {
            player.OpenBuffsUI();
            return;
        }
    }

    private bool HandleTabInput()
    {
        if (player.inventory.GetAmount(ItemType.Bestiary) > 0)
        {
            BestiaryUI.Instance.ToggleRadar();
            return true;
        }

        if (player.inventory.GetAmount(ItemType.Map) > 0)
        {
            MapUI.Instance.ToggleMap();
            return true;
        }

        return false;
    }

    private bool HandleInteractionInput()
    {
        if (player.NearbyObjects.CurrentRiverInteraction != null)
        {
            player.InteractWithRiver();
            return true;
        }

        if (player.NearbyObjects.NearbyChest != null)
        {
            player.OpenChest();
            return true;
        }

        if (player.NearbyObjects.NearbyGrandma != null)
        {
            player.InteractWithGrandma();
            return true;
        }

        if (player.NearbyObjects.ForgottenCrossroads != null)
        {
            ForgottenCrossroadsMapUI.Instance.OpenMap();
            return true;
        }

        if (player.NearbyObjects.tradeCollider != null)
        {
            player.InteractWithTrade();
            return true;
        }

        if (player.NearbyObjects.cursedArea != null)
        {
            player.InteractWithCursedRocks(
                player.NearbyObjects.cursedArea.GetComponentInParent<Protector>().directionType);
            return true;
        }

        return false;
    }
}
