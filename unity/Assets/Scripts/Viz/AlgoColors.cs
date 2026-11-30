using UnityEngine;

/// <summary>
/// Une couleur par algorithme, dans l'ordre de IndexCatalog : les MÊMES que dans les graphiques
/// Python (tools/plot_results.py), en version adaptée au fond sombre. Ainsi la grille est
/// toujours orange et le quadtree toujours vert d'eau, partout. Palette testée pour les daltoniens.
/// </summary>
public static class AlgoColors
{
    static readonly Color32[] Palette =
    {
        new Color32(0x39, 0x87, 0xe5, 0xff), // bleu       : BruteForce
        new Color32(0xd9, 0x59, 0x26, 0xff), // orange     : UniformGrid
        new Color32(0x19, 0x9e, 0x70, 0xff), // vert d'eau : Quadtree
        new Color32(0xc9, 0x85, 0x00, 0xff), // jaune      : algorithmes suivants...
        new Color32(0xd5, 0x51, 0x81, 0xff), // magenta
        new Color32(0x0c, 0xa3, 0x0c, 0xff), // vert
        new Color32(0x90, 0x85, 0xe9, 0xff), // violet
        new Color32(0xe6, 0x67, 0x67, 0xff), // rouge
    };

    /// <param name="catalogIndex">Indice de l'algorithme dans IndexCatalog.Names.</param>
    public static Color For(int catalogIndex) => Palette[catalogIndex % Palette.Length];
}
