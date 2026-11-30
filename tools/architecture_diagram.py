"""Schéma de l'organisation du projet -> docs/architecture.png"""
import sys
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyBboxPatch, FancyArrowPatch

out = sys.argv[1]

INK = "#18202c"
SOFT = "#4a5566"
FAINT = "#7b8597"
LINE = "#c9d0db"
ACCENT = "#2c5fb8"
CORE_BG = "#eaf1fb"
BOX_BG = "#ffffff"
ALGO = {"BruteForce": "#2a78d6", "UniformGrid": "#eb6834", "Quadtree": "#1baf7a"}

fig, ax = plt.subplots(figsize=(16, 7.6), dpi=170)
ax.set_xlim(0, 137)
ax.set_ylim(0, 62)
ax.axis("off")
fig.patch.set_facecolor("white")


def box(x, y, w, h, title, lines=(), path=None, bg=BOX_BG, edge=LINE, lw=1.2, title_size=12.5):
    ax.add_patch(FancyBboxPatch((x, y), w, h, boxstyle="round,pad=0,rounding_size=1.6",
                                fc=bg, ec=edge, lw=lw, zorder=2))
    ty = y + h - 3.4
    ax.text(x + w / 2, ty, title, ha="center", va="center", fontsize=title_size,
            fontweight="bold", color=INK, zorder=3)
    for i, line in enumerate(lines):
        ax.text(x + w / 2, ty - 3.3 - i * 2.9, line, ha="center", va="center", fontsize=9.6, color=SOFT, zorder=3)
    if path:
        ax.text(x + w / 2, y - 2.0, path, ha="center", va="center", fontsize=8.4, color=FAINT,
                family="monospace", zorder=3)


def arrow(x1, y1, x2, y2, label=None, lx=0, ly=1.4):
    ax.add_patch(FancyArrowPatch((x1, y1), (x2, y2), arrowstyle="-|>", mutation_scale=13,
                                 lw=1.4, color=FAINT, zorder=1, shrinkA=0, shrinkB=0))
    if label:
        ax.text((x1 + x2) / 2 + lx, (y1 + y2) / 2 + ly, label, ha="center", va="bottom",
                fontsize=8.8, color=FAINT, style="italic")


# --- Core (à gauche) ---
cx, cy, cw, ch = 3, 6, 36, 50
ax.add_patch(FancyBboxPatch((cx, cy), cw, ch, boxstyle="round,pad=0,rounding_size=2",
                            fc=CORE_BG, ec=ACCENT, lw=1.8, zorder=2))
ax.text(cx + cw / 2, cy + ch - 4, "Core", ha="center", va="center", fontsize=16, fontweight="bold", color=INK, zorder=3)
ax.text(cx + cw / 2, cy + ch - 8, "le code des algorithmes, en C# pur", ha="center", va="center", fontsize=9.8, color=SOFT, zorder=3)
ax.text(cx + cw / 2, cy + ch - 11, "(aucune dépendance à Unity)", ha="center", va="center", fontsize=9.2, color=FAINT, zorder=3)

# Sous-blocs du Core
sub_x, sub_w = cx + 3, cw - 6
box(sub_x, 28.5, sub_w, 13.5, "ISpatialIndex", ["le contrat commun"], bg=BOX_BG, title_size=11)
for i, (name, col) in enumerate(ALGO.items()):
    px = sub_x + 1.4 + i * 9.4
    ax.add_patch(FancyBboxPatch((px, 29.8), 8.6, 3.8, boxstyle="round,pad=0,rounding_size=0.8",
                                fc=col, ec="none", alpha=0.16, zorder=3))
    ax.text(px + 4.3, 31.7, name, ha="center", va="center", fontsize=7.6, color=INK, zorder=4, fontweight="bold")
box(sub_x, 18.5, sub_w, 8.5, "Math", ["vecteurs, boîtes, tests d'intersection"], title_size=10.5)
box(sub_x, 8.5, sub_w, 8.5, "Scenes", ["scènes reproductibles, mouvement"], title_size=10.5)
ax.text(cx + cw / 2, cy - 2.6, "unity/Assets/Scripts/Core", ha="center", va="center", fontsize=8.6, color=FAINT, family="monospace")

# --- Consommateurs (à droite) ---
bw, bh = 22, 13
col1 = 52
rows = {"tests": 44, "bench": 25.5, "unity": 7}

box(col1, rows["tests"], bw, bh, "Tests", ["mêmes réponses que", "la force brute ?"], "dotnet/SpatialTests")
box(col1, rows["bench"], bw, bh, "Banc de mesure", ["chronomètre et compte", "les tests"], "dotnet/SpatialBench")
box(col1, rows["unity"], bw, bh, "Unity", ["démo interactive,", "comparaison en direct"], "unity/Assets/Scripts/Viz")

# Chaîne de mesure : banc -> CSV -> Python -> graphiques
box(79, rows["bench"] + 1.5, 15, bh - 3, "CSV", ["1 ligne par mesure"], bg="#f6f7f9", title_size=11)
box(99, rows["bench"] + 1.5, 14, bh - 3, "Python", ["plot_results.py"], title_size=11.5)
box(118, rows["bench"] + 1.5, 16, bh - 3, "Graphiques", ["courbes et pentes"], bg="#f6f7f9", title_size=11)

ax.text(86.5, rows["bench"] - 0.5, "results/*.csv", ha="center", fontsize=8.2, color=FAINT, family="monospace")
ax.text(126, rows["bench"] - 0.5, "results/plots/", ha="center", fontsize=8.2, color=FAINT, family="monospace")

# Flèches Core -> consommateurs
for key in rows:
    y = rows[key] + bh / 2
    arrow(cx + cw, y, col1, y)
ax.text((cx + cw + col1) / 2, rows["tests"] + bh / 2 + 1.3, "utilisent", ha="center", fontsize=8.8, color=FAINT, style="italic")

yb = rows["bench"] + bh / 2
arrow(col1 + bw, yb, 79, yb)
arrow(94, yb, 99, yb)
arrow(113, yb, 118, yb)

ax.text(68, 60, "Un seul exemplaire du code des algorithmes, utilisé par trois programmes",
        ha="center", va="center", fontsize=12, color=INK)

fig.savefig(out, bbox_inches="tight", pad_inches=0.25, facecolor="white")
print("ok", out)
