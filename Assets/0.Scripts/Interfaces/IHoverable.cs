using UnityEngine;

public interface IHoverable
{
	public void MouseHoverEnter();
	public void MouseHoverExit();
	public GameObject GetHoveredObject();
}
