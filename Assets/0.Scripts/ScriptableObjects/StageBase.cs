using UnityEngine;

[System.Serializable]
public enum StageType
{ 
	Unknown, Event, Battle, Shop, MiniBoss, Boss
}


[CreateAssetMenu(fileName = "StageBase", menuName = "Stages/StageBase")]
public class StageBase : ScriptableObject, ISavable<StageSaveData>
{
	public StageType stageType;

	public string stageName;
	[Multiline]
	public string stageDetail;

	public int engageMin = 1;
	public int engageMax = 4;

	public string boardID;

	public ControllerSaveData playerData;

	public ControllerSaveData[] controllerDatas;
	public string[] objectiveList;

	public CharacterSaveData[] characterList;
	public ObjectPlacementSaveData[] objectPlacementList;


	public void LoadData(in StageSaveData data)
	{

	}

	public StageSaveData MakeSaveData() => new ()
	{
		
	};

    public BoardBase GetBoard() => string.IsNullOrEmpty(boardID) ? null : DataManager.LoadDataFile<BoardBase>(boardID);

	public string GetStageName() => stageName;
	public string GetStageDetail() => stageDetail;

	public string GetStageEngageText()
	{
		if(engageMin > 0)
		{
			if (engageMax > 0)	return $"{engageMin} ~ {engageMax}";
            else				return $"{engageMin}��";
        }
        else
        {
			if (engageMax > 0)	return $"{engageMax}��";
			else				return "Free Engage";
        }
	}
}
