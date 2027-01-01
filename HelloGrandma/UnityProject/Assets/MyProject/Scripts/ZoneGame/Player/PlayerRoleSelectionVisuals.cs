
using UnityEngine;

[RequireComponent(typeof(Player))]
public class PlayerRoleSelectionVisuals : MonoBehaviour
{
    public void UpdateSamePlayer(
        PlayerRole playerRole,
        SelectionRolType selectionRolType)
    {
        bool isGardener = playerRole == PlayerRole.Gardener;

        GameObject roleObject = isGardener
            ? RoleSelectorUI.Instance.GetGardenerRoleObject()
            : RoleSelectorUI.Instance.GetBuilderRoleObject();

        switch (selectionRolType)
        {
            case SelectionRolType.Select:
                RoleSelectorUI.Instance.SwapBox(roleObject, true);
                break;

            case SelectionRolType.Deselect:
                RoleSelectorUI.Instance.SwapBox(roleObject, false);
                break;
        }
    }

    public void UpdateDifferentPlayer(
        PlayerRole playerRole,
        SelectionRolType selectionRolType,
        string playerName)
    {
        bool isGardener = playerRole == PlayerRole.Gardener;

        GameObject roleObject = isGardener
            ? RoleSelectorUI.Instance.GetGardenerRoleObject()
            : RoleSelectorUI.Instance.GetBuilderRoleObject();

        switch (selectionRolType)
        {
            case SelectionRolType.Select:
                string roleName = GameLocalization.Get(
                    LocalizationKeys.UITable,
                    isGardener
                        ? LocalizationKeys.Role.Gardener
                        : LocalizationKeys.Role.Builder);

                string selectionMessage = GameLocalization.Get(
                    LocalizationKeys.UITable,
                    LocalizationKeys.Role.SelectionMessage,
                    playerName,
                    roleName);

                RoleSelectorUI.Instance.SetRoleTextBox(
                    roleObject,
                    true,
                    selectionMessage
                );
                break;

            case SelectionRolType.Deselect:
                RoleSelectorUI.Instance.SetRoleTextBox(
                    roleObject,
                    false
                );
                break;
        }
    }
}
