using UnityEngine;

public class UI_MainMenuConfirmWindow : OpenableUIBase
{
	public void Cancel()  => UIManager.ClaimCloseUI(UIType.ToMainMenu);

    public void Confirm()
    {
        UIManager.ClaimOpenScreen(ScreenType.Title, ScreenChangeType.FadeChanger, OnConfirm);
    }

    void OnConfirm()
    {
        BattleManager.ClaimResetAll();
        TileManager.ClaimResetAll();
    }
}
