using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public delegate void TurnAddEvent(int newIndex, in TurnBaseInfo newTurnInfo);
public delegate void TurnResetEvent();
public delegate void TurnSimulateEvent(in TurnBaseInfo simulatedTurnInfo);
public delegate void TurnIndexChangeEvent(int newIndex);
public delegate void ModeChangeEvent(bool value);
public delegate void ObjectiveChangeEvent(ObjectiveBase newObjective);
public delegate void LocalPlayerControllerChangeEvent(PlayerController newController);
public delegate void TurnRequestEvent(ControllerBase newController);
public delegate void BattleStartEvent(in BattleSaveData? data);
public delegate void BattleEndEvent(in BattleSaveData? data, bool isPlayerWin);
public delegate void PlayerCreatedEvent(ControllerBase newController);
public delegate void PlayerDestroyedEvent(ControllerBase newController);

public enum TurnResult { Failed, TurnOnFinalTurn, TurnOnAnalysisMode }

public class BattleManager : ManagerBase, ISavable<BattleSaveData>
{
    public static BattleManager instance => GameManager.Battle;

    public static TurnAddEvent OnTurnAdded;
    public static TurnResetEvent OnTurnReset;
    public static TurnSimulateEvent OnTurnSimulated;
	public static TurnRequestEvent OnTurnRequested;
    public static TurnSimulateEvent OnTurnPlayed;
    public static TurnIndexChangeEvent OnTurnIndexChanged;
    public static ModeChangeEvent OnAnalysisModeChanged;
    public static ModeChangeEvent OnAnimationModeChanged;
	public static BattleStartEvent OnBattleStart;
	public static BattleEndEvent OnBattleEnd;
	public static ObjectiveChangeEvent OnObjectiveChanged;
	public static LocalPlayerControllerChangeEvent OnLocalPlayerControllerChanged;

	PlayerController localPlayerController = null;
    static List<ControllerBase> players = new();
    static List<CharacterBase> characters = new();
    TurnBaseInfo simulatedTurn = null;
    StageBase currentStage = null;
    StageSaveData? loadedStage = null;
	BattleSaveData? loadedData = null;

	IEnumerator currentObjectiveCoroutine;
    ObjectiveBase[] currentObjectiveList;
    public ObjectiveBase CurrentObjective
    {
        get
        {
			if (currentObjectiveList is null) return null;
            if (currentObjectiveList.TryGetValue(currentObjectiveIndex, out ObjectiveBase result)) return result;
            return null;
        }
    }
    int currentObjectiveIndex = -1;

    int currentTurnIndex = -1;
    int currentBranchIndex = -1;
    int turnPassed = 0;
    int TurnFinalIndex => turns.Count - 1;
    int BranchLastIndex => branches.Count - 1;
	TurnBaseInfo FinalTurn
	{
		get
		{
			if(turns is null || turns.Count == 0) return null;
			return turns[TurnFinalIndex];
		}
	}
	readonly List<TurnBaseInfo> turns = new();
    readonly List<TurnBaseInfo> branches = new();
    readonly List<List<Vector3IntDirection>> guides = new() { new() };
    readonly List<List<Vector3IntDirection>> branchGuides = new() { new() };

    IEnumerator _currentPlay = null;
    IEnumerator CurrentPlay
    {
        get => _currentPlay;
        set
        {
            if (_currentPlay == value) return;
            _currentPlay = value;
            OnAnimationModeChanged?.Invoke(IsAnimationMode);
            if(_currentPlay is null) TurnEndCheck();
        }
    }

    public bool IsFirstTurn => currentTurnIndex < 0;
    public bool IsFirstBranch => currentBranchIndex < 0;
    public bool IsFinalTurn => currentTurnIndex >= TurnFinalIndex;
    public bool IsFinalBranch => currentBranchIndex >= BranchLastIndex;
	public bool IsBranchMode => branches.Count > 0;
	public bool IsAnalysisMode => !IsFinalTurn;
    public bool IsSimulationMode => simulatedTurn is not null;
    public bool IsAnimationMode => CurrentPlay is not null;

	public static readonly string PlayerControllerPrefab = "PlayerController";
	//public static readonly string PlayerControllerPrefab = "ChessAI"; //자동사냥
	public static readonly string AIControllerPrefab = "ChessAI";


	public BattleSaveData MakeSaveData()
    {
        int originTurnIndex = currentTurnIndex;
        ShowFirstTurn(false);
		BattleSaveData result = new()
		{
			saveDataList = this.MakeCustomSaveData(),
			playerSave = GetPlayerFromID(0).MakeSaveData(),
			turnList = turns.MakeTurnSaveDataArray(),
			guideList = guides.MakeGuideSaveDataArray(),
			characterList = characters.MakeCharacterSaveDataArray(),
            stage = loadedStage ?? new()
			{
                saveDataList = GameManager.Tile.MakeCustomSaveData(),
                boardData = GameManager.Tile?.MakeSaveData() ?? new BoardSaveData(),
            }
			//stageID = currentStage ? currentStage.name : null,
		};
        ShowWantTurn(originTurnIndex);
        return result;
    }

    public void LoadData(in BattleSaveData data)
    {
		ResetAll();
		loadedData = data;
		localPlayerController = CreatePlayerOnBattle<PlayerController>(PlayerControllerPrefab, data.playerSave);
		OnLocalPlayerControllerChanged?.Invoke(localPlayerController);
		characters = SpawnAllCharactersFromData(data.characterList).ToList();
		loadedStage = data.stage;
		//currentStage = DataManager.LoadDataFile<StageBase>(data.stageID);

		foreach (TurnBaseInfo currentTurn in data.turnList.MakeTurnFromData()) LoadFinalTurn(currentTurn);
		foreach (GuideSaveData currentGuide in data.guideList) guides[currentGuide.index] = currentGuide.guides.ToList();
        ShowFinalTurn(false);

		BattleStart();
		TurnRequest(GetValidTurnPlayer());
	}

	public void LoadStage(StageBase stage)
	{
		ResetAll();
		if (!stage) return;
		loadedData = new()
		{
			stage = stage.MakeSaveData(),
			playerSave = stage.playerData,
			characterList = stage.characterList,
		};
		currentStage = stage;
		localPlayerController = CreatePlayerOnBattle<PlayerController>(PlayerControllerPrefab, stage.playerData);
		OnLocalPlayerControllerChanged?.Invoke(localPlayerController);
		characters = SpawnAllCharactersFromData(stage.characterList).ToList();

		BattleStart();
		TurnRequest(GetValidTurnPlayer());
	}

	public void ResetAll()
    {
		if (CurrentObjective)
		{
			CurrentObjective.Dettach();
			ObjectChangeNotify(null);
		}
		loadedData = null;
		loadedStage = null;
		currentStage = null;
		currentObjectiveList = null;
        CompletePlayTurn();
        localPlayerController = null;
        OnLocalPlayerControllerChanged?.Invoke(null);
		RemoveAllCharacterOnBattle();
        RemoveAllPlayerOnBattle();
        ClaimTurnSimulationReset();
        ClearEveryTurn();
        OnAnalysisModeChanged?.Invoke(false);
		currentTurnIndex = -1;
		currentBranchIndex = -1;
		turnPassed = 0;
	}
	public static void ClaimResetAll() => GameManager.Battle?.ResetAll();

    protected override IEnumerator OnConnected(GameManager newManager)
	{
        players ??= new List<ControllerBase>();
		InputManager.OnTileEditMode -= ToggleTileEdit;
		InputManager.OnTileEditMode += ToggleTileEdit;
        yield return null;
	}

	protected override void OnDisconnected()
    {
		BattleInputUnregistration();
		InputManager.OnTileEditMode -= ToggleTileEdit;
	}

	protected void BattleInputRegistration()
	{
		InputManager.OnGoNextTurn -= ShowNextTurn;
		InputManager.OnGoNextTurn += ShowNextTurn;
		InputManager.OnGoPrevTurn -= ShowPrevTurn;
		InputManager.OnGoPrevTurn += ShowPrevTurn;
		InputManager.OnGoFirstTurn -= ShowFirstTurn;
		InputManager.OnGoFirstTurn += ShowFirstTurn;
		InputManager.OnGoFinalTurn -= ShowFinalTurn;
		InputManager.OnGoFinalTurn += ShowFinalTurn;
	}

	protected void BattleInputUnregistration()
	{
		InputManager.OnGoNextTurn -= ShowNextTurn;
		InputManager.OnGoPrevTurn -= ShowPrevTurn;
		InputManager.OnGoFirstTurn -= ShowFirstTurn;
		InputManager.OnGoFinalTurn -= ShowFinalTurn;
	}

	void InitiateBattleBeforeStart(bool needEndLastChat = true)
	{
		if (needEndLastChat) ChatEvents.ClaimMainChatEnd(true);
		if (currentObjectiveCoroutine is not null)
		{
			StopCoroutine(currentObjectiveCoroutine);
			currentObjectiveCoroutine = null;
		}
	}

	void OnStageLoaded(StageBase newStage)
	{
		if (newStage && newStage.objectiveList is not null)
		{
			currentObjectiveList = new ObjectiveBase[newStage.objectiveList.Length];
			for (int i = 0; i < currentObjectiveList.Length; i++)
			{
				currentObjectiveList[i] = DataManager.LoadDataFile<ObjectiveBase>(newStage.objectiveList[i]);
			}
			currentObjectiveIndex = 0;
			ObjectiveBase loadedObjective = CurrentObjective;
			if (loadedObjective) StartObjective(loadedObjective);
		}
		else
		{
			currentObjectiveList = null;
			currentObjectiveIndex = -1;
			ObjectChangeNotify(null);
		}
	}

	void OnStageDataLoaded(StageSaveData newData)
	{
		if (newData.objectiveList is not null)
		{
			currentObjectiveList = new ObjectiveBase[newData.objectiveList.Length];
			for (int i = 0; i < currentObjectiveList.Length; i++)
			{
				currentObjectiveList[i] = DataManager.LoadDataFile<ObjectiveBase>(newData.objectiveList[i]);
			}
			currentObjectiveIndex = 0;
			ObjectiveBase loadedObjective = CurrentObjective;
			if (loadedObjective) StartObjective(loadedObjective);
		}
		else
		{
			currentObjectiveList = null;
			currentObjectiveIndex = -1;
			ObjectChangeNotify(null);
		}
	}

	void StartBattleFromStage(StageBase stage, bool needEndLastChat = true)
	{
		InitiateBattleBeforeStart(needEndLastChat);
		LoadStage(stage);
		OnStageLoaded(currentStage);
	}

	void StartBattleFromData(in BattleSaveData data, bool needEndLastChat = true)
	{
		InitiateBattleBeforeStart(needEndLastChat);
		LoadData(data);
		OnStageDataLoaded(data.stage);
	}

	void StartObjective(ObjectiveBase target)
	{
		if (!target) return;
		ObjectChangeNotify(target);
		currentObjectiveCoroutine = target.Start();
		StartCoroutine(currentObjectiveCoroutine);
	}

	void ObjectChangeNotify(ObjectiveBase newObjective)
	{
		OnObjectiveChanged?.Invoke(newObjective);
	}

	void SkipObjectiveVisualize()
	{
		ObjectiveBase target = CurrentObjective;
		if (!target) return;
		if (currentObjectiveCoroutine is null) return;
		StopCoroutine(currentObjectiveCoroutine);
		target.Skip();
	}
	public static void ClaimSkipObjectiveVisualize() => GameManager.Battle?.SkipObjectiveVisualize();

	bool ClearObjective(ObjectiveBase target, TurnBaseInfo lastTurn)
	{
		if (!target) return false;
		if(target.CheckClearCondition(lastTurn, out GameObject clearClaimer))
		{
			StartCoroutine(OnClearObjective(target.Clear(lastTurn, clearClaimer)));
			return true;
		}
		return false;
	}

	bool FailObjective(ObjectiveBase target, TurnBaseInfo lastTurn)
	{
		if (!target) return false;
		if (target.CheckFailCondition(lastTurn, localPlayerController, out GameObject failClaimer))
		{
			StartCoroutine(OnFailObjective(target.Fail(lastTurn, failClaimer)));
			return true;
		}
		return false;
		
	}

	IEnumerator OnClearObjective(IEnumerator clearCoroutine)
	{
		currentObjectiveCoroutine = clearCoroutine;
		yield return currentObjectiveCoroutine;
		if (SetNextObjective()) yield break;
		BattleEnd(true);
	}

	IEnumerator OnFailObjective(IEnumerator clearCoroutine)
	{
		currentObjectiveCoroutine = clearCoroutine;
		yield return currentObjectiveCoroutine;
		BattleEnd(false);
	}

	bool SetNextObjective()
	{
		if (currentObjectiveList is not null)
		{
			++currentObjectiveIndex;
			ObjectiveBase loadedObjective = CurrentObjective;
			if (loadedObjective)
			{
				StartObjective(loadedObjective);
				return true;
			}
			else return false;
		}
		else
		{
			currentObjectiveList = null;
			currentObjectiveIndex = -1;
			ObjectChangeNotify(null);
			return false;
		}
	}

	public static void ClaimStartBattleFromData(in BattleSaveData data) => instance?.StartBattleFromData(data);
	public static void ClaimStartBattleFromStage(StageBase stage) => instance?.StartBattleFromStage(stage);

	public static void ClaimStartBattleFromSaveDataName(string saveName)
	{
		if (string.IsNullOrEmpty(saveName)) return;
		SaveManager.ClaimLoadFromDirectory(saveName);
	}

	void ToggleTileEdit(bool value)
	{
		UIManager.ClaimToggleUI(UIType.TileEditor, true);
	}

	public static int GetTurnPassed() => instance ? instance.turnPassed : 0;

	public static GameObject GetObjectFromName(string targetName) => GetCharacterFromName(targetName)?.gameObject;

	public static CharacterBase GetCharacterFromID(int id)
	{
		characters.TryGetValue(id, out CharacterBase result);
		return result;
	}

	public static CharacterBase GetCharacterFromName(string targetName)
	{
		if (characters is null) return null;
		return characters.Find((current) => current.Preset.name == targetName);
	}

	public static CharacterBase[] GetCharacters() => characters?.ToArray();

	public static CharacterBase AddCharacterOnBattle(CharacterBase newCharacter)
	{
		if (newCharacter && !characters.Contains(newCharacter))
		{
			int id = characters.Count;
			newCharacter.SetID(id);
			characters.Add(newCharacter);
		}
		return newCharacter;
	}

	public IEnumerable<CharacterBase> SpawnAllCharactersFromData(IEnumerable<CharacterSaveData> datas)
	{
		foreach (CharacterBase currentCharacter in datas.MakeCharacterFromData())
		{
			yield return AddCharacterOnBattle(currentCharacter);
		}
	}

	public ControllerBase GetCurrentTurnPlayer()
	{
		if (players is null || players.Count == 0) return null;
		return players[turnPassed % players.Count];
	}

	public ControllerBase GetValidTurnPlayer()
	{
		ControllerBase result = GetCurrentTurnPlayer();
		if(result) return result;
		result = TurnPassToNextValidPlayer();
		return result;
	}

	public static int GetPlayerID(ControllerBase wantPlayer) => players.FindIndex((target) => target == wantPlayer);

	public static ControllerBase GetPlayerFromID(int id)
	{
		if (id < 0) return null;
		if (!players.TryGetValue(id, out ControllerBase result))
		{
			result = CreatePlayerOnBattle<ControllerBase>(AIControllerPrefab, id);
		}
		return result;
	}

	public static T CreatePlayerOnBattle<T>(string prefabName, in ControllerSaveData saveData) where T : ControllerBase
	{

		GameObject instance = ObjectManager.CreateObject(prefabName);
		T result = instance.GetComponent<T>();
		if (result)
		{
			result.LoadData(saveData);
			AddPlayerOnBattle(result, saveData.id);
		}
		else
		{
			ObjectManager.DestroyObject(instance);
		}
		return result;
	}

	public static T CreatePlayerOnBattle<T>(string prefabName, int? id = null) where T : ControllerBase
	{

		GameObject instance = ObjectManager.CreateObject(prefabName);
		T result = instance.GetComponent<T>();
		if (result)
		{
			AddPlayerOnBattle(result, id);
		}
		else
		{
			ObjectManager.DestroyObject(instance);
		}
		return result;
	}

	public static void AddPlayerOnBattle(ControllerBase newPlayer, int? wantID)
    {
        if (newPlayer && !players.Contains(newPlayer))
        {
			int id = Mathf.Max(0, wantID ?? players.Count);
			newPlayer.SetID(id);
			players.Insert(id, newPlayer);
        }
    }

	public static PlayerController GetLocalPlayerOnBattle() => GameManager.Battle.localPlayerController;

	public static void RemoveAllPlayerOnBattle()
    {
        if (players is null) return;
        foreach(ControllerBase currentPlayer in players.ToArray()) RemovePlayerOnBattle(currentPlayer);
		players.Clear();
    }

	public static void RemoveAllCharacterOnBattle()
	{
		if (characters is null) return;
		foreach (CharacterBase currentCharacter in characters.ToArray()) RemoveCharacterOnBattle(currentCharacter);
		characters.Clear();
	}

	public static void RemovePlayerOnBattle(ControllerBase wantPlayer)
    {
        if(!wantPlayer) return;
		ObjectManager.DestroyObject(wantPlayer.gameObject);
        players.Remove(wantPlayer);
	}

	public static void RemoveCharacterOnBattle(CharacterBase wantCharacter)
	{
        if(!wantCharacter) return;
		wantCharacter.SetID(-1);
		characters.Remove(wantCharacter);
		ObjectManager.DestroyObject(wantCharacter.gameObject);
	}

	public void ClearEveryTurn()
    {
        turns.Clear();
        branches.Clear();
        guides.Clear();
        guides.Add(new());
        branchGuides.Clear();
        branchGuides.Add(new());
        currentTurnIndex = -1;
        currentBranchIndex = -1;
        OnTurnReset?.Invoke();
    }

    public void ShowPrevTurn(bool activeByKey) => ShowPrevTurn();
    public bool ShowPrevTurn()
    {
		if(ChatEvents.isMainChatMode) return false;
        CompletePlayTurn();
        if (IsBranchMode)
        {
            ShowPrevBranch();
            return true;
        }
        if (currentTurnIndex < 0) return false;
        else
        {
            turns[currentTurnIndex].TurnHighlightClear();
            turns[currentTurnIndex].GoPrev(true);
        }
        int originTurn = currentTurnIndex;
        currentTurnIndex = Mathf.Max(currentTurnIndex - 1, -1);
        TurnIndexChanged(originTurn);
        return true;
    }
    void ShowPrevBranch()
    {
		if(ChatEvents.isMainChatMode) return;
        if (currentBranchIndex < 0) return;
		else
        {
            branches[currentBranchIndex].TurnHighlightClear();
            branches[currentBranchIndex].GoPrev(true);
        }
        int originTurn = currentBranchIndex;
        currentBranchIndex = Mathf.Max(currentBranchIndex - 1, -1);
        if (currentBranchIndex < 0) AnalysisModeEnd();
        else BranchIndexChanged(originTurn);
    }

    public void ShowNextTurn(bool activeByKey) => ShowNextTurn();
    public bool ShowNextTurn()
    {
		if(ChatEvents.isMainChatMode) return false;
        CompletePlayTurn();
		if (IsBranchMode)
        {
            ShowNextBranch();
            return true;
        }
        if (currentTurnIndex >= turns.Count - 1) return false;
        if (currentTurnIndex >= 0)turns[currentTurnIndex].TurnHighlightClear();
        int originTurn = currentTurnIndex;
        currentTurnIndex = Mathf.Min(currentTurnIndex + 1, turns.Count - 1);
        if (currentTurnIndex < turns.Count)
        {
            turns[currentTurnIndex].GoNext(true);
            TurnIndexChanged(originTurn);
        }
		return true;
    }

    public void ShowWantTurn(int index)
    {
		if(ChatEvents.isMainChatMode) return;
        CompletePlayTurn();
		if (IsAnalysisMode) AnalysisModeEnd();
        if (currentTurnIndex >= 0)turns[currentTurnIndex].TurnHighlightClear();
        int originTurn = currentTurnIndex;
        int finalTurn = turns.Count - 1;
        while(index != currentTurnIndex)
        {
            if (index < currentTurnIndex)
            {
                if (currentTurnIndex < 0) break;
                turns[currentTurnIndex].GoPrev(true);
                --currentTurnIndex;
            }
            else if (index > currentTurnIndex)
            {
                if (currentTurnIndex > finalTurn) break;
                ++currentTurnIndex;
                turns[currentTurnIndex].GoNext(true);
            }
        }

        TurnIndexChanged(originTurn);
    }

    public static bool ClaimShowWantTurn(int index)
    {
		if(ChatEvents.isMainChatMode) return false;
        if (!instance) return false;
		instance.ShowWantTurn(index);
        return true;
    }

    void ShowNextBranch()
    {
		if(ChatEvents.isMainChatMode) return;
        if (currentBranchIndex >= branches.Count - 1) return;
		if (currentBranchIndex >= 0) branches[currentBranchIndex].TurnHighlightClear();
        int originTurn = currentBranchIndex;
        currentBranchIndex = Mathf.Min(currentBranchIndex + 1, branches.Count - 1);
        if (currentBranchIndex < branches.Count)
        {
            branches[currentBranchIndex].GoNext(true);
            BranchIndexChanged(originTurn);
        }
    }

    public void ShowFirstTurn(bool value)
    {
		if(ChatEvents.isMainChatMode) return;
        if(IsAnalysisMode) AnalysisModeEnd();
		ShowWantTurn(-1);
    }

    public void ShowFinalTurn(bool value)
    {
		if(ChatEvents.isMainChatMode) return;
        if (IsAnalysisMode) AnalysisModeEnd();
		ShowWantTurn(TurnFinalIndex);
    }

    public static bool ClaimShowFinalTurn()
    {
		if(ChatEvents.isMainChatMode) return false;
        if (!instance) return false;
		instance.ShowFinalTurn(false);
        return true;
    }

	public void TurnEnd(ControllerBase from)
	{
		if (!from || from != GetCurrentTurnPlayer()) return;
		TurnEnd();
	}

	public void TurnEnd()
	{
		turnPassed++;
		if (ClearObjective(CurrentObjective, FinalTurn))
		{
			SetNextObjective();
		}
		else if (FailObjective(CurrentObjective, FinalTurn)) return;
		else
		{
			ControllerBase currentPlayer = GetCurrentTurnPlayer();
			if (!currentPlayer)
			{
				currentPlayer = GetValidTurnPlayer();
				if (!currentPlayer) return;
			}
			TurnRequest(currentPlayer);
		}
	}

	void TurnEndCheck()
	{
		if (IsFinalTurn)
		{
			TurnEnd();
		}
	}

	void BattleStart()
	{
		BattleInputRegistration();
		OnBattleStart?.Invoke(loadedData);
		foreach(ControllerBase currentController in players)
		{
			if (!currentController) continue;
			currentController.OnBattleStart();
		}
	}

	void BattleEnd(bool isWin)
	{
		foreach (ControllerBase currentController in players)
		{
			if (!currentController) continue;
			currentController.OnBattleEnd();
		}
		BattleInputUnregistration();
		OnBattleEnd?.Invoke(loadedData, isWin);
	}

	void BattleEndCheck()
	{
		BattleEnd(GetCurrentTurnPlayer() != localPlayerController);
	}


	public static void ClaimTurnEnd(ControllerBase from)
	{
		if (!instance) return;
		instance.TurnEnd(from);
	}

	public bool TurnRequest(ControllerBase to)
	{
		if (!to) return false;
		OnTurnRequested?.Invoke(to);
		return to.TurnRequested();
	}

	public ControllerBase TurnPassToNextValidPlayer()
	{
		ControllerBase result = null;
		for (int i = 0; i < players.Count; ++i)
		{
			result = GetCurrentTurnPlayer();
			if (result) break;
			++turnPassed;
		}
		return result;
	}

	public void PlayAnimationCoroutine(IEnumerator coroutine)
	{
		if (coroutine is null) return;
		CompletePlayTurn();
		CurrentPlay = coroutine;
		StartCoroutine(CurrentPlay);
	}

	IEnumerator MakePlayNextTurn()
    {
		IEnumerator originPlay = CurrentPlay;
		if (IsFinalTurn) yield break;
		yield return MakePlaySingleTurn();
		if(originPlay == CurrentPlay) CurrentPlay = null;
	}

	IEnumerator MakePlayWholeTurn()
	{
		IEnumerator originPlay = CurrentPlay;
		if (currentTurnIndex >= turns.Count - 1) yield break;
		while (!IsFinalTurn) yield return MakePlaySingleTurn();
		if(originPlay == CurrentPlay) CurrentPlay = null;
	}

	IEnumerator MakePlayLoop()
	{
		if (currentTurnIndex >= turns.Count - 1) yield break;
		while (CurrentPlay is not null)
		{
			yield return MakePlaySingleTurn();
			if (IsFinalTurn) ShowFirstTurn(false);
		}
	}

	IEnumerator MakePlaySingleTurn()
	{
		int originTurn = currentTurnIndex;
		currentTurnIndex = Mathf.Min(currentTurnIndex + 1, turns.Count - 1);
		TurnBaseInfo currentTurn = turns[currentTurnIndex];
		TurnIndexChanged(originTurn);
		if (currentTurn is not null)
		{
			IEnumerator innerPlay = currentTurn.Play();
			OnTurnPlayed?.Invoke(currentTurn);
			yield return innerPlay;
		}
		OnTurnPlayed?.Invoke(null);
	}

	IEnumerator MakePlayNextBranch()
    {
        if (currentBranchIndex >= branches.Count - 1) yield break;
		IEnumerator originPlay = CurrentPlay;
        int originTurn = currentBranchIndex;
		currentBranchIndex = Mathf.Min(currentBranchIndex + 1, branches.Count - 1);
        if (currentBranchIndex >= 0)
        {
            TurnBaseInfo currentBranch = branches[currentBranchIndex];
            BranchIndexChanged(originTurn);
            if(currentBranch is not null)
			{
				IEnumerator innerPlay = currentBranch.Play();
                OnTurnPlayed?.Invoke(currentBranch);
				yield return innerPlay;
            }
            OnTurnPlayed?.Invoke(null);
        }
		if(originPlay == CurrentPlay) CurrentPlay = null;
	}

	public void TurnIndexChanged(int originTurn)
    {
        if (originTurn >= 0 && originTurn < turns.Count) turns[originTurn].TurnHighlightClear();
        if (currentTurnIndex >= 0 && currentTurnIndex < turns.Count)
        {
            turns[currentTurnIndex].TurnHighlight();
        }

        int guideTurn = originTurn + 1;
        if (guideTurn >= 0 && guideTurn < guides.Count)
        {
            guides[guideTurn] = TileManager.ClaimGetGuideLineDirections();
            TileManager.ClaimSetGuideLineDirections(guides[currentTurnIndex + 1]);
        }
        else
        {
            TileManager.ClaimResetGuideLine();
        }
		OnAnalysisModeChanged?.Invoke(!IsFinalTurn);
		OnTurnIndexChanged?.Invoke(currentTurnIndex);
        InputManager.ResetCharacterInput();
    }

    public void TurnIndexRefresh()
    {
        if (currentTurnIndex >= 0 && currentTurnIndex < turns.Count)
        {
            turns[currentTurnIndex].TurnHighlight();
        }
        int guideTurn = currentTurnIndex + 1;
        if (guideTurn >= 0 && guideTurn < guides.Count)
        {
            TileManager.ClaimSetGuideLineDirections(guides[guideTurn]);
        }
        else
        {
            TileManager.ClaimResetGuideLine();
        }
        InputManager.ResetCharacterInput();
    }

    public void BranchIndexChanged(int originTurn)
    {
        if (originTurn >= 0)
        {
            if (originTurn < branches.Count) branches[originTurn].TurnHighlightClear();
        }
        else
        {
            guides[currentTurnIndex + 1] = TileManager.ClaimGetGuideLineDirections();
            if (currentTurnIndex >= 0) turns[currentTurnIndex].TurnHighlightClear();
        }

        if (currentBranchIndex >= 0 && currentBranchIndex < branches.Count)
        {
            branches[currentBranchIndex].TurnHighlight();
        }

        int guideTurn = originTurn + 1;
        if (guideTurn >= 0 && guideTurn < branchGuides.Count)
        {
            branchGuides[guideTurn] = TileManager.ClaimGetGuideLineDirections();
            TileManager.ClaimSetGuideLineDirections(branchGuides[currentBranchIndex + 1]);
            InputManager.ResetCharacterInput();
        }
        else
        {
            TurnIndexRefresh();
        }
    }

    public void CompletePlayTurn()
    {
        if (CurrentPlay != null)
        {
            StopCoroutine(CurrentPlay);
            TurnBaseInfo targetTurn = null;
            if (IsBranchMode) targetTurn = branches[currentBranchIndex];
            else if (!IsFirstTurn) targetTurn = turns[currentTurnIndex];
            if (targetTurn is null) return;
            targetTurn.GoNext(true);
            OnTurnPlayed?.Invoke(null);
            CurrentPlay = null;
		}
	}

    public static void ClaimCompletePlayTurn() => instance?.CompletePlayTurn();

    TurnResult AddTurn(in TurnBaseInfo newTurnInfo)
    {
        if (IsFinalTurn)
        {
            AddFinalTurn(newTurnInfo);
            return TurnResult.TurnOnFinalTurn;
        }
        else
        {
            AddBranchTurn(newTurnInfo);
            return TurnResult.TurnOnAnalysisMode;
        }
    }

	void LoadFinalTurn(in TurnBaseInfo newTurnInfo)
	{
		turns.Add(newTurnInfo);
		guides.Add(null);
		OnTurnAdded?.Invoke(turnPassed, newTurnInfo);
	}

	void AddFinalTurn(in TurnBaseInfo newTurnInfo)
    {
		LoadFinalTurn(newTurnInfo);
        ClaimTurnSimulationReset();
		PlayAnimationCoroutine(MakePlayWholeTurn());
    }

	public static void ClaimAddFinalTurn(in TurnBaseInfo newTurnInfo)
	{
		if(instance) instance.AddFinalTurn(newTurnInfo);
	}

    void AddBranchTurn(in TurnBaseInfo newTurnInfo)
    {
        if(!IsFinalBranch) RemoveBranchUntilCurrentIndex();
        branches.Add(newTurnInfo);
        branchGuides.Add(null);
		ClaimTurnSimulationReset();
        OnAnalysisModeChanged?.Invoke(true);
		PlayAnimationCoroutine(MakePlayNextBranch());
    }

    public bool RemoveBranchTurn()
    {
        int branchCount = branches.Count;
        if (branchCount == 0) return false;
        int finalBranchIndex = branchCount - 1;
        if (finalBranchIndex == currentBranchIndex)
        {
            branches[currentBranchIndex].GoPrev(true);
            branches[currentBranchIndex].TurnHighlightClear();
           --currentBranchIndex;
            BranchIndexChanged(finalBranchIndex);
        }
        if (finalBranchIndex < branches.Count)
        {
            branches.RemoveAt(finalBranchIndex);
            if (finalBranchIndex >= 0) branchGuides.RemoveAt(finalBranchIndex + 1);
            else branchGuides[0].Clear();
        }
        
        if(currentBranchIndex < 0)
        {
            TurnIndexRefresh();
        }
        return true;
    }

    public void RemoveBranchUntilCurrentIndex()
    {
        int targetCount = currentBranchIndex + 1;
        while (branches.Count > targetCount && RemoveBranchTurn()) ;
    }

    public void AnalysisModeEnd() 
    { 
        while(RemoveBranchTurn());
    }
    public static bool ClaimAnalysisModeEnd()
    {
        if (!instance) return false;
        if(instance.IsAnalysisMode)
        {
            instance.AnalysisModeEnd();
            return true;
        }
        return false;
    }
    
    public void TurnSimulation(in TurnBaseInfo simulate)
    {
        if (simulate == simulatedTurn) return;
        simulatedTurn = simulate;
        OnTurnSimulated?.Invoke(simulatedTurn); 
    }
    public static void ClaimTurnSimulation(in TurnBaseInfo simulate) => instance?.TurnSimulation(simulate);
    public static void ClaimTurnSimulationReset() => instance?.TurnSimulation(null);

    public TurnResult TurnSimulationConfirm()
    {
        if (!IsSimulationMode) return TurnResult.Failed;
        return AddTurn(simulatedTurn);
    }
    public static TurnResult ClaimTurnSimulationConfirm() => instance?.TurnSimulationConfirm() ?? TurnResult.Failed;
}
