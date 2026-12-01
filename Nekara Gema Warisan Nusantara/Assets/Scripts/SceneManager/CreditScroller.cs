using UnityEngine;
using UnityEngine.SceneManagement;

public class CreditsScroller : MonoBehaviour
{
    [SerializeField] RectTransform content;
    [SerializeField] float speed = 60f;
    [SerializeField] float startY = -1200f;   // posisi awal (di bawah layar)
    [SerializeField] float endY = 2500f;      // posisi akhir, lalu balik ke startY
    [SerializeField] string menuScene = "00_MainMenu";

    void Start()
    {
        if (content == null) content = GetComponent<RectTransform>();
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, startY);
    }

    void Update()
    {
        float s = Input.anyKey ? speed * 3f : speed; // tahan tombol = ngebut
        content.anchoredPosition += Vector2.up * s * Time.deltaTime;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SceneManager.LoadScene(menuScene);
            return;
        }

        // looping: setelah lewat endY, balik lagi ke bawah
        if (content.anchoredPosition.y >= endY)
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, startY);
    }
}