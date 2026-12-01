using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneTimer : MonoBehaviour
{
    [SerializeField] float durationSeconds = 300f;      // 5 menit
    [SerializeField] string nextScene = "10_CreditScene";

    float timer;
    bool loading;

    void Update()
    {
        if (loading) return;

        timer += Time.deltaTime;

        if (timer >= durationSeconds)
        {
            loading = true;
            SceneManager.LoadScene(nextScene);
        }
    }
}