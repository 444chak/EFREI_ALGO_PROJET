using UnityEngine;

/// <summary>
/// Démarre la démo automatiquement quand on appuie sur Play, même dans une scène vide :
/// pas besoin de créer d'objets ni de glisser des scripts dans l'éditeur.
/// </summary>
static class Bootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        // Si quelqu'un a déjà mis un SimulationController dans la scène, on ne fait rien.
        if (UnityEngine.Object.FindAnyObjectByType<SimulationController>() != null) return;

        new GameObject("Simulation").AddComponent<SimulationController>();
    }
}
