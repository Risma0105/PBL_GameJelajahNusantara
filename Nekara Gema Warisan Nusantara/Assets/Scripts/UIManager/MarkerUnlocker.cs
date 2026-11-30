using UnityEngine;

public class MarkerUnlocker : MonoBehaviour
{
    [SerializeField] private GameObject titikMiniMap;

    public void ShowMarker()
    {
        titikMiniMap.SetActive(true);
    }
}