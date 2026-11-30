# Résumé des mesures

- Machine : AMD Ryzen AI 7 PRO 350 w/ Radeon 860M (16 cœurs), Microsoft Windows 10.0.26300
- .NET 10.0.15, profil `full`, commit `aucun`, le 2026-11-27 09:06:18

## Pentes mesurées (exposant de la complexité observée)

Pente de la droite log-log ajustée sur tous les N. Pente 1 = O(n), 2 = O(n²), 0 = O(1) ; un facteur log n ajoute environ +0,1 sur cette plage de N.

(*) La zone de requête fait 5 % du côté du monde, et le monde grandit avec N (densité constante) : le nombre de résultats grandit donc comme N. Même un algorithme parfait a alors une pente de 1 ; ce qui compte, c'est l'écart avec la force brute (le facteur constant).

### Tests pour trouver toutes les paires (`pairs_tests`)

| Algorithme | Théorie | Uniforme, tailles homogènes | Uniforme, tailles variables | En amas, tailles homogènes | En amas, tailles variables |
|---|---|---|---|---|---|
| BruteForce | n² → 2 | 2,00 | 2,00 | 2,00 | 2,00 |
| UniformGrid | n → 1 | 0,99 | 1,02 | 1,06 | 1,09 |
| Quadtree | n log n → ≈1,1 | 1,06 | 1,09 | 1,20 | 1,22 |

### Tests par requête rectangle (`query_rect_tests`)

| Algorithme | Théorie | Uniforme, tailles homogènes | Uniforme, tailles variables | En amas, tailles homogènes | En amas, tailles variables |
|---|---|---|---|---|---|
| BruteForce | n → 1 | 1,00 | 1,00 | 1,00 | 1,00 |
| UniformGrid | résultats → 1 (*) | 0,76 | 0,73 | 0,81 | 0,77 |
| Quadtree | log n + résultats → 1 (*) | 0,57 | 0,57 | 0,66 | 0,64 |

### Tests par recherche des k plus proches (`knn_tests`)

| Algorithme | Théorie | Uniforme, tailles homogènes | Uniforme, tailles variables | En amas, tailles homogènes | En amas, tailles variables |
|---|---|---|---|---|---|
| BruteForce | n → 1 | 1,00 | 1,00 | 1,00 | 1,00 |
| UniformGrid | ≈1 → 0 | 0,02 | 0,00 | 0,67 | 0,66 |
| Quadtree | log n → ≈0,1 | 0,33 | 0,39 | 0,39 | 0,43 |

### Construction (`build_ms`)

| Algorithme | Théorie | Uniforme, tailles homogènes | Uniforme, tailles variables | En amas, tailles homogènes | En amas, tailles variables |
|---|---|---|---|---|---|
| BruteForce | 1 → 0 | 0,00 | -0,00 | 0,00 | 0,00 |
| UniformGrid | n → 1 | 1,17 | 1,12 | 0,98 | 0,99 |
| Quadtree | n log n → ≈1,1 | 1,23 | 1,18 | 1,27 | 1,18 |

## Comparaison à N = 20 000

En gras : le plus rapide de la ligne.

### Uniforme, tailles homogènes

| Mesure | BruteForce | UniformGrid | Quadtree |
|---|---|---|---|
| Construction (ms) | 0 | **0,369** | 1,86 |
| Mise à jour (objets en mouvement) (ms par image) | 0 | **0,366** | 1,75 |
| Toutes les paires en collision (ms) | 129 | **0,159** | 0,423 |
| Requête rectangle (µs par requête) | 125 | **1,02** | 1,5 |
| Requête cercle (µs par requête) | 15,2 | 0,961 | **0,922** |
| k plus proches voisins (µs par requête) | 23,3 | **0,711** | 2,61 |

### Uniforme, tailles variables

| Mesure | BruteForce | UniformGrid | Quadtree |
|---|---|---|---|
| Construction (ms) | 0,0001 | **0,494** | 1,83 |
| Mise à jour (objets en mouvement) (ms par image) | 0 | **0,407** | 1,72 |
| Toutes les paires en collision (ms) | 130 | **0,383** | 0,712 |
| Requête rectangle (µs par requête) | 122 | **1,34** | 1,91 |
| Requête cercle (µs par requête) | 15,3 | 1,23 | **1,03** |
| k plus proches voisins (µs par requête) | 23,3 | **0,869** | 2,94 |

### En amas, tailles homogènes

| Mesure | BruteForce | UniformGrid | Quadtree |
|---|---|---|---|
| Construction (ms) | 0,0001 | **0,421** | 1,51 |
| Mise à jour (objets en mouvement) (ms par image) | 0 | **0,42** | 1,47 |
| Toutes les paires en collision (ms) | 128 | **0,493** | 1,29 |
| Requête rectangle (µs par requête) | 39,6 | **0,8** | 1,08 |
| Requête cercle (µs par requête) | 15,5 | 0,714 | **0,651** |
| k plus proches voisins (µs par requête) | 23,2 | 11,2 | **2,85** |

### En amas, tailles variables

| Mesure | BruteForce | UniformGrid | Quadtree |
|---|---|---|---|
| Construction (ms) | 0 | **0,476** | 1,53 |
| Mise à jour (objets en mouvement) (ms par image) | 0 | **0,458** | 1,41 |
| Toutes les paires en collision (ms) | 132 | 2,62 | **2,48** |
| Requête rectangle (µs par requête) | 40,8 | **1,17** | 1,47 |
| Requête cercle (µs par requête) | 15,5 | 1,03 | **0,769** |
| k plus proches voisins (µs par requête) | 23,6 | 14,2 | **3,46** |
