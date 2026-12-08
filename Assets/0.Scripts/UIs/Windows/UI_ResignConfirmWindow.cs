using UnityEngine;

public class UI_ResignConfirmWindow : OpenableUIBase
{
	public void Cancel()  => UIManager.ClaimCloseUI(UIType.Resign);
    public void Confirm() => UIManager.ClaimOpenScreen(ScreenType.Stage, ScreenChangeType.FadeChanger, OnConfirm);

    void OnConfirm()
    {
        BattleManager.ClaimResetAll();
        TileManager.ClaimResetAll();
    }
}
