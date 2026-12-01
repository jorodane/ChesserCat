using System;
using UnityEngine;

public class UI_BattleScreen : UI_ScreenBase
{
	[SerializeField] UI_PlayerCharacterInfo playerCharacterInfo;
    [SerializeField] UI_TurnShower turnShower;
    [SerializeField] UI_IngameAreaVisalizer ingameCover;
	[SerializeField] Animator resultAnim;

    public override void Registration(UIManager manager)
    {
        base.Registration(manager);
        turnShower.Registration(UIManager.instance);
        UIManager.ClaimSetUI(ingameCover, UIType.IngameCover);
    }

    public override void Unregistration(UIManager manager)
    {
        base.Unregistration(manager);
        turnShower.Unregistration(UIManager.instance);
    }

    void OnEnable()
	{
		InputManager.OnCancel -= CancelMenu;
		InputManager.OnCancel += CancelMenu;
		BattleManager.OnLocalPlayerControllerChanged -= OnLocalPlayerChanged;
		BattleManager.OnLocalPlayerControllerChanged += OnLocalPlayerChanged;
		BattleManager.OnBattleStart -= OnBattleStart;
		BattleManager.OnBattleStart += OnBattleStart;
		BattleManager.OnBattleEnd -= OnBattleEnd;
		BattleManager.OnBattleEnd += OnBattleEnd;
    }

    void OnDisable()
	{
		InputManager.OnCancel -= CancelMenu;
		BattleManager.OnLocalPlayerControllerChanged -= OnLocalPlayerChanged;
		BattleManager.OnBattleStart -= OnBattleStart;
		BattleManager.OnBattleEnd -= OnBattleEnd;
	}

	public void CloseStageResult()
    {
        if (resultAnim) resultAnim.gameObject.SetActive(false);
        UIManager.ClaimOpenScreen(ScreenType.Stage, ScreenChangeType.FadeChanger, CloseBattle);
    }

	void CloseBattle()
	{
		BattleManager.ClaimResetAll();
		TileManager.ClaimResetAll();
	}

    void OnBattleEnd(in BattleSaveData? data, bool isPlayerWin)
	{
		if (resultAnim)
		{
			resultAnim.gameObject.SetActive(true);
		}
	}

	void OnBattleStart(in BattleSaveData? data)
	{
		if(resultAnim)
		{
			resultAnim.gameObject.SetActive(false);
		}

	}

	private void OnLocalPlayerChanged(PlayerController newController)
	{
		if (!playerCharacterInfo) return;
		if(newController)
		{
			playerCharacterInfo.Connect(newController);
		}
		else
		{
			playerCharacterInfo.Disconnect(playerCharacterInfo.ConnectedController);
		}
	}



	void CancelMenu(bool value)
	{
		if (TileManager.IsWaitInput()) return;

		if (BattleManager.ClaimAnalysisModeEnd())
		{
			BattleManager.ClaimShowFinalTurn();
			return;
		}
		if (CloseInnerUI()) return;

		UIManager.ClaimOpenUI(UIType.Menu);
	}
}
