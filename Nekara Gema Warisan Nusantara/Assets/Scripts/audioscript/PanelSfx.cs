using UnityEngine;

public class PanelSfx : MonoBehaviour
{
    public string namaSFX = "";

    private void OnEnable()
    {
        if (AudioManager.Instance != null && !string.IsNullOrEmpty(namaSFX))
        {
            AudioManager.Instance.PlaySFX(namaSFX);
        }
    }
}