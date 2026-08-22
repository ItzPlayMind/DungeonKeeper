using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ReturnToStart : MonoBehaviour
{
    void Start()
    {
#if UNITY_EDITOR
        if(Lobby.Instance == null)
            SceneManager.LoadScene(0);
        else
            Destroy(gameObject);
#endif
    }
}
