using UnityEngine;
using UnityEngine.UI;

public class UI_GameInformation : MonoBehaviour
{
    [SerializeField] GameObject crew;
    [SerializeField] Image crewVisibility;

    [SerializeField] GameObject notation;
    [SerializeField] Image notationVisibility;

    void OnEnable()
    {
        crewVisibility.enabled = crew.activeInHierarchy;
        notationVisibility.enabled = notation.activeInHierarchy;
    }

    public void ToggleCrew()
    {
        bool result = !crew.activeInHierarchy;
        crew.SetActive(result);
        crewVisibility.enabled = result;
    }

    public void ToggleNotation()
    {
        bool result = !notation.activeInHierarchy;
        notation.SetActive(result);
        notationVisibility.enabled = result;
    }
}
