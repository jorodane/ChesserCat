using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum TileHighlightType
{
    None        = 0, 
    Odd         = 1 << 0,
    LastMove    = 1 << 1,

    _Visualizer_    = 1 << 2,

    Movable     = 1 << 3, 
    Attackable  = 1 << 4, 
}

public class TileBase : MonoBehaviour, ISelectable, IHoverable, ISavable<TileSaveData>
{
	[SerializeField] GameObject hoverIcon;
	[SerializeField] Transform objectSocket;
	[SerializeField] Transform tempSocket;
	[SerializeField] Animator anim;
	[SerializeField] SpriteRenderer renderBase;
	[SerializeField] SpriteRenderer renderDeco;
	[SerializeField] SpriteRenderer renderWall;
	[SerializeField] SpriteRenderer renderWallDeco;
	[SerializeField] SpriteRenderer movableIcon;
	[SerializeField] SpriteRenderer attackableIcon;
	[SerializeField] TextMeshPro tileText;

    TileHighlightType currentHighlight;
    static readonly TileHighlightType constantMask = TileHighlightType.Odd;

    TileInfo _originInfo;

    TileInfo _info;
	public TileInfo Info => _info;

	public static Vector3 defaultSocketPosition = new(0.0f, -0.1f, 0.0f);

	public static Color whiteColor = Color.white;
	public static Color OddColor = Color.lightGray;
	public static Color attackPossibilityColor = new (1.0f, 0.7137255f, 0.7137255f);
	public static Color attackableColor = new(0.9150943f, 0.2115077f, 0.2288803f);
	public static Color baseColor = Color.white;
	public static Color lastMoveColor = new(1, 0.7920545f, 0);

	public bool IsOddTile() => ((Info.location.x + Info.location.y) % 2) == 1;

	public GameObject GetHoveredObject() => Info.objectOnTile ? Info.objectOnTile : gameObject;

    public TileSaveData MakeSaveData() => new()
    {
        basement = _originInfo.basement ? _originInfo.basement.name : "",
        basementVariation = _originInfo.basementVariation,
        decoration = _originInfo.decoration ? _originInfo.decoration.name : "",
		decorationVariation = _originInfo.decorationVariation,
        wallBasement = _originInfo.wallBasement ? _originInfo.wallBasement.name : "",
        wallBasementVariation = _originInfo.wallBasementVariation,
        wallDecoration = _originInfo.wallDecoration ? _originInfo.wallDecoration.name : "",
        wallDecorationVariation = _originInfo.wallDecorationVariation,
        location = _originInfo.location,
		placedObject = _originInfo.nonCharacterOnTile ? _originInfo.nonCharacterOnTile.MakeSaveData() : default,
        saveDataList = this.MakeCustomSaveData(),
    };

    public void LoadData(in TileSaveData data)
    {
		TileInfo createdTileInfo = new(data);
		ObjectBase createdObject = ObjectBase.SpawnObjectWithData(data.placedObject);
		if(createdObject)
		{
			createdTileInfo.nonCharacterOnTile = createdObject;
			createdTileInfo.objectOnTile = createdObject.gameObject;
		}
		Set(createdTileInfo);
    }

    public void ConstructCustomSaveData(Dictionary<string, string> result) { }

    public void ResetAll()
    {
		if(_info.objectOnTile)
		{
			UnsetObject();
		}
		hoverIcon.SetActive(false);
        currentHighlight = TileHighlightType.None;

        foreach(Transform currentTransform in tempSocket)
        {
            ObjectManager.DestroyObject(currentTransform.gameObject);
        }
    }

	public void SetOriginLocation(in Vector3Int location)
	{
		Vector3Int originLocation = _originInfo.location;
		if (originLocation == location) return;
		_originInfo.location = _info.location = location;
		SetLocation(location);
		_info.placeableOnTile?.OriginShifted(location - originLocation);
	}

	public void SetLocation(in Vector3Int location)
	{
		transform.position = TileManager.GetTileWorldPosition(location);
	}

	public void Set(in TileInfo newInfo) => Set(newInfo, newInfo.location);
	public void Set(in TileInfo newInfo, in Vector3Int newLocation)
	{
		ResetAll();
		_info = newInfo;
		_info.location = newLocation;
		_originInfo = _info;
		SetLocation(Info.location);
		currentHighlight |= IsOddTile() ? TileHighlightType.Odd : TileHighlightType.None;
		tileText.SetText(TileManager.GetTileText(Info.location).ToUpper());
		hoverIcon.SetActive(false);
		SetVisual(newInfo);
		UpdateColor();
		SetObject(Info.objectOnTile);
	}

	public void SetVisual(in TileInfo from)
	{
		SetVisual
		(
			from.basement, from.basementVariation,
			from.decoration, from.decorationVariation,
			from.wallBasement, from.wallBasementVariation,
			from.wallDecoration, from.wallDecorationVariation
		);
	}

	void SetVisual(TileBasement basement, string basementVariation, TileDecoration decoration, string decorationVariation, WallBasement wallBasement, string wallBasementVariation, WallDecoration wallDecoration, string wallDecorationVariation)
	{
		_info.basement = basement;
		_info.basementVariation = basementVariation;
		_info.decorationVariation = decorationVariation;
		_info.decoration = decoration;
        _info.wallBasement = wallBasement;
		_info.wallBasementVariation = wallBasementVariation;
		_info.wallDecoration = wallDecoration;
		_info.wallDecorationVariation = wallDecorationVariation;

		Vector3 resultOffset = defaultSocketPosition;
		if(basement)
		{
			SetVisual(renderBase, basement.GetVisual(basementVariation));
			resultOffset += basement.offsetChange;
		}
		else SetVisual(renderBase, null);

		if(decoration)
		{
			SetVisual(renderDeco, decoration.GetVisual(decorationVariation));
			resultOffset += decoration.offsetChange;
		}
		else SetVisual(renderDeco, null);

		if (wallBasement)
		{
			SetVisual(renderWall, wallBasement.GetVisual(wallBasementVariation));
			resultOffset += wallBasement.offsetChange;
		}
		else SetVisual(renderWall, null);

		if(wallDecoration)
		{
			SetVisual(renderWallDeco, wallDecoration.GetVisual(wallDecorationVariation));
			resultOffset += wallBasement.offsetChange;
		}
		else SetVisual(renderWallDeco, null);

		objectSocket.localPosition = resultOffset;
	}

	void SetVisual(SpriteRenderer targetRender, Sprite newSprite)
	{
        if (targetRender)
        {
            targetRender.sprite = newSprite;
            targetRender.enabled = targetRender.sprite;
        }
    }

    public void SetVisualOrigin(in TileInfo from)
    {
        SetVisualOrigin
        (
            from.basement, from.basementVariation,
            from.decoration, from.decorationVariation,
            from.wallBasement, from.wallBasementVariation,
            from.wallDecoration, from.wallDecorationVariation
        );
    }

    public void SetVisualOrigin(TileBasement basement, string basementVariation, TileDecoration decoration, string decorationVariation, WallBasement wallBasement, string wallBasementVariation, WallDecoration wallDecoration, string wallDecorationVariation)
	{
		_originInfo.basement = basement;
		_originInfo.basementVariation = basementVariation;
		_originInfo.decoration = decoration;
		_originInfo.decorationVariation = decorationVariation;
        _originInfo.wallBasement = wallBasement;
        _originInfo.wallBasementVariation = wallBasementVariation;
        _originInfo.wallDecoration = wallDecoration;
        _originInfo.wallDecorationVariation = wallDecorationVariation;
        SetVisual(_originInfo);
	}

    public bool SetObject(GameObject newObject)
    {
        if (newObject)
        {
            Transform newTransform = newObject.transform;
            newTransform.SetParent(objectSocket);
            newTransform.localPosition = Vector3.zero;
            newTransform.localScale = Vector3.one;

            if (newObject.TryGetComponent(out _info.characterOnTile)) _info.placeableOnTile = _info.characterOnTile;
            else if (newObject.TryGetComponent(out _info.nonCharacterOnTile)) _info.placeableOnTile = _info.nonCharacterOnTile;
            else newObject.TryGetComponent(out _info.placeableOnTile);
            if (_info.placeableOnTile is not null) _info.placeableOnTile.PlaceOnTile(Info, this);
            anim.SetBool("HasObject", true);
        }
        else
        {
            UnsetObject();
        }
        _info.objectOnTile = newObject;
        return true;
    }

    public void UnsetObject()
    {
        GameObject oldObject = Info.objectOnTile;
        _info.characterOnTile = null;
        _info.nonCharacterOnTile = null;
        _info.objectOnTile = null;
		ITilePlaceable oldPlaceable = Info.placeableOnTile;
		_info.placeableOnTile = null;

		if (oldObject)
        {
            Transform oldTransform = oldObject.transform;
            if (oldTransform)
            {
                oldTransform.SetParent(null);
                oldTransform.localScale = Vector3.one;
            }
			oldPlaceable?.RemoveFromTile(Info, this);
        }
        anim.SetBool("HasObject", false);
    }

    public void AddTempObject(GameObject newObject)
    {
        if(!newObject || !tempSocket) return;

        newObject.transform.SetParent(tempSocket);
    }

    public void AddTempObject(GameObject newObject, Vector3 offset)
    {
        if (!newObject || !tempSocket) return;

        newObject.transform.SetParent(tempSocket);
        newObject.transform.localPosition = offset;
    }


    public Vector3 GetSocketPosition() => objectSocket ? objectSocket.position : transform.position;

	public void SetColor(Color newColor)
	{
		renderBase.color = renderDeco.color = newColor;
	}

    public bool CheckHighlight(TileHighlightType wantType) => (currentHighlight & wantType) > 0;

    public void AddHighlight(TileHighlightType wantType)
    {
        currentHighlight |= wantType;
        UpdateColor();
    }

    public void RemoveHighlight(TileHighlightType wantType)
    {
        currentHighlight &= ~wantType;
        UpdateColor();
    }

    public void RemoveHighlight(params TileHighlightType[] wantType)
    {
        TileHighlightType mask = constantMask;
        foreach (TileHighlightType currentType in wantType) mask |= currentType;
        mask &= ~constantMask;
        currentHighlight &= ~mask;
        UpdateColor();
    }

    public void RemoveHighlight()
    {
        currentHighlight &= constantMask;
        UpdateColor();
    }

    public void UpdateColor()
    {
        bool hasVisualizer = currentHighlight > TileHighlightType._Visualizer_;
        if (currentHighlight > 0)
        {
            Color result = OddColor;
            int added = 1;
            if (!CheckHighlight(TileHighlightType.Odd)) result *= 1.2f;
			bool isMovable = CheckHighlight(TileHighlightType.Movable);
			movableIcon.enabled = isMovable;
			bool isAttackable = CheckHighlight(TileHighlightType.Attackable);
			attackableIcon.enabled = isAttackable;
			if(isAttackable)
			{
				attackableIcon.color = Info.objectOnTile ? attackableColor : attackPossibilityColor;
			}
            if (CheckHighlight(TileHighlightType.LastMove))
            { result += lastMoveColor; ++added; }
            result /= added;
            result.a = 1.0f;
            SetColor(baseColor * result);
        }
        else 
        {
			movableIcon.enabled = false;
			attackableIcon.enabled = false;
            SetColor(baseColor);
		}

        anim.SetBool("HasVisualizer", hasVisualizer);
    }

	public void VisualObjectPass(TileMoveStruct info)
	{
		anim.SetTrigger("Passed");
	}

	public void VisualObjectEnter(TileMoveStruct info)
	{
		SetObject(info.target);
	}

	public void VisualObjectExit(TileMoveStruct info)
	{
		SetObject(null);
	}

	public void MouseHoverEnter()
	{
		anim.SetBool("Hovered", true);
		hoverIcon.SetActive(true);
	}

	public void MouseHoverExit()
	{
		anim.SetBool("Hovered", false);
		hoverIcon.SetActive(false);
	}

    public bool Select(ControllerBase from) => true;
    public bool Unselect(ControllerBase from) => true;
}
