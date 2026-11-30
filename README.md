# Partitionnement spatial pour les jeux vidéo

Projet d'algorithmique (EFREI) : implémenter et comparer des structures de partitionnement spatial (force brute, grille uniforme, quadtree) pour la détection de collisions, les requêtes de zone et les k plus proches voisins, dans un monde 2D. L'analyse complète est dans [`RAPPORT.md`](RAPPORT.md).

- **Algorithmes, banc de test et tests** : C# pur (.NET 10)
- **Visualisation** : Unity (les mêmes fichiers C# sont utilisés)

## Organisation

```text
unity/Assets/Scripts/
  Core/            < tout le code des algorithmes, en C# pur (aucune dépendance à Unity)
    Math/            Vec2, Aabb, Geometry (tests d'intersection + compteur de tests)
    Scenes/          SceneConfig, SceneGenerator, Mover, Rng (aléatoire reproductible)
    Indexes/         ISpatialIndex (le contrat commun), BruteForce, UniformGrid, Quadtree, IndexCatalog
    Debug/           IDebugDrawer (pour que les algos se dessinent sans connaître Unity)
  Viz/             < scripts Unity : simulation, rendu, caméra, panneau de contrôle
dotnet/
  SpatialPartitioning.Core/   compile les fichiers de unity/Assets/Scripts/Core (une seule copie du code)
  SpatialBench/               banc de test → results/*.csv
  SpatialTests/               tests : chaque algo doit donner les mêmes résultats que la force brute
tools/plot_results.py         graphiques à partir d'un CSV → results/plots/
tools/architecture_diagram.py schéma d'organisation → docs/architecture.png
RAPPORT.md                    le rapport (choix, résultats, analyse, recommandations)
docs/                         images du rapport
results/                      CSV des mesures (un fichier par machine et par lancement) et graphiques
```

## Prérequis

- [SDK .NET 10](https://dotnet.microsoft.com/download) (`dotnet --list-sdks` doit afficher une version 10.0.x)
- Pour la visualisation : [Unity Hub](https://unity.com/download) + Unity 6 (LTS)

## Commandes (depuis la racine du dépôt)

Lancer les tests de correction :

```bash
dotnet test dotnet/SpatialTests -c Release
```

Banc de test rapide (quelques secondes, pour vérifier que tout marche) :

```bash
dotnet run -c Release --project dotnet/SpatialBench -- quick
```

Banc de test complet (pour le rapport : jusqu'à 100 000 objets, plus de répétitions) :

```bash
dotnet run -c Release --project dotnet/SpatialBench -- full
```

Mesure complémentaire des plus proches voisins en amas, avec une requête faite dans un amas ou depuis le vide (affichée dans la console) :

```bash
dotnet run -c Release --project dotnet/SpatialBench -- knn-amas
```

Toujours mesurer en `-c Release`, PC branché sur secteur, sans programme lourd ouvert.

### Ce que mesure le banc de test

Pour chaque algorithme × nombre d'objets × répartition (uniforme / amas) × tailles (homogènes / variables) :

| Métrique (CSV) | Signification |
| --- | --- |
| `build_ms` | temps de construction (médiane) |
| `update_ms` | temps de mise à jour quand les objets bougent (médiane sur plusieurs images) |
| `query_rect_us`, `query_circle_us`, `knn_us` | temps moyen d'une requête (µs) |
| `pairs_ms`, `pairs_count` | temps pour trouver toutes les collisions, nombre de paires |
| `*_tests` | nombre de tests d'intersection : **identique sur tous les PC**, idéal pour vérifier la complexité |
| `memory_bytes`, `allocated_bytes` | mémoire de la structure (calculée) et allocations mesurées par le GC |

Les lignes `#` en tête du CSV décrivent la machine et le commit Git. En Python : `pandas.read_csv(f, comment="#")`.

### Graphiques

Prérequis : Python 3 avec `pip install -r tools/requirements.txt` (pandas, matplotlib, numpy).

```bash
python tools/plot_results.py
```

Prend le CSV le plus récent de `results/` (ou celui passé en argument) et produit `results/plots/<nom du csv>/` :

- `temps_*.png` : temps et mémoire en fonction de N, en échelles log-log, une case par type de scène ;
- `tests_*.png` : nombre de tests d'intersection, avec des droites de référence O(n), O(n log n), O(n²) ;
- `resume.md` : pentes mesurées (l'exposant de la complexité observée, à comparer à la théorie) et tableau comparatif des algorithmes.

Sur un graphique log-log, une droite de pente 1 correspond à O(n), une pente de 2 à O(n²).

## Visualisation dans Unity

1. Unity Hub → **Add** → **Add project from disk** → choisir le dossier `unity/`.
2. Choisir une version Unity 6 si le Hub le demande. Le premier import prend quelques minutes.
3. Appuyer sur **▶ Play** : la démo démarre toute seule (le script `Bootstrap` crée la simulation, pas besoin de configurer la scène).

Commandes : molette = zoom, clic droit = déplacer la vue.

- **Panneau de gauche** : algorithme, nombre d'objets, répartition, tailles, type de requête à la souris (rectangle, cercle, k plus proches voisins) et mesures de l'algorithme choisi.
- **Panneau de droite** : comparaison en direct de tous les algorithmes sur la même scène, mesurée chaque seconde (reconstruction, collisions, nombre de tests), sur une échelle logarithmique.
- Couleurs : rouge = en collision (avec un trait entre les deux objets), jaune = trouvé par la requête, losanges violets = objets que l'algorithme a dû **examiner** pour répondre. La force brute examine tout, une bonne structure presque rien.
- Chaque algorithme a sa couleur, la même dans Unity et dans les graphiques : force brute en bleu, grille en orange, quadtree en vert d'eau.

> Si Unity affiche une erreur sur `Input` : *Edit → Project Settings → Player → Active Input Handling* → **Both**.
>
> Si l'ouverture du dossier échoue : créer un nouveau projet "2D (Built-In Render Pipeline)" avec Unity Hub, puis copier `unity/Assets/Scripts` dedans.

## Ajouter un algorithme

1. Créer `unity/Assets/Scripts/Core/Indexes/MonAlgo.cs`, une classe qui implémente `ISpatialIndex`.
2. L'ajouter dans `IndexCatalog` (`Names` et `Create`).
3. Il est alors testé contre la force brute, mesuré par le banc de test et sélectionnable dans Unity, sans autre modification.

Contrainte : le code du dossier `Core` doit rester en **C# 9** sans `using UnityEngine` (Unity l'exige ; le projet `SpatialPartitioning.Core` vérifie les deux à la compilation).
