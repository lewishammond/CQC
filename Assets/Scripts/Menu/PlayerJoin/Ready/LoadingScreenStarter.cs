using System;
using Eflatun.SceneReference;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Menu.PlayerJoin
{
    public class LoadingScreenStarter : MonoBehaviour
    {
        [SerializeField] private PlayerReadyManager readyManager;
        [SerializeField] private SceneReference loadingScene;

        private AsyncOperation sceneLoad;

        private void OnEnable()
        {
            readyManager.OnEveryoneReady.AddListener(OnEveryoneReady);
            readyManager.OnReadyToLoad.AddListener(OnReadyToLoad);
        }
        
        private void OnDisable()
        {
            readyManager.OnEveryoneReady.RemoveListener(OnEveryoneReady);
            readyManager.OnReadyToLoad.RemoveListener(OnReadyToLoad);
        }

        private void OnEveryoneReady()
        {
            extDebug.Notifications.DN.Notify("Starting to Load Loading Scene");
            sceneLoad = SceneManager.LoadSceneAsync(loadingScene.BuildIndex);
            
            if(sceneLoad != null)
                sceneLoad.allowSceneActivation = false;
        }

        private void OnReadyToLoad()
        {
            if (sceneLoad == null)
                throw new InvalidOperationException();

            sceneLoad.allowSceneActivation = true;
            
            Debug.LogError("Need to pass info to game load");
        }
    }
}