using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class SceneSwitcher : MonoBehaviour
{
    [Tooltip("Nome esatto della scena di destinazione (deve essere nei Build Settings).")]
    [SerializeField] private string targetSceneName;

    [Tooltip("Se attivo, blocca il passaggio se il catalogo non è ancora stato inizializzato.")]
    [SerializeField] private bool requireCatalogInitialized = true;

#if UNITY_WEBGL
    //avoid to activate this button in WebGL
    private void Awake()
    {
        gameObject.SetActive(false);
    }

    private void OnEnable() // "overrides" .SetActive(true)
    {
        gameObject.SetActive(false);
    }
#endif

    public void SwitchScene()
    {
        if (string.IsNullOrWhiteSpace(targetSceneName))
        {
            Debug.LogWarning("[SceneSwitcher] targetSceneName non impostato.");
            return;
        }

        if (requireCatalogInitialized && !CatalogSharedData.IsInitialized)
        {
            Debug.LogWarning("[SceneSwitcher] Catalogo non ancora inizializzato in CatalogSharedData.");
            return;
        }

        SceneManager.LoadScene(targetSceneName);
    }
}