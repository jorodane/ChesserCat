using System;
using UnityEngine;

public class CharacterMarkerModule : CharacterModule
{
    [SerializeField] Animator anim;

    static int handle_IsSelected = Animator.StringToHash("isSelected");

    public override void OnRegistration(CharacterBase newOwner)
    {
        base.OnRegistration(newOwner);
        newOwner.OnSelected -= OnSelected;
        newOwner.OnSelected += OnSelected;
    }

    public override void OnUnregistration(CharacterBase oldOwner)
    {
        base.OnUnregistration(oldOwner);
        oldOwner.OnSelected -= OnSelected;
    }

    void OnSelected(bool isSelected, ControllerBase from)
    {
        if (!anim) return;
        anim.SetBool(handle_IsSelected, isSelected);
    }
}
