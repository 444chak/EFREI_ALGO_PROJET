# Partitionnement spatial pour les jeux vidéo

*Projet "Algorithmes pour les jeux", EFREI. Rapport.*

## Sommaire

- [Partitionnement spatial pour les jeux vidéo](#partitionnement-spatial-pour-les-jeux-vidéo)
  - [Sommaire](#sommaire)
  - [1. Le sujet](#1-le-sujet)
  - [2. Choix techniques](#2-choix-techniques)
  - [3. Organisation du projet](#3-organisation-du-projet)
  - [4. Les algorithmes](#4-les-algorithmes)
    - [4.1 Force brute](#41-force-brute)
    - [4.2 Grille uniforme](#42-grille-uniforme)
    - [4.3 Quadtree](#43-quadtree)
    - [4.4 Complexité théorique](#44-complexité-théorique)
  - [5. Les requêtes](#5-les-requêtes)
  - [6. Vérification](#6-vérification)
  - [7. Protocole de mesure](#7-protocole-de-mesure)
  - [8. Résultats](#8-résultats)
    - [8.1 Toutes les collisions](#81-toutes-les-collisions)
    - [8.2 Requêtes de zone](#82-requêtes-de-zone)
    - [8.3 k plus proches voisins](#83-k-plus-proches-voisins)
    - [8.4 Construction et mise à jour](#84-construction-et-mise-à-jour)
    - [8.5 Mémoire](#85-mémoire)
    - [8.6 Comparaison avec la théorie](#86-comparaison-avec-la-théorie)
  - [9. Analyse](#9-analyse)
  - [10. Recommandations par type de jeu](#10-recommandations-par-type-de-jeu)
  - [11. Visualisation Unity](#11-visualisation-unity)
  - [12. Limites et améliorations](#12-limites-et-améliorations)
  - [13. Conclusion](#13-conclusion)
  - [14. Reproduire les résultats](#14-reproduire-les-résultats)
  - [15. Références](#15-références)

---

## 1. Le sujet

Dans un jeu, des objets se déplacent dans un monde : des balles, des ennemis, des projectiles, des unités. À chaque image, le jeu doit savoir quels objets se touchent pour les faire rebondir ou leur infliger des dégâts, qui se trouve dans une zone donnée (le rayon d'une explosion, une sélection d'unités à la souris) et quels ennemis sont les plus proches du joueur.

Les mêmes questions reviennent ailleurs que dans la collision. L'IA cherche les ennemis à portée avec une requête cercle ou une recherche des plus proches, le rendu cherche les objets visibles à l'écran avec une requête rectangle, et une simulation de particules cherche les voisins de chaque particule.

La façon naïve consiste à comparer chaque objet avec tous les autres. Avec 10 objets, cela fait 45 comparaisons. Avec 20 000 objets, cela en fait 200 millions à chaque image. Sur ma machine, il faut 129 ms pour les faire, alors qu'un jeu à 60 images par seconde n'a que 16,7 ms pour tout calculer, physique, IA et affichage compris. On dépasse le budget de presque 8 fois.

Le partitionnement spatial range les objets selon leur position pour éviter ce travail inutile, puisque deux objets aux deux bouts de la carte ne peuvent pas se toucher. Il existe plusieurs façons de faire ce rangement, et ce projet en compare trois.

| | Idée en une phrase |
| --- | --- |
| Force brute | On compare tout le monde avec tout le monde. Elle sert de référence. |
| Grille uniforme | On découpe le monde en cases égales, comme un échiquier, et on ne compare que les voisins de case. |
| Quadtree | On coupe le monde en 4, puis on recoupe en 4 chaque zone trop peuplée, et ainsi de suite. |

Chacune répond aux quatre opérations demandées : la requête de zone (rectangle ou cercle), la recherche des k plus proches voisins, la détection de toutes les paires en collision et la mise à jour quand les objets bougent. Je les ai mesurées sur des scènes de 500 à 100 000 objets, avec des répartitions et des tailles d'objets différentes, puis comparées à la théorie.

---

## 2. Choix techniques

Le projet est écrit en C#, avec Unity pour la visualisation. Les algorithmes sont dans un dossier `Core` en C# pur, sans aucune dépendance à Unity, et ce dossier est compilé deux fois : par Unity pour la démo, et par un projet .NET classique pour les tests et les mesures. Ce qu'on teste et ce qu'on mesure est donc le même code que celui qu'on voit à l'écran. Le `Core` respecte les contraintes de Unity (C# 9 au maximum, aucun `using UnityEngine`), et le projet .NET le vérifie à chaque compilation.

Les mesures ne se font pas dans Unity, car l'éditeur ajoute du bruit avec son rendu, son propre ramasse-miettes et un compilateur différent. Elles passent par un programme .NET 10 compilé en mode Release. Unity sert à voir, le banc sert à mesurer.

Comme le temps dépend de la machine, j'ai ajouté un second indicateur. Un compteur augmente de 1 à chaque test d'intersection, c'est-à-dire chaque fois qu'un algorithme se demande si deux objets se touchent. Ce nombre est le même sur tous les PC, et il se compare directement à la complexité théorique, qui compte des opérations et non des millisecondes.

Tous les objets sont des cercles, définis par une position et un rayon. C'est la forme la plus simple qui ait une taille, et la taille compte puisque le sujet demande de la faire varier. La 2D suffit pour comparer les structures, car en 3D la grille devient une grille 3D et le quadtree un octree, sans que les conclusions changent.

Les structures sont stockées dans de grands tableaux contigus plutôt qu'avec un objet C# par case ou par nœud d'arbre. Le processeur lit des données rangées côte à côte bien plus vite qu'il ne suit des pointeurs. C'est aussi préférable dans Unity, où chaque allocation finit par déclencher une pause du ramasse-miettes, visible à l'écran sous forme de saccade.

Quand les objets bougent, les deux structures sont entièrement reconstruites. Pour la grille, c'est la méthode habituelle puisque reconstruire coûte déjà O(n). Pour le quadtree, une mise à jour incrémentale serait plus efficace mais nettement plus complexe. J'ai préféré une version simple et juste, et la partie 8.4 montre ce que ce choix coûte.

Les scènes sont tirées au hasard avec un générateur pseudo-aléatoire écrit pour le projet, plutôt qu'avec `System.Random` ou `UnityEngine.Random`, dont les résultats peuvent changer d'une version à l'autre. Avec la même graine, on obtient exactement les mêmes objets sur n'importe quel PC.

Le banc écrit ses résultats dans un CSV, et un script Python (pandas, matplotlib) en tire les graphiques et les pentes. On peut donc refaire les graphiques sans relancer les mesures, qui prennent plusieurs minutes.

Enfin, dans Unity, tout est créé par le code au lancement, sans prefab ni scène à préparer. Il suffit d'ouvrir le projet et d'appuyer sur Play.

---

## 3. Organisation du projet

![Organisation du projet](docs/architecture.png)

<sub>Schéma généré par Claude.</sub>

| Dossier | Rôle |
| --- | --- |
| `unity/Assets/Scripts/Core/` | Les algorithmes, la géométrie, la génération de scènes. C# pur. |
| `dotnet/SpatialPartitioning.Core/` | Projet .NET qui compile les fichiers du `Core` (aucune copie). |
| `dotnet/SpatialTests/` | Tests de justesse, chaque algorithme contre la force brute. |
| `dotnet/SpatialBench/` | Banc de mesure, qui écrit un CSV par lancement dans `results/`. |
| `tools/plot_results.py` | Graphiques et tableau de synthèse dans `results/plots/`. |
| `unity/Assets/Scripts/Viz/` | La démo interactive dans Unity. |

Les trois algorithmes respectent le même contrat, l'interface `ISpatialIndex` :

```csharp
void Build(Entity[] entities, int count);             // construire la structure
void Update(Entity[] entities, int count);            // les objets ont bougé
void QueryRect(Aabb rect, List<int> results);         // qui touche ce rectangle ?
void QueryCircle(Vec2 c, float r, List<int> results); // qui touche ce cercle ?
void KNearest(Vec2 p, int k, List<int> results);      // les k plus proches de p
void FindAllPairs(List<Pair> pairs);                  // toutes les collisions
long MemoryBytes();                                   // mémoire occupée
```

Les tests, le banc et Unity ne connaissent que cette interface. Pour ajouter un algorithme, il suffit d'écrire sa classe et de l'ajouter à la liste `IndexCatalog`. Il est alors testé, mesuré et sélectionnable dans Unity sans autre modification.

---

## 4. Les algorithmes

### 4.1 Force brute

Il n'y a rien à construire. Pour chaque question, on parcourt tous les objets, et pour les paires on fait la double boucle `i < j`, soit n(n−1)/2 tests. Elle est lente, mais on ne peut pas se tromper avec elle, et c'est pour cela qu'elle sert de référence dans les tests.

### 4.2 Grille uniforme

On découpe le monde en cases carrées de même taille. Chaque objet est inscrit dans toutes les cases que sa boîte touche, si bien qu'un gros objet peut occuper plusieurs cases.

La taille de case est choisie pour avoir environ un objet par case en moyenne, sans descendre sous le diamètre moyen des objets, sinon chaque objet occuperait des dizaines de cases. Le nombre de cases est plafonné à 4n pour ne pas exploser la mémoire.

Les cases sont stockées de façon compacte (format CSR). Un seul grand tableau contient les objets case par case, et un tableau d'indices indique où commence chaque case. Il n'y a pas de liste par case, donc pas de milliers de petites allocations.

Deux objets à cheval sur plusieurs cases peuvent se retrouver ensemble dans plusieurs d'entre elles, et la même paire risquerait d'être comptée plusieurs fois. Pour l'éviter, on ne garde la paire que dans la case qui contient le coin bas-gauche de l'intersection de leurs deux boîtes. Ce point appartient aux deux boîtes, donc cette case contient forcément les deux objets, et chaque paire est trouvée une seule fois sans table de hachage à côté.

Pour les k plus proches, on fouille la case du point, puis l'anneau de cases autour, puis l'anneau suivant, et on s'arrête dès que tous les objets pas encore vus sont forcément plus loin que le k-ième trouvé.

### 4.3 Quadtree

On part d'un carré qui englobe tout le monde. Un carré qui contient plus de 8 objets est coupé en 4, et on recommence dans chaque morceau, jusqu'à une profondeur maximale de 16.

Le quadtree d'origine (Finkel et Bentley, 1974) range des points et coupe à l'endroit d'un point de données. Ma version coupe toujours au milieu du carré (on parle de region quadtree), ce qui donne des carrés réguliers et une construction plus simple. Elle gère aussi des objets qui ont une taille.

Chaque objet est rangé dans le plus petit carré qui le contient entièrement. Un objet posé à cheval sur une ligne de coupe ne descend donc pas plus bas et reste dans le carré parent. Cette règle a un coût, que l'on retrouve dans les mesures (partie 9).

Les nœuds sont dans un tableau, et les objets d'un même sous-arbre sont rangés côte à côte. La construction se fait de haut en bas avec un tri par comptage, sans allocation par nœud.

Pour une requête de zone, on ne descend que dans les carrés qui touchent la zone. Pour les k plus proches, on fait un parcours en profondeur en visitant d'abord l'enfant le plus proche du point, et on saute tout carré plus éloigné que le k-ième meilleur candidat trouvé jusque-là.

Pour les paires, on utilise le fait que deux objets ne peuvent se toucher que si l'un est rangé dans le carré de l'autre ou dans un de ses descendants. Chaque objet est donc testé contre les objets suivants de son propre nœud, puis contre ceux des sous-arbres que sa boîte touche. Chaque paire est trouvée une seule fois, depuis l'objet rangé le plus haut.

### 4.4 Complexité théorique

| Opération | Force brute | Grille uniforme | Quadtree |
| --- | --- | --- | --- |
| Construction | O(1), rien à faire | O(n) | O(n log n) |
| Mise à jour (reconstruction) | O(1) | O(n) | O(n log n) |
| Requête de zone | O(n) | O(cases touchées + candidats) | O(log n + candidats) |
| k plus proches | O(n) | O(1) si objets bien répartis, O(n) au pire | O(log n) en moyenne |
| Toutes les paires | O(n²) | O(n) si bien répartis, O(n²) au pire | O(n log n) en moyenne |
| Mémoire | O(1) | O(n + cases) | O(n) |

Le pire cas de la grille se produit quand tout le monde s'entasse dans quelques cases, car on retombe alors sur la force brute à l'intérieur de ces cases. La partie 8.3 montre que, dans les scènes en amas, c'est surtout la recherche des plus proches depuis une zone vide qui s'en approche.

---

## 5. Les requêtes

Une requête de zone ou de plus proches voisins se fait toujours en deux étapes.

1. Le tri grossier. La structure élimine d'un coup des régions entières où la réponse ne peut pas se trouver, comme les cases loin de la zone ou les branches de l'arbre qui ne la touchent pas. Les objets qui restent sont les candidats.
2. Le test précis. Pour chaque candidat, on fait le vrai calcul géométrique et on garde ceux qui touchent vraiment la zone.

Une structure est d'autant plus efficace qu'elle laisse peu de candidats. Dans la démo Unity, les candidats apparaissent en violet et les objets trouvés en jaune. Il est normal de voir du violet un peu en dehors de la zone, puisque ce sont les objets des cases ou des carrés touchés, examinés puis rejetés.

Les tests précis se trouvent dans `Core/Math/Geometry.cs`. Deux cercles se touchent si la distance entre leurs centres est inférieure à la somme des rayons. Pour éviter la racine carrée, qui est lente, on compare les carrés, `dx² + dy² ≤ (r1 + r2)²`. Pour savoir si un cercle touche un rectangle, on "coince" le centre du cercle dans le rectangle, ce qui donne le point du rectangle le plus proche du centre, puis on regarde si ce point est à moins d'un rayon. Pour les k plus proches, on mesure la distance au carré de chaque candidat et on garde les k meilleurs dans un petit tas binaire, dont le pire élément sert de seuil pour éliminer les zones trop lointaines.

---

## 6. Vérification

Avant toute mesure, j'ai vérifié que la grille et le quadtree donnent exactement les mêmes réponses que la force brute (`dotnet/SpatialTests`). Les 35 tests réussissent. Ils couvrent les quatre types de scènes avant et après mouvement, des cas limites (scène vide, k plus grand que le nombre d'objets, 300 objets au même point, un objet géant qui couvre tout le monde) et des réglages extrêmes, comme des cases minuscules ou gigantesques pour la grille, ou un seul objet par feuille et une profondeur 0 pour le quadtree. La force brute est elle-même comparée à un calcul LINQ écrit autrement, et un test vérifie que la même graine redonne la même scène.

Pour les k plus proches, il a fallu fixer une règle de départage, le plus petit identifiant l'emportant à distance égale. Sans elle, deux algorithmes justes pouvaient renvoyer des objets différents et faire échouer le test.

---

## 7. Protocole de mesure

| Paramètre | Valeurs |
| --- | --- |
| Nombre d'objets N | 500, 1 000, 2 000, 5 000, 10 000, 20 000, 50 000, 100 000 |
| Répartition | uniforme, ou en amas (10 amas, distribution normale autour de chaque centre) |
| Tailles | homogènes (rayon 1), ou variables (95 % de petits objets de rayon 0,5 à 1,5 et 5 % de très gros, de rayon 5 à 20) |
| Scène | statique (construction puis requêtes) et dynamique (les objets bougent pendant 30 images à 60 i/s et on mesure `Update`) |

Le monde grandit avec N (côté = √N × 10), de sorte que la densité reste constante. Dans un monde de taille fixe, ajouter des objets ferait exploser le nombre de collisions pour tous les algorithmes, et on ne mesurerait plus que le temps d'écriture des résultats.

Chaque mesure de temps est répétée 7 fois et je garde la médiane, moins sensible qu'une moyenne à un ralentissement ponctuel du PC. Les requêtes sont mesurées sur 2 000 positions tirées au hasard, et je donne le temps moyen d'une requête. Les rectangles font 5 % du côté du monde et le cercle a un rayon de 2,5 %. Le nombre de tests d'intersection est relevé en même temps, et la mémoire correspond à la taille de la structure calculée champ par champ (`MemoryBytes`). Tout a été mesuré sur un AMD Ryzen AI 7 PRO 350 (16 cœurs) sous Windows, avec .NET 10 en mode Release et le PC sur secteur.

Les paires de la force brute ne sont mesurées que jusqu'à 20 000 objets, car au-delà une seule mesure prendrait plusieurs secondes.

Les données brutes sont dans `results/MR-ANDERSON_20261127-090618_full.csv`. Les 10 graphiques et le tableau de toutes les pentes (`resume.md`) sont dans `results/plots/MR-ANDERSON_20261127-090618_full/`.

Tous les graphiques ont des axes logarithmiques, où chaque graduation multiplie par 10. Une complexité en O(n^p) y devient une droite de pente p. Une pente de 1 correspond à O(n) (deux fois plus d'objets, deux fois plus de travail), et une pente de 2 à O(n²) (deux fois plus d'objets, quatre fois plus de travail). Le script ajuste une droite sur les points et en donne la pente, qui est l'exposant de complexité observé.

---

## 8. Résultats

### 8.1 Toutes les collisions

C'est l'opération la plus coûteuse, et celle qu'un jeu fait à chaque image. Le tableau donne le temps pour trouver toutes les paires avec 20 000 objets.

| Scène | Force brute | Grille | Quadtree |
| --- | --- | --- | --- |
| Uniforme, tailles homogènes | 129 ms | **0,16 ms** | 0,42 ms |
| Uniforme, tailles variables | 130 ms | **0,38 ms** | 0,71 ms |
| En amas, tailles homogènes | 128 ms | **0,49 ms** | 1,29 ms |
| En amas, tailles variables | 132 ms | 2,62 ms | **2,48 ms** |

Dans le cas simple, la grille est environ 800 fois plus rapide que la force brute, et le quadtree environ 300 fois. Les deux tiennent largement dans une image. L'écart vient du nombre de tests. Pour 20 000 objets uniformes, la force brute en fait 199 990 000, le quadtree 96 662 et la grille 20 951, soit environ un par objet.

Avec 100 000 objets, la grille reste sous la milliseconde en uniforme (0,98 ms) et le quadtree à 2,5 ms. Par extrapolation en n², la force brute prendrait environ 3 secondes par image.

Le cas le plus dur est la scène en amas avec des tailles variables à 100 000 objets, où les deux structures prennent environ 16 ms, soit le budget complet d'une image. Cette scène contient 372 245 collisions, et une bonne partie du temps sert simplement à les écrire dans la liste des résultats.

![Temps pour trouver toutes les paires](results/plots/MR-ANDERSON_20261127-090618_full/temps_pairs_ms.png)

### 8.2 Requêtes de zone

Avec 20 000 objets, une requête rectangle coûte environ 1 µs avec la grille, 1,5 µs avec le quadtree, et de 40 à 125 µs avec la force brute. Pour le cercle, les deux structures sont très proches (0,65 à 1,2 µs), avec un léger avantage au quadtree.

À 100 000 objets, la grille examine environ 285 objets par requête rectangle, le quadtree de 625 à 850, et la force brute les 100 000.

![Requêtes rectangle : nombre de tests](results/plots/MR-ANDERSON_20261127-090618_full/tests_query_rect_tests.png)

Un résultat m'a surpris. Avec la force brute, la requête rectangle (125 µs) est 8 fois plus lente que la requête cercle (15 µs), alors que les deux font exactement le même nombre de tests. L'explication vient du processeur, qui devine à l'avance la réponse à chaque "if" du code pour commencer à exécuter la suite. Quand il s'est trompé, il doit tout recommencer, ce qui coûte une quinzaine de cycles. Le test cercle ne contient qu'un "if", dont la réponse est presque toujours "non" puisque l'objet est le plus souvent loin, et le processeur le devine sans peine. Le test rectangle "coince" le centre de l'objet dans le rectangle avec plusieurs "if" (l'objet est-il à gauche, à droite, au-dessus, en dessous ?), dont la réponse dépend de la position de chaque objet. Dans une scène uniforme, elle varie au hasard et le processeur se trompe très souvent.

Je l'ai vérifié par une petite expérience. En remplaçant ces "if" par des fonctions min/max, que le processeur exécute sans avoir à deviner, la même requête passe de 120 µs à 28 µs. En amas, les objets sont groupés et les réponses plus régulières, d'où un temps plus faible (40 µs). La grille et le quadtree sont peu concernés, puisqu'ils ne testent qu'une poignée de candidats.

### 8.3 k plus proches voisins

Les deux structures se distinguent nettement sur cette opération (k = 10). Dans le banc principal, les points de requête sont tirés au hasard dans tout le monde.

| Scène, 100 000 objets | Force brute | Grille | Quadtree |
| --- | --- | --- | --- |
| Uniforme, tailles homogènes | 111 µs | **0,88 µs** | 5,0 µs |
| En amas, tailles homogènes | 112 µs | 50,4 µs | **4,1 µs** |

Quand les objets sont bien répartis, la grille est la plus rapide. Elle examine environ 29 objets par requête, que la scène en compte 20 000 ou 100 000, ce qui en fait un O(1) en pratique, car un ou deux anneaux de cases suffisent toujours.

En amas, le résultat s'inverse en moyenne. La grille examine environ 3 000 objets par requête et devient 12 fois plus lente que le quadtree.

![k plus proches voisins : temps](results/plots/MR-ANDERSON_20261127-090618_full/temps_knn_us.png)

Le graphique du nombre de tests montre le même effet. En uniforme, la courbe de la grille est plate, et en amas, elle remonte vers celle de la force brute.

![k plus proches voisins : nombre de tests](results/plots/MR-ANDERSON_20261127-090618_full/tests_knn_tests.png)

En testant la démo Unity, j'ai pourtant observé l'inverse en plaçant la souris dans un amas. La différence vient de l'endroit d'où part la requête. Comme les points du banc sont tirés dans tout le monde, la plupart tombent dans le vide entre les amas. J'ai donc ajouté une mesure qui compare ces requêtes à des requêtes faites dans un amas, à moins d'une unité d'un objet (`dotnet run -c Release --project dotnet/SpatialBench -- knn-amas`).

| Scène en amas, 10 plus proches | Grille, n'importe où | Quadtree, n'importe où | Grille, dans un amas | Quadtree, dans un amas |
| --- | --- | --- | --- | --- |
| 20 000 objets | 12,9 µs (939 tests) | **3,5 µs** (273 tests) | **1,05 µs** (67 tests) | 3,9 µs (315 tests) |
| 100 000 objets | 56 µs (2 974 tests) | **5,4 µs** (526 tests) | **1,2 µs** (69 tests) | 7,0 µs (665 tests) |

Dans un amas, la grille redevient la plus rapide, de 4 à 6 fois devant le quadtree, avec une soixantaine de tests par requête. Elle ne s'effondre que lorsque la requête part d'une zone vide. Elle doit alors parcourir des anneaux de cases de plus en plus larges avant de trouver 10 objets, puis, une fois l'amas atteint, examiner tout ce qui se trouve à cette distance, soit des milliers d'objets. Le quadtree élimine les grandes zones vides d'un coup, d'où son avantage dans ce cas.

### 8.4 Construction et mise à jour

| 100 000 objets | Grille | Quadtree |
| --- | --- | --- |
| Construction | 2,2 à 2,7 ms | 9,8 à 11,8 ms |
| Mise à jour par image | 1,9 à 2,3 ms | 9,2 à 11,0 ms |

La force brute n'a rien à construire. Le quadtree coûte environ 5 fois plus cher à reconstruire que la grille. À 100 000 objets qui bougent, le reconstruire à chaque image consomme plus de la moitié du budget d'une image (55 à 66 %), avant même la première requête. Pour une scène très dynamique, c'est un argument pour la grille, ou pour une mise à jour incrémentale de l'arbre (partie 12).

![Temps de construction](results/plots/MR-ANDERSON_20261127-090618_full/temps_build_ms.png)

![Mise à jour quand les objets bougent](results/plots/MR-ANDERSON_20261127-090618_full/temps_update_ms.png)

### 8.5 Mémoire

| 100 000 objets | Force brute | Grille | Quadtree |
| --- | --- | --- | --- |
| Mémoire de la structure | 128 octets | 1,4 à 1,8 Mo | 2,2 Mo |
| Par objet | ≈ 0 | 14 à 18 octets | ≈ 22 octets |

Les deux structures restent très raisonnables. La grille consomme un peu plus avec les tailles variables, parce qu'un gros objet est inscrit dans plusieurs cases, alors que le quadtree ne dépend que du nombre d'objets.

![Mémoire](results/plots/MR-ANDERSON_20261127-090618_full/temps_memory_bytes.png)

### 8.6 Comparaison avec la théorie

Les tableaux suivants donnent les pentes mesurées sur les graphiques log-log du nombre de tests. Une pente de 1 correspond à O(n) et une pente de 2 à O(n²). Sur cette plage de N, un facteur log n ajoute environ 0,1 à la pente.

Toutes les paires :

| Algorithme | Théorie | Uniforme | Uniforme, tailles var. | Amas | Amas, tailles var. |
| --- | --- | --- | --- | --- | --- |
| Force brute | n² → 2 | 2,00 | 2,00 | 2,00 | 2,00 |
| Grille | n → 1 | 0,99 | 1,02 | 1,06 | 1,09 |
| Quadtree | n log n → ≈ 1,1 | 1,06 | 1,09 | 1,20 | 1,22 |

k plus proches :

| Algorithme | Théorie | Uniforme | Uniforme, tailles var. | Amas | Amas, tailles var. |
| --- | --- | --- | --- | --- | --- |
| Force brute | n → 1 | 1,00 | 1,00 | 1,00 | 1,00 |
| Grille | ≈ 1 → 0 | 0,02 | 0,00 | 0,67 | 0,66 |
| Quadtree | log n → ≈ 0,1 | 0,33 | 0,39 | 0,39 | 0,43 |

Construction (temps) :

| Algorithme | Théorie | Uniforme | Uniforme, tailles var. | Amas | Amas, tailles var. |
| --- | --- | --- | --- | --- | --- |
| Grille | n → 1 | 1,17 | 1,12 | 0,98 | 0,99 |
| Quadtree | n log n → ≈ 1,1 | 1,23 | 1,18 | 1,27 | 1,18 |

![Paires : nombre de tests et droites de référence](results/plots/MR-ANDERSON_20261127-090618_full/tests_pairs_tests.png)

La force brute donne une pente de 2,00 pour les paires, ce qui correspond exactement au O(n²) attendu et confirme que la méthode de mesure est fiable.

La grille se comporte en O(n) pour les paires et en O(1) pour les k plus proches tant que les objets sont bien répartis. En amas, sa pente pour les k plus proches monte à 0,67, ce qui l'éloigne du O(1). Cette pente vient des requêtes tirées entre les amas (partie 8.3), car dans un amas le nombre de tests reste presque constant, de 56 à 69 entre 2 000 et 100 000 objets.

Le quadtree reste proche du O(n log n) pour les paires, un peu au-dessus en amas (1,2). Pour les k plus proches, il fait moins bien que prévu, avec une pente de 0,33 à 0,43 alors qu'un vrai O(log n) donnerait environ 0,1. La partie 9 propose une explication.

La construction monte un peu plus vite que prévu aux grands N (1,1 à 1,3). L'explication la plus probable est le cache du processeur. À 100 000 objets, les données ne tiennent plus dans les caches rapides et chaque accès coûte plus cher, alors que la théorie compte des opérations et ignore les défauts de cache.

Pour les requêtes de zone, la pente théorique vaut 1 et non 0. Le monde grandit avec N et la zone fait toujours 5 % de son côté, donc le nombre de résultats grandit comme N. L'intérêt des structures se lit plutôt dans l'écart avec la force brute. À 100 000 objets, la grille fait environ 350 fois moins de tests et le quadtree 120 à 160 fois moins.

---

## 9. Analyse

La grille gagne quand les objets sont bien répartis parce que son travail est très simple. Une division donne la case, puis on lit un tableau contigu, sans récursion ni pointeurs à suivre. Le quadtree doit descendre plusieurs niveaux, ce qui lui coûte un facteur 2 à 5 pour le même résultat.

En amas, la grille ne souffre pas là où sont les objets. Sa taille de case est choisie pour la densité moyenne, mais une requête faite dans un amas ne regarde qu'une soixantaine d'objets. Elle souffre en revanche des grandes zones vides. Une requête qui part du vide doit parcourir beaucoup de cases vides, puis examiner tout un morceau d'amas une fois qu'elle l'a atteint.

Le quadtree résiste mieux aux zones vides parce qu'il ne découpe que là où il y a du monde. Un grand carré vide est éliminé d'un coup, alors que la grille en parcourt toutes les cases. Son coût dépend du nombre d'objets plus que de leur répartition.

Son point faible vient probablement des objets à cheval sur les lignes de coupe. Avec la règle du plus petit carré qui contient entièrement l'objet, un tel objet ne peut pas descendre et reste dans un grand carré proche de la racine. Or ces grands carrés touchent presque toutes les zones de requête, donc ces objets sont examinés à chaque fois, même quand ils sont loin. Plus N grandit, plus il y a de lignes de coupe et d'objets coincés en haut de l'arbre. C'est à mon avis la cause la plus vraisemblable de la pente de 0,33 à 0,43 pour les k plus proches, au lieu de 0,1. La mesure faite dans les amas va dans ce sens, puisque le quadtree y examine 117 objets par requête à 2 000 objets et 665 à 100 000, alors que la grille reste autour de 60. Le phénomène se voit dans la démo Unity, où quelques losanges violets apparaissent loin de la souris. Pour le confirmer, il faudrait mesurer quelle part des objets reste dans les premiers niveaux de l'arbre, ou comparer avec un loose quadtree, qui n'a pas ce défaut (partie 12).

Les très gros objets gênent les deux structures. Dans la grille, chacun occupe des dizaines de cases, et dans le quadtree, ils restent en haut de l'arbre. Sur les paires à 20 000 objets, le surcoût va de ×1,7 à ×5, en partie parce que ces scènes contiennent aussi beaucoup plus de collisions. C'est le seul cas où le quadtree passe devant la grille sur les paires, la grille payant à la fois les amas et les gros objets.

---

## 10. Recommandations par type de jeu

Trois questions guident le choix : les objets sont-ils bien répartis ou regroupés, bougent-ils tous à chaque image, et d'où partent les requêtes ?

| Type de jeu | Caractéristiques | Recommandation | Pourquoi |
| --- | --- | --- | --- |
| Petit jeu, puzzle, jeu de plateau | Moins de quelques centaines d'objets | Force brute | À 500 objets, toutes les paires prennent environ 0,1 ms. Une structure ajouterait de la complexité pour rien. |
| Shoot'em up, bullet hell | Des milliers de projectiles de taille proche, répartis sur tout l'écran, qui bougent tous | Grille uniforme | Répartition uniforme, tailles homogènes et reconstruction à chaque image correspondent au cas idéal de la grille. Elle reconstruit 5 fois plus vite que le quadtree et trouve les paires 2 à 3 fois plus vite. |
| Jeu de foule, particules, boids | Beaucoup d'objets identiques, dynamiques, densité assez régulière | Grille uniforme | Mêmes raisons, et la recherche des voisins proches est en O(1). |
| Jeu de stratégie (RTS) | Unités regroupées en armées, sélection au rectangle, chaque unité cherche l'ennemi le plus proche | Grille uniforme | Les requêtes partent des unités, donc des amas, où la grille est 4 à 6 fois plus rapide que le quadtree pour les plus proches. Elle est aussi un peu plus rapide sur les requêtes rectangle. |
| IA qui cherche une cible ou une ressource lointaine | Un personnage isolé dans une grande zone vide cherche l'objet le plus proche | Quadtree | Quand la requête part du vide, le quadtree est environ 10 fois plus rapide que la grille. |
| Monde ouvert, MMO | Monde immense, villes très denses et grandes zones vides, beaucoup d'objets immobiles | Quadtree pour le décor statique | Il est construit une seule fois, ne gaspille pas de mémoire dans le vide et s'adapte aux villes. Pour les personnages qui bougent, une grille séparée ou un spatial hash est souvent plus adapté. |
| Jeu de physique avec objets de tailles très différentes | Petits débris et gros rochers mélangés | Quadtree, ou mieux un BVH | En amas avec tailles variables, le quadtree est légèrement devant. Un BVH, qui regroupe les objets plutôt que l'espace, serait encore plus adapté. |

Ces recommandations viennent de mes scènes de test, qui ne sont pas de vrais jeux, et donnent surtout une direction. Pour un vrai projet, il faudrait mesurer avec les données du jeu, ce que le banc permet de faire.

---

## 11. Visualisation Unity

La démo démarre toute seule quand on appuie sur Play, et les objets bougent en rebondissant sur les bords du monde.

Le panneau de gauche permet de choisir l'algorithme, le nombre d'objets, la répartition, les tailles et le type de requête faite à la souris (rectangle, cercle ou k plus proches). Le panneau de droite chronomètre les trois algorithmes chaque seconde sur la scène affichée et les compare avec des barres sur une échelle logarithmique.

À l'écran, on voit la structure de l'algorithme choisi (cases ou carrés, plus foncés là où il y a du monde), les objets en collision en rouge et reliés par un trait, les objets trouvés par la souris en jaune, et les objets examinés pour répondre sous forme de losanges violets. Chaque algorithme garde la même couleur dans Unity et dans les graphiques, bleu pour la force brute, orange pour la grille et vert d'eau pour le quadtree.

Avec la requête cercle, la force brute colore tout l'écran en violet, alors que la grille ne laisse qu'un petit paquet autour de la souris. En passant en amas et en comparant grille et quadtree sur les k plus proches, on retrouve en direct le résultat de la partie 8.3.

---

## 12. Limites et améliorations

Le défaut supposé du quadtree pourrait être corrigé par un loose quadtree. Chaque carré y déborde légèrement sur ses voisins (par exemple deux fois sa taille), et un objet descend dans le carré qui contient son centre. Plus aucun objet ne resterait coincé en haut de l'arbre, ce qui devrait rapprocher les k plus proches du vrai O(log n) et permettrait de vérifier l'explication de la partie 9.

Les deux structures reconstruisent tout à chaque image. Pour le quadtree, ne déplacer que les objets qui ont changé de carré éviterait de payer environ 10 ms par image à 100 000 objets, surtout quand la plupart des objets sont immobiles.

L'expérience de la partie 8.2 montre qu'écrire le test cercle-rectangle avec des min/max le rend environ 4 fois plus rapide. Cette optimisation simple profiterait aussi un peu à la grille et au quadtree.

Le spatial hash (Teschner et al., 2003) est une grille dont les cases sont rangées dans une table de hachage de taille fixe. Il n'a pas besoin de connaître la taille du monde à l'avance et ne paie rien pour les cases vides, ce qui convient à un monde infini ou très clairsemé. Ma grille en est la version "monde borné", qui range les cases dans un tableau et suppose donc de connaître les limites du monde.

D'autres arbres seraient intéressants à comparer. Le kd-tree (Bentley, 1975) coupe alternativement selon x et selon y, à l'endroit des données plutôt qu'au milieu, ce qui équilibre mieux l'arbre. Le BVH regroupe les objets plutôt que l'espace et conviendrait mieux aux objets de tailles très variées.

Les bonus du sujet n'ont pas été réalisés. Il s'agit de Sweep and Prune (Cohen et al., 1995), qui trie les boîtes selon un axe et profite de ce que l'ordre change peu d'une image à l'autre, du BVH dynamique, modifié objet par objet au lieu d'être reconstruit, de la version parallèle (Jobs et Burst dans Unity, ou construction sur GPU comme chez Karras, 2012), et de la 3D.

Enfin, tout a été mesuré sur une seule machine. Les nombres de tests sont reproductibles partout, mais les temps varieraient d'un PC à l'autre. Chaque configuration utilise une seule scène (une seule graine), et les 7 répétitions ne mesurent que la stabilité du chronomètre, pas la variation d'une scène à l'autre, d'où l'absence de barres d'erreur sur les graphiques. Par ailleurs, dans le banc principal, les requêtes sont tirées uniformément dans le monde. La partie 8.3 montre que cela change le résultat des plus proches voisins en amas, et il faudrait donc mesurer chaque opération avec des requêtes placées comme dans le jeu visé.

---

## 13. Conclusion

La force brute dépasse le budget d'une image dès quelques milliers d'objets, alors que la grille et le quadtree traitent 100 000 objets en quelques millisecondes, avec exactement les mêmes réponses. Les mesures suivent la théorie, avec du O(n²) pour la force brute et presque du O(n) pour les deux structures.

Aucune structure ne gagne partout. La grille est la plus rapide et la moins chère à reconstruire dans la plupart des cas, y compris pour les requêtes faites dans un amas. Elle perd son avantage quand une requête part d'une grande zone vide. Le quadtree est plus lent à construire, mais il élimine le vide d'un coup et devient alors nettement meilleur pour les plus proches voisins.

Le choix dépend donc de la scène et de l'endroit d'où partent les requêtes. Pour une scène dynamique, ou des requêtes faites près des objets, je prendrais la grille. Pour un monde avec de grandes zones vides et des requêtes qui en partent, je prendrais le quadtree, et pour une petite scène, la force brute.

---

## 14. Reproduire les résultats

Il faut le SDK .NET 10 et, pour les graphiques, Python 3 avec `pip install -r tools/requirements.txt`.

```bash
# 1. Vérifier que tout est juste (35 tests)
dotnet test dotnet/SpatialTests -c Release

# 2. Lancer le banc complet (plusieurs minutes, PC sur secteur)
dotnet run -c Release --project dotnet/SpatialBench -- full

# 3. Faire les graphiques à partir du CSV le plus récent
python tools/plot_results.py

# 4. Mesure complémentaire : plus proches voisins dans un amas ou depuis le vide
dotnet run -c Release --project dotnet/SpatialBench -- knn-amas
```

Pour la visualisation, ouvrir le dossier `unity/` depuis Unity Hub (Add project from disk), puis appuyer sur Play.

---

## 15. Références

- Finkel, R. A. et Bentley, J. L. (1974). *Quad trees: a data structure for retrieval on composite keys.* Acta Informatica. L'origine du quadtree, implémenté ici sous sa forme region quadtree (partie 4.3).
- Bentley, J. L. (1975). *Multidimensional binary search trees used for associative searching.* Communications of the ACM. L'article original du kd-tree, non implémenté ici (partie 12).
- Cohen, J. D., Lin, M. C., Manocha, D. et Ponamgi, M. (1995). *I-COLLIDE: an interactive and exact collision detection system for large-scale environments.* Il introduit Sweep and Prune et l'exploitation de la cohérence temporelle (partie 12).
- Teschner, M., Heidelberger, B., Müller, M., Pomeranets, D. et Gross, M. (2003). *Optimized Spatial Hashing for Collision Detection of Deformable Objects.* Le spatial hashing appliqué à la collision, variante "monde non borné" de la grille uniforme (parties 4.2 et 12).
- Karras, T. (2012). *Maximizing Parallelism in the Construction of BVHs, Octrees, and k-d Trees.* High Performance Graphics. La construction de ces structures en parallèle sur GPU (partie 12).
