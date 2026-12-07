using UnityEngine;

public interface ISelectable
{
	public bool Select(ControllerBase from);
	public bool Unselect(ControllerBase from);
}
