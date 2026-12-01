using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class UI_CharacterQuickInfo : CharacterTargetUIBase, ISelectable, IPointerEnterHandler, IPointerExitHandler
{
	[SerializeField] TextMeshProUGUI nameText;
	[SerializeField] TextMeshProUGUI numberText;
	[SerializeField] UI_HPBar hpBar;
	[SerializeField] UI_CharacterPortrait portrait;
    [SerializeField] Image mainImage;

    [SerializeField] Color normalColor;
    [SerializeField] Color highlightedColor;
    [SerializeField] Color selectedColor;

    Color currentColor;

    int currentIndex = -1;
    bool isHovered = false;

	protected override void OnConnected(CharacterBase target)
	{
        PlayerController.OnPlayerSelectCharacter -= OnCharacterSelected;
        PlayerController.OnPlayerSelectCharacter += OnCharacterSelected;
		hpBar.SetDelta(0);
		hpBar.Connect(target);
		portrait.Connect(target);
		currentIndex = transform.GetSiblingIndex();
        mainImage.color = normalColor;
        Refresh();
	}

    protected override void OnDisconnected(CharacterBase target)
	{
        PlayerController.OnPlayerSelectCharacter -= OnCharacterSelected;
		hpBar.Disconnect(target);
        portrait.Disconnect(target);
        Refresh();
	}

	public override void Refresh()
	{
		nameText.SetText(ConnectedCharacter ? ConnectedCharacter.DisplayName : "");
		numberText.SetText($"{currentIndex + 1}");
		hpBar.Refresh();
		portrait.Refresh();
	}

    void OnCharacterSelected(CharacterBase value)
    {
        bool isSelected = value == ConnectedCharacter;
        currentColor = isSelected ? selectedColor : normalColor;

        if (isSelected) mainImage.color = currentColor;
        else mainImage.color = isHovered ? highlightedColor : currentColor;
    }

    public void MouseHoverEnter() {  }

    public void MouseHoverExit() {  }

    public bool Select(ControllerBase from) => ConnectedCharacter.Select(from);

    public bool Unselect(ControllerBase from) => true;

    public GameObject GetHoveredObject() => ConnectedCharacter.gameObject;

    public void SelectConnectedCharacter() => InputManager.ClaimSelectByCharacter(ConnectedCharacter);

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        mainImage.color = highlightedColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        mainImage.color = currentColor;
    }
}
