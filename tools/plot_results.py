"""Trace les graphiques du rapport à partir d'un CSV du banc de test.

Usage (depuis la racine du dépôt) :
    python tools/plot_results.py                    # le CSV le plus récent de results/
    python tools/plot_results.py results/xxx.csv    # un CSV précis

Produit le dossier results/plots/<nom du csv>/ :
    temps_*.png   temps mesurés en fonction de N (échelles log-log)
    tests_*.png   nombre de tests d'intersection en fonction de N, avec des droites O(n), O(n log n), O(n²)
    resume.md     pentes mesurées (à comparer à la complexité théorique) et tableau comparatif

Lire un graphique log-log : une droite de pente 1 = O(n), pente 2 = O(n²), pente 0 = O(1).
La pente mesurée est donc l'exposant de la complexité observée.
"""

import sys
from pathlib import Path

import numpy as np
import pandas as pd
import matplotlib

matplotlib.use("Agg")  # pas de fenêtre : on écrit seulement des fichiers PNG
import matplotlib.pyplot as plt

ROOT = Path(__file__).resolve().parent.parent

# Une couleur par algorithme, dans l'ordre du catalogue (IndexCatalog) : un algorithme garde
# toujours sa couleur, même si on en ajoute d'autres. Palette testée pour les daltoniens.
PALETTE = ["#2a78d6", "#eb6834", "#1baf7a", "#eda100", "#e87ba4", "#008300", "#6250d6", "#e34948"]

SCENES = [
    ("Uniform", "Homogeneous", "Uniforme, tailles homogènes"),
    ("Uniform", "Variable", "Uniforme, tailles variables"),
    ("Clustered", "Homogeneous", "En amas, tailles homogènes"),
    ("Clustered", "Variable", "En amas, tailles variables"),
]

TIME_METRICS = {
    "build_ms": ("Construction", "ms"),
    "update_ms": ("Mise à jour (objets en mouvement)", "ms par image"),
    "pairs_ms": ("Toutes les paires en collision", "ms"),
    "query_rect_us": ("Requête rectangle", "µs par requête"),
    "query_circle_us": ("Requête cercle", "µs par requête"),
    "knn_us": ("k plus proches voisins", "µs par requête"),
    "memory_bytes": ("Mémoire de la structure", "octets"),
}

# Nombre de tests d'intersection (identique sur toutes les machines) + complexité attendue
TEST_METRICS = {
    "pairs_tests": ("Tests pour trouver toutes les paires", ["n", "n log n", "n²"]),
    "query_rect_tests": ("Tests par requête rectangle", ["1", "n"]),
    "knn_tests": ("Tests par recherche des k plus proches", ["1", "log n", "n"]),
}

# Complexité théorique attendue (exposant de n) pour comparer aux pentes mesurées
THEORY = {
    "pairs_tests": {"BruteForce": "n² → 2", "UniformGrid": "n → 1", "Quadtree": "n log n → ≈1,1"},
    "query_rect_tests": {
        "BruteForce": "n → 1",
        "UniformGrid": "résultats → 1 (*)",
        "Quadtree": "log n + résultats → 1 (*)",
    },
    "knn_tests": {"BruteForce": "n → 1", "UniformGrid": "≈1 → 0", "Quadtree": "log n → ≈0,1"},
    "build_ms": {"BruteForce": "1 → 0", "UniformGrid": "n → 1", "Quadtree": "n log n → ≈1,1"},
}


def load(csv_path: Path):
    """Lit le CSV (les lignes '#' décrivent la machine) et renvoie (données, en-têtes)."""
    header = {}
    for line in csv_path.read_text(encoding="utf-8").splitlines():
        if line.startswith("#") and ":" in line:
            key, value = line[1:].split(":", 1)
            header[key.strip()] = value.strip()
    df = pd.read_csv(csv_path, comment="#")
    df = df.dropna(subset=["value"])
    return df, header


def colors_for(df):
    algos = list(dict.fromkeys(df["algo"]))  # ordre d'apparition = ordre du catalogue
    return {a: PALETTE[i % len(PALETTE)] for i, a in enumerate(algos)}


def style_axes(ax):
    ax.set_xscale("log")
    ax.set_yscale("log")
    ax.grid(True, which="major", color="#e4e4e0", linewidth=0.8)
    ax.grid(True, which="minor", color="#f1f1ee", linewidth=0.5)
    for side in ("top", "right"):
        ax.spines[side].set_visible(False)
    for side in ("left", "bottom"):
        ax.spines[side].set_color("#b5b5ae")
    ax.tick_params(colors="#55554f", labelsize=8)


def series(df, metric, distribution, sizes, algo):
    s = df[(df.metric == metric) & (df.distribution == distribution) & (df.sizes == sizes) & (df.algo == algo)]
    s = s[s.value > 0].sort_values("n")
    return s.n.to_numpy(dtype=float), s.value.to_numpy(dtype=float)


def reference_curve(kind, n):
    return {
        "1": np.ones_like(n),
        "log n": np.log2(n),
        "n": n,
        "n log n": n * np.log2(n),
        "n²": n ** 2,
    }[kind]


def four_panels(df, metric, title, ylabel, colors, out, refs=None, header=None):
    """Une figure 2×2 (une case par type de scène), une courbe par algorithme."""
    fig, axes = plt.subplots(2, 2, figsize=(11, 8), sharex=True, sharey=True)
    fig.patch.set_facecolor("white")

    for ax, (dist, sizes, label) in zip(axes.flat, SCENES):
        style_axes(ax)
        ax.set_title(label, fontsize=10, color="#22221f", loc="left")
        all_x, first_values = [], []
        for algo, color in colors.items():
            x, y = series(df, metric, dist, sizes, algo)
            if len(x) == 0:
                continue
            ax.plot(x, y, color=color, linewidth=2, marker="o", markersize=5,
                    markeredgecolor="white", markeredgewidth=1, label=algo)
            all_x.extend(x)
            first_values.append(y[0])

        # Droites de référence en pointillés gris, partant du point le plus bas à gauche
        if refs and all_x:
            x = np.array(sorted(set(all_x)))
            for kind in refs:
                y0 = min(first_values)
                curve = reference_curve(kind, x)
                curve = curve / curve[0] * y0
                ax.plot(x, curve, color="#8a8a84", linewidth=1, linestyle=(0, (4, 3)), zorder=0)
                ax.annotate(f"O({kind})", (x[-1], curve[-1]), fontsize=8, color="#6b6b65",
                            xytext=(4, 0), textcoords="offset points", va="center")

    for ax in axes[1]:
        ax.set_xlabel("Nombre d'objets N", fontsize=9, color="#55554f")
    for ax in axes[:, 0]:
        ax.set_ylabel(ylabel, fontsize=9, color="#55554f")

    handles, labels = axes.flat[0].get_legend_handles_labels()
    fig.legend(handles, labels, loc="upper right", bbox_to_anchor=(0.97, 0.995), ncol=len(labels), frameon=False, fontsize=9)
    fig.suptitle(title, x=0.06, ha="left", fontsize=13, color="#22221f")
    if header:
        fig.text(0.06, 0.005, f"{header.get('cpu', '?')} · {header.get('runtime', '?')} · "
                              f"profil {header.get('profile', '?')} · commit {header.get('commit', '?')}",
                 fontsize=7, color="#8a8a84")
    fig.tight_layout(rect=(0, 0.02, 1, 0.95))
    fig.savefig(out, dpi=150)
    plt.close(fig)


def slope(x, y):
    """Pente de la droite qui passe au plus près des points en log-log = exposant observé."""
    if len(x) < 3:
        return float("nan")
    return float(np.polyfit(np.log(x), np.log(y), 1)[0])


def fmt(v):
    if np.isnan(v):
        return "–"
    return f"{v:.2f}".replace(".", ",")


def write_summary(df, header, colors, out):
    algos = list(colors)
    lines = [
        "# Résumé des mesures",
        "",
        f"- Machine : {header.get('cpu', '?')} ({header.get('cores', '?')} cœurs), {header.get('os', '?')}",
        f"- {header.get('runtime', '?')}, profil `{header.get('profile', '?')}`, commit `{header.get('commit', '?')}`, "
        f"le {header.get('date', '?')}",
        "",
        "## Pentes mesurées (exposant de la complexité observée)",
        "",
        "Pente de la droite log-log ajustée sur tous les N. Pente 1 = O(n), 2 = O(n²), 0 = O(1) ; "
        "un facteur log n ajoute environ +0,1 sur cette plage de N.",
        "",
        "(*) La zone de requête fait 5 % du côté du monde, et le monde grandit avec N (densité constante) : "
        "le nombre de résultats grandit donc comme N. Même un algorithme parfait a alors une pente de 1 ; "
        "ce qui compte, c'est l'écart avec la force brute (le facteur constant).",
        "",
    ]
    for metric in ["pairs_tests", "query_rect_tests", "knn_tests", "build_ms"]:
        title = TEST_METRICS.get(metric, TIME_METRICS.get(metric))[0]
        lines += [f"### {title} (`{metric}`)", ""]
        lines.append("| Algorithme | Théorie | " + " | ".join(s[2] for s in SCENES) + " |")
        lines.append("|---|---|" + "---|" * len(SCENES))
        for algo in algos:
            cells = []
            for dist, sizes, _ in SCENES:
                x, y = series(df, metric, dist, sizes, algo)
                if metric.endswith("_ms"):  # les petits N sont dominés par des coûts fixes
                    keep = x >= 2000
                    x, y = x[keep], y[keep]
                cells.append(fmt(slope(x, y)))
            theory = THEORY.get(metric, {}).get(algo, "?")
            lines.append(f"| {algo} | {theory} | " + " | ".join(cells) + " |")
        lines.append("")

    # Tableau comparatif au plus grand N où la force brute a encore été mesurée sur les paires
    pairs_n = df[(df.metric == "pairs_ms") & (df.algo == algos[0])].n
    n_ref = int(pairs_n.max()) if len(pairs_n) else int(df.n.max())
    lines += [f"## Comparaison à N = {n_ref:,}".replace(",", " "), "",
              "En gras : le plus rapide de la ligne.", ""]
    shown = ["build_ms", "update_ms", "pairs_ms", "query_rect_us", "query_circle_us", "knn_us"]
    for dist, sizes, label in SCENES:
        lines += [f"### {label}", "", "| Mesure | " + " | ".join(algos) + " |", "|---|" + "---|" * len(algos)]
        for metric in shown:
            values = []
            for algo in algos:
                v = df[(df.metric == metric) & (df.distribution == dist) & (df.sizes == sizes)
                       & (df.algo == algo) & (df.n == n_ref)].value
                values.append(float(v.iloc[0]) if len(v) else float("nan"))
            # La force brute n'a ni construction ni mise à jour : on ne la compte pas comme "la plus rapide"
            candidates = [v if not (metric in ("build_ms", "update_ms") and i == 0) else np.nan
                          for i, v in enumerate(values)]
            best = np.nanargmin(candidates) if not all(np.isnan(candidates)) else -1
            cells = []
            for i, v in enumerate(values):
                text = "–" if np.isnan(v) else f"{v:.3g}".replace(".", ",")
                cells.append(f"**{text}**" if i == best else text)
            name, unit = TIME_METRICS[metric]
            lines.append(f"| {name} ({unit}) | " + " | ".join(cells) + " |")
        lines.append("")

    out.write_text("\n".join(lines), encoding="utf-8")


def main():
    if len(sys.argv) > 1:
        csv_path = Path(sys.argv[1])
    else:
        files = sorted((ROOT / "results").glob("*.csv"), key=lambda p: p.stat().st_mtime)
        if not files:
            sys.exit("Aucun CSV dans results/ : lance d'abord le banc de test.")
        csv_path = files[-1]

    df, header = load(csv_path)
    colors = colors_for(df)
    out_dir = ROOT / "results" / "plots" / csv_path.stem
    out_dir.mkdir(parents=True, exist_ok=True)

    for metric, (title, unit) in TIME_METRICS.items():
        four_panels(df, metric, title, unit, colors, out_dir / f"temps_{metric}.png", header=header)
    for metric, (title, refs) in TEST_METRICS.items():
        four_panels(df, metric, title, "tests d'intersection", colors, out_dir / f"tests_{metric}.png",
                    refs=refs, header=header)
    write_summary(df, header, colors, out_dir / "resume.md")

    print(f"CSV lu      : {csv_path}")
    print(f"Graphiques  : {out_dir}")


if __name__ == "__main__":
    main()
