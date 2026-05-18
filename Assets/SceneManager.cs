using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SceneManager : MonoBehaviour
{
    public bool isAutoLoad = false;
    public string nextScene;
    public float delay = 5f;

    void Start() {
        if(isAutoLoad) {
            StartCoroutine(AutoLoadScene());
        }
    }

    IEnumerator AutoLoadScene()
    {
        yield return new WaitForSeconds(delay);
        LoadScene(nextScene);
    }
    
    public void LoadScene(string sceneName)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
    }
}
