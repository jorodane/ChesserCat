using System;
using System.Collections.Generic;
using UnityEngine;

public delegate void PlayerSelectCharacterEvent(CharacterBase selectedCharacter);

public class PlayerController : ControllerBase, IFunctionable
{
    public static PlayerSelectCharacterEvent OnPlayerSelectCharacter;

    GuideLine dragGuide;

	int lastSelected = -1;

	Vector3Int clickedTilePosition;
	Vector3Int lastHoveredTilePosition;

    [SerializeField] Color legalMoveColor;
    [SerializeField] Color legalAttackColor;
    [SerializeField] Color illegalMoveColor;

    bool isDragSelect = false;

	public virtual void RegistrationFunctions()
	{
		if(!dragGuide)
		{
			GameObject guidelineInstance = ObjectManager.CreateObject("GuideLine");
			if (guidelineInstance)
			{
				dragGuide = guidelineInstance.GetComponent<GuideLine>();
				dragGuide.SetInvisible();
				dragGuide.SetColor(Color.cyan);
			}
		}
    }

    public virtual void UnregistrationFunctions()
	{
        UnregistrationInputs();
		if (dragGuide) ObjectManager.DestroyObject(dragGuide.gameObject);
	}

	void RegistrationInputs()
    {
        InputManager.OnMouseLeftButton -= SelectUnderCursor;
        InputManager.OnMouseLeftButton += SelectUnderCursor;
        InputManager.OnMouseRightButton -= GuideUnderCursor;
        InputManager.OnMouseRightButton += GuideUnderCursor;
		InputManager.OnMouseDeltaChanged -= CameraMoveWithWheel;
		InputManager.OnMouseDeltaChanged += CameraMoveWithWheel;
        InputManager.OnMouseMove -= CheckTileUnderCursor;
        InputManager.OnMouseMove += CheckTileUnderCursor;
        InputManager.OnCommandResetGuide -= GuideReset;
        InputManager.OnCommandResetGuide += GuideReset;
        InputManager.OnSelectByNumber -= SelectByNumber;
        InputManager.OnSelectByNumber += SelectByNumber;
        InputManager.OnSelectByCharacter -= SelectByCharacter;
        InputManager.OnSelectByCharacter += SelectByCharacter;
        InputManager.OnSelectNext -= SelectNext;
        InputManager.OnSelectNext += SelectNext;
        InputManager.OnSelectPrev -= SelectPrev;
        InputManager.OnSelectPrev += SelectPrev;
        InputManager.OnCommandMove -= CommandMoveInput;
        InputManager.OnCommandMove += CommandMoveInput;
        InputManager.OnCommandAttack -= CommandAttackInput;
        InputManager.OnCommandAttack += CommandAttackInput;
        InputManager.OnCommandCancel -= CommandCancel;
        InputManager.OnCommandCancel += CommandCancel;
		InputManager.OnCommandInfo -= CommandInfo;
		InputManager.OnCommandInfo += CommandInfo;
		InputManager.OnCancel -= CancelByEscape;
		InputManager.OnCancel += CancelByEscape;
    }

    void UnregistrationInputs()
    {
        InputManager.OnMouseLeftButton -= SelectUnderCursor;
        InputManager.OnMouseRightButton -= GuideUnderCursor;
		InputManager.OnMouseDeltaChanged -= CameraMoveWithWheel;
        InputManager.OnMouseMove -= CheckTileUnderCursor;
		InputManager.OnCommandResetGuide -= GuideReset;
        InputManager.OnSelectByNumber -= SelectByNumber;
        InputManager.OnSelectByCharacter -= SelectByCharacter;
        InputManager.OnSelectNext -= SelectNext;
		InputManager.OnSelectPrev -= SelectPrev;
        InputManager.OnCommandMove -= CommandMoveInput;
		InputManager.OnCommandAttack -= CommandAttackInput;
        InputManager.OnCommandInfo -= CommandInfo;
		InputManager.OnCommandCancel -= CommandCancel;
		InputManager.OnCancel -= CancelByEscape;
	}

	public override void ResetAll()
    {
        Unselect(SelectTarget);
        base.ResetAll();
    }

	public override void OnBattleStart()
	{
		base.OnBattleStart();
		RegistrationInputs();
	}

	public override void OnBattleEnd()
	{
		base.OnBattleEnd();
        UnregistrationInputs();
	}


	private void SelectPrev(bool value)
	{
		if(lastSelected < 0) SelectByNumber(0);
		else SelectByNumber((lastSelected - 1 + Characters.Count) % Characters.Count);
	}

	private void SelectNext(bool value)
	{
		if(lastSelected < 0) SelectByNumber(0);
		else SelectByNumber((lastSelected + 1) % Characters.Count);
	}

	public override bool TurnRequested()
	{
		return true;
	}

	void SelectByNumber(int value)
	{
		if (IsControlFailed()) return;
		if (!Characters.IsValidRange(value))
		{
			UnselectCurrentCharacter(true);
		}
		else
		{
            CharacterBase selectTarget = Characters[value];
            
            if (selectTarget && (SelectedCharacter == selectTarget) && selectTarget.Pawns.Count > 0)  selectTarget = selectTarget.Pawns[0];

            Select(selectTarget);
            if(SelectedCharacter) OpenCharacterClickInfo(SelectedCharacter);
        }
		lastSelected = value;
	}

    private void SelectByCharacter(CharacterBase value)
    {
		if (IsControlFailed()) return;
        Select(value);
		value = SelectedCharacter;
        if(value) OpenCharacterClickInfo(value);
		lastSelected = Characters?.FindIndex(0, target => target == value) ?? -1;
    }

	void CameraMoveWithWheel(Vector2 value)
	{
		if (!InputManager.IsCursorPress_Wheel) return;
		InputManager.ClaimCameraMove(-value);
	}

	void CheckTileUnderCursor(Vector2 screenPosition, Vector3 worldPosition)
    {
        Vector3Int tilePosition = TileManager.GetTileCellPosition(worldPosition);
        if (tilePosition != lastHoveredTilePosition)
        {
            SetTileCursor(lastHoveredTilePosition, tilePosition);
            lastHoveredTilePosition = tilePosition;
        }
    }

    void SetTileCursor(in Vector3Int lastTile, in Vector3Int currentTile)
    {
		if (IsControlFailed()) return;
        if (UIManager.ClaimCheckOpen(UIType.CharacterClickInfo)) return;

        if (SelectedCharacter)
        {
			Vector3Int targetTile = currentTile;

			bool isLegalAttack = TileManager.IsLegalAttack(SelectedCharacter, targetTile);
			bool isLegalMove = TileManager.IsLegalMove(SelectedCharacter, targetTile);

			Vector3Int startTile = SelectedCharacter.CurrentTilePosition;

            if (dragGuide)
            {
                dragGuide.Set(startTile, targetTile);
                Color dragColor = isLegalAttack ? legalAttackColor : isLegalMove ? legalMoveColor : illegalMoveColor;
                dragGuide.SetColor(dragColor);
            }

            if (isLegalAttack)
            {
                BattleManager.ClaimTurnSimulation(TurnActionBuilder.MakeTurnInfo_Attack(this, SelectedCharacter, startTile, targetTile));
            }
            else if (isLegalMove)
            {
                BattleManager.ClaimTurnSimulation(TurnActionBuilder.MakeTurnInfo_Move(this, SelectedCharacter, startTile, targetTile));
            }
            else
            {
                BattleManager.ClaimTurnSimulationReset();
            }
        }
        else if(dragGuide)
        {
            dragGuide.SetInvisible();
        }
    }

    void SelectUnderCursor(bool value, Vector2 screenPosition, Vector3 worldPosition)
	{
		if (IsControlFailed()) return;
        if (InputManager.IsCursorHoverOnUI) return;
        Vector3Int tilePosition = TileManager.GetTileCellPosition(worldPosition);
        if (value)
		{
			if (SelectedCharacter)
			{
				if (SelectedCharacter.CurrentTilePosition == tilePosition)
				{
					UIManager.ClaimCloseUI(UIType.CharacterClickInfo);
				}
				else if (!UIManager.ClaimCheckOpen(UIType.CharacterClickInfo) && CommandSimulationConfirm())
				{
					Unselect(SelectedCharacter);
				}
				else if (InputManager.CursorHoverable is not null)
				{
					Select(InputManager.CursorHoverable as ISelectable);
					SetDragGuideActivate(true);
				}
			}
			else
			{
				Select(InputManager.CursorHoverable as ISelectable);
				SetDragGuideActivate(true);
			}
		}
		else
		{
			if (SelectedCharacter && SelectedCharacter.CurrentTilePosition == tilePosition)
			{
				if (isDragSelect) OpenCharacterClickInfo(SelectedCharacter);
				else Unselect(SelectedCharacter);
			}
			else
			{
				if (!UIManager.ClaimCheckOpen(UIType.CharacterClickInfo)) CommandSimulationConfirm();
				Unselect(SelectedCharacter);
			}
			SetDragGuideActivate(false);
		}
    }

    void SetDragGuideActivate(bool value)
    {
        if (!dragGuide) return;
        isDragSelect = value;
        if (!isDragSelect)
        {
            dragGuide.SetInvisible();
            BattleManager.ClaimTurnSimulationReset();
        }
    }


    void GuideUnderCursor(bool value, Vector2 screenPosition, Vector3 worldPosition)
	{
        if (InputManager.IsCursorHoverOnUI) return;
		if (value)
        {
			clickedTilePosition = TileManager.GetTileCellPosition(worldPosition);
		}
		else 
		{
			TileManager.ClaimCreateGuideLine(clickedTilePosition, TileManager.GetTileCellPosition(worldPosition));
		}
	}

	void GuideReset(bool value)
	{
		TileManager.ClaimResetGuideLine();
	}

	public override bool IsControlFailed()
	{
		if (GameManager.IsPaused) return true;
		if (ChatEvents.isMainChatMode) return true;
		if (CameraManager.IsCameraLock) return true;
		return base.IsControlFailed();
	}

	public virtual void CommandInfo(bool value)
	{
		if (!UIManager.ClaimCheckOpen(UIType.CharacterClickInfo)) return;
		UIManager.ClaimCloseUI(UIType.CharacterClickInfo);
	}

	public virtual void CommandAttackInput(bool value)
	{
		if (IsControlFailed()) return;
		if (!UIManager.ClaimCheckOpen(UIType.CharacterClickInfo)) return;
        UIManager.ClaimCloseUI(UIType.CharacterClickInfo);
		TileManager.StartCharacterAttackInput(SelectedCharacter);
	}

	public virtual void CommandMoveInput(bool value)
	{
		if (IsControlFailed()) return;
		if (!UIManager.ClaimCheckOpen(UIType.CharacterClickInfo)) return;
        UIManager.ClaimCloseUI(UIType.CharacterClickInfo);
		TileManager.SetCharacterMoveInput(SelectedCharacter);
	}

    public virtual bool CommandSimulationConfirm()
    {
        bool result = BattleManager.ClaimTurnSimulationConfirm() != TurnResult.Failed;
		return result;
    }

    public virtual void CommandCancel(bool value)
	{
		if (isDragSelect) UnselectCurrentCharacter(value);
		if (IsControlFailed()) return;
		if (TileManager.IsWaitInput())
        {
			if (UIManager.ClaimCheckOpen(UIType.CharacterClickInfo)) UnselectCurrentCharacter(value);
			else ReselectCurrentCharacter(value);
		}
		else UnselectCurrentCharacter(value);
		SetDragGuideActivate(false);
		isDragSelect = false;
    }

	public virtual void CancelByEscape(bool value)
	{
		if (IsControlFailed()) return;
		if (isDragSelect) UnselectCurrentCharacter(value);
        if (TileManager.IsWaitInput())
		{
			if (UIManager.ClaimCheckOpen(UIType.CharacterClickInfo)) UnselectCurrentCharacter(value);
			else ReselectCurrentCharacter(value);
		}
		else UnselectCurrentCharacter(value);
	}


	protected override void OnSelect(ISelectable newTarget)
	{
		base.OnSelect(newTarget);
        TileManager.SetCharacterInput(SelectedCharacter);
        OnPlayerSelectCharacter?.Invoke(SelectedCharacter);
    }

	protected override void OnReselect(ISelectable newTarget)
	{
		base.OnReselect(newTarget);
        SetDragGuideActivate(false);
        TileManager.SetCharacterInput(SelectedCharacter);
        OpenCharacterClickInfo(SelectedCharacter);
        OnPlayerSelectCharacter?.Invoke(SelectedCharacter);
    }

    protected override void OnUnselect(ISelectable oldTarget)
	{
		base.OnUnselect(oldTarget);
		TileManager.EndInput();
        SetDragGuideActivate(false);
        UIManager.ClaimCloseUI(UIType.CharacterClickInfo);
        OnPlayerSelectCharacter?.Invoke(SelectedCharacter);
    }

    public virtual void OnCommandCanceled()
    {
        if (UIManager.ClaimCheckOpen(UIType.CharacterClickInfo))
        {
            UnselectCurrentCharacter(true);
		}
        else
        {
			if (IsControlFailed()) return;
            ReselectCurrentCharacter(true);
        }
	}

    public override void OpenCharacterClickInfo(CharacterBase target)
    {
		if (IsControlFailed()) return;
        base.OpenCharacterClickInfo(target);
        SetDragGuideActivate(false);
    }

	public GameObject SpawnPiece(string wantName, Vector3Int wantPosition, Vector3Int wantOpposite)
	{
		GameObject Result = ObjectManager.CreateObject(wantName);

		if (!Result) return Result;
        if (Result.TryGetComponent(out CharacterBase spawnedCharacter))
        {
            Possess(spawnedCharacter);
            TileManager.PlaceObjectOnTile(Result, wantPosition);
            spawnedCharacter.OppositeDirection = wantOpposite;
            spawnedCharacter.SpawnPawn(this);
        }
		return Result;
	}
}
