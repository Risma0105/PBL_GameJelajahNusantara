using UnityEngine;
using UnityEngine.UI;

public class ObjectClickSFX : MonoBehaviour
{
    public string namaSFX = "";

    private Button button;

    private void Start()
    {
        button = GetComponent<Button>();

        if (button != null)
        {
            button.onClick.AddListener(PlayClickSFX);
        }
    }

    private void OnMouseDown()
    {
        PlayClickSFX();
    }

    private void PlayClickSFX()
    {
        if (AudioManager.Instance != null && !string.IsNullOrEmpty(namaSFX))
        {
            AudioManager.Instance.PlaySFX(namaSFX);
        }
    }

    private void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(PlayClickSFX);
        }
    }
}