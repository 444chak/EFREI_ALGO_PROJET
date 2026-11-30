using System;
using System.Collections.Generic;
using Spatial;
using UnityEngine;

public enum QueryMode { None, Rect, Circle, KNearest }

/// <summary>
/// Contrôleur principal de la démo :
///  - génère la scène et construit l'algorithme choisi ;
///  - à chaque image (Update) : déplace les objets, met à jour la structure,
///    détecte les collisions, fait une requête à la position de la souris ;
///  - une fois par seconde : mesure tous les algorithmes sur la même scène (comparaison en direct) ;
///  - dessine tout (OnRenderObject) et affiche les panneaux (OnGUI).
/// Les champs publics sont aussi modifiables dans l'Inspector de Unity.
/// </summary>
public class SimulationController : MonoBehaviour
{
    [Header("Scène")]
    [Range(100, 20000)] public int objectCount = 2000;
    public Distribution distribution = Distribution.Uniform;
    public SizeMode sizes = SizeMode.Homogeneous;
    public int seed = 42;
    public bool moving = true;
    [Range(0f, 20f)] public float timeScale = 3f;

    [Header("Structure")]
    [Tooltip("Indice dans IndexCatalog.Names")]
    public int algorithm = 1;
    public bool showStructure = true;
    public bool showCollisionLinks = true;

    [Header("Requête à la souris")]
    public QueryMode queryMode = QueryMode.Circle;
    [Range(0.01f, 0.3f)] public float querySize = 0.05f; // fraction de la taille du monde
    [Range(1, 50)] public int k = 10;
    [Tooltip("Montre les objets que l'algorithme a dû examiner pour répondre")]
    public bool showTested = true;

    [Header("Comparaison en direct")]
    public bool showComparison = true;

    // Couleurs des objets
    static readonly Color NormalColor = new Color(0.78f, 0.82f, 0.90f, 0.85f);
    static readonly Color CollidingColor = new Color(0.96f, 0.32f, 0.32f, 1f);
    static readonly Color CollisionHalo = new Color(0.96f, 0.32f, 0.32f, 0.18f);
    static readonly Color CollisionLink = new Color(1f, 0.45f, 0.45f, 0.7f);
    static readonly Color QueriedColor = new Color(1f, 0.86f, 0.25f, 1f);
    static readonly Color TestedColor = new Color(0.70f, 0.60f, 1f, 0.95f);
    static readonly Color QueryShapeColor = new Color(1f, 1f, 1f, 0.9f);

    static readonly string[] DistributionLabels = { "Uniforme", "Amas" };
    static readonly string[] SizeLabels = { "Homogènes", "Variables" };
    static readonly string[] QueryLabels = { "Aucune", "Rect.", "Cercle", "k-PPV" };

    const int MaxCollisionLinks = 4000;  // au-delà, les traits deviennent illisibles
    const float CompareInterval = 1f;    // secondes entre deux comparaisons

    // État
    Scene scene;
    ISpatialIndex index;
    readonly List<Pair> pairs = new List<Pair>();
    readonly List<int> queryResults = new List<int>();
    readonly List<Vec2> testedPositions = new List<Vec2>();
    bool[] isColliding = new bool[0];
    bool[] isQueried = new bool[0];
    GLDraw draw;
    CameraController2D cameraCtl;
    AlgorithmComparer comparer;
    float nextCompareTime;

    // Réglages actuellement appliqués (pour détecter un changement)
    int appliedCount = -1, appliedSeed, appliedAlgorithm = -1;
    Distribution appliedDistribution;
    SizeMode appliedSizes;

    // Mesures affichées (lissées pour rester lisibles)
    float buildMs, updateMs, pairsMs, queryMs, fps;
    long queryTests;
    Vector2 mouseWorld;
    bool mouseInView;
    readonly System.Diagnostics.Stopwatch stopwatch = new System.Diagnostics.Stopwatch();

    // Interface
    Rect leftPanelRect, rightPanelRect;
    GUIStyle panelStyle, titleStyle, headerStyle, labelStyle, smallStyle, valueStyle;

    // ------------------------------------------------------------------
    // Cycle de vie Unity
    // ------------------------------------------------------------------

    void Start()   // appelé une fois, au lancement
    {
        cameraCtl = gameObject.AddComponent<CameraController2D>();
        draw = new GLDraw();
        comparer = new AlgorithmComparer();
        ApplySettingsIfChanged();
    }

    void OnDestroy()
    {
        draw?.Dispose();
    }

    void Update()  // appelé à chaque image
    {
        ApplySettingsIfChanged();

        // 1. Les objets bougent, la structure suit
        if (moving)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f) * timeScale;
            Mover.Step(scene, dt);
            stopwatch.Restart();
            index.Update(scene.Entities, scene.Count);
            stopwatch.Stop();
            updateMs = Smooth(updateMs);
        }

        // 2. Collisions
        stopwatch.Restart();
        index.FindAllPairs(pairs);
        stopwatch.Stop();
        pairsMs = Smooth(pairsMs);

        Array.Clear(isColliding, 0, isColliding.Length);
        foreach (Pair p in pairs)
        {
            isColliding[p.A] = true;
            isColliding[p.B] = true;
        }

        // 3. Requête à la position de la souris
        RunMouseQuery();

        // 4. De temps en temps : tous les algorithmes sur la même scène
        if (showComparison && Time.unscaledTime >= nextCompareTime)
        {
            comparer.Measure(scene);
            nextCompareTime = Time.unscaledTime + CompareInterval;
        }

        fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f), 0.05f);
        cameraCtl.InputBlocked = MouseOverPanel();
    }

    // ------------------------------------------------------------------
    // Scène et structure
    // ------------------------------------------------------------------

    void ApplySettingsIfChanged()
    {
        algorithm = Mathf.Clamp(algorithm, 0, IndexCatalog.Names.Length - 1);

        bool sceneChanged = objectCount != appliedCount || distribution != appliedDistribution
                            || sizes != appliedSizes || seed != appliedSeed;
        if (sceneChanged)
        {
            var config = new SceneConfig { Count = objectCount, Distribution = distribution, Sizes = sizes, Seed = (ulong)seed };
            scene = SceneGenerator.Generate(config);
            isColliding = new bool[scene.Count];
            isQueried = new bool[scene.Count];
            cameraCtl.Frame(scene.Bounds);
            nextCompareTime = 0f; // nouvelle scène : nouvelle comparaison tout de suite

            appliedCount = objectCount;
            appliedDistribution = distribution;
            appliedSizes = sizes;
            appliedSeed = seed;
        }

        if (sceneChanged || algorithm != appliedAlgorithm)
        {
            index = IndexCatalog.Create(IndexCatalog.Names[algorithm]);
            stopwatch.Restart();
            index.Build(scene.Entities, scene.Count);
            stopwatch.Stop();
            buildMs = (float)stopwatch.Elapsed.TotalMilliseconds;
            updateMs = pairsMs = queryMs = 0f;
            appliedAlgorithm = algorithm;
        }
    }

    void RunMouseQuery()
    {
        Array.Clear(isQueried, 0, isQueried.Length);
        queryResults.Clear();
        testedPositions.Clear();
        queryTests = 0;
        mouseInView = !MouseOverPanel();
        if (queryMode == QueryMode.None || !mouseInView) return;

        mouseWorld = cameraCtl.MouseWorld();
        var p = new Vec2(mouseWorld.x, mouseWorld.y);

        // Première fois : chronométrée, sans rien enregistrer (pour ne pas fausser le temps)
        stopwatch.Restart();
        long before = Geometry.TestCount;
        RunQuery(p);
        queryTests = Geometry.TestCount - before;
        stopwatch.Stop();
        queryMs = Smooth(queryMs);

        // Deuxième fois : on enregistre les objets examinés, pour les montrer à l'écran
        if (showTested)
        {
            Geometry.TestedPositions = testedPositions;
            RunQuery(p);
            Geometry.TestedPositions = null;
        }

        foreach (int id in queryResults) isQueried[id] = true;
    }

    void RunQuery(Vec2 p)
    {
        float size = QueryWorldSize();
        switch (queryMode)
        {
            case QueryMode.Rect: index.QueryRect(MakeQueryRect(p, size), queryResults); break;
            case QueryMode.Circle: index.QueryCircle(p, size, queryResults); break;
            case QueryMode.KNearest: index.KNearest(p, k, queryResults); break;
        }
    }

    float QueryWorldSize() => querySize * scene.Bounds.Width;

    static Aabb MakeQueryRect(Vec2 c, float size) =>
        new Aabb(new Vec2(c.X - size, c.Y - size * 0.6f), new Vec2(c.X + size, c.Y + size * 0.6f));

    float Smooth(float previous) => Mathf.Lerp(previous, (float)stopwatch.Elapsed.TotalMilliseconds, 0.1f);

    // ------------------------------------------------------------------
    // Dessin du monde
    // ------------------------------------------------------------------

    void OnRenderObject()
    {
        if (scene == null || draw == null) return;
        if (Camera.current != cameraCtl.Cam) return; // pas dans la vue "Scene" de l'éditeur

        // 1. La structure (cases, nœuds), en fond
        if (showStructure) index.DebugDraw(draw);

        // 2. Les objets. Les trop petits à l'écran sont un peu grossis pour rester visibles.
        float pixel = cameraCtl.WorldUnitsPerPixel;
        float minRadius = pixel * 1.5f;
        for (int i = 0; i < scene.Count; i++)
        {
            Entity e = scene.Entities[i];
            var pos = new Vector2(e.Pos.X, e.Pos.Y);
            float r = Mathf.Max(e.Radius, minRadius);
            if (isColliding[i] && !isQueried[i])
            {
                draw.FillCircle(pos, r * 1.9f, CollisionHalo); // halo autour des objets qui se touchent
                draw.FillCircle(pos, r, CollidingColor);
            }
            else
            {
                draw.FillCircle(pos, r, isQueried[i] ? QueriedColor : NormalColor);
            }
        }

        // 3. Un trait entre les deux objets de chaque collision
        if (showCollisionLinks && pairs.Count <= MaxCollisionLinks)
            foreach (Pair p in pairs)
            {
                Vec2 a = scene.Entities[p.A].Pos, b = scene.Entities[p.B].Pos;
                draw.Line(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y), CollisionLink);
            }

        // 4. Les objets que la requête a dû examiner (petits losanges violets)
        if (showTested)
        {
            float size = pixel * 3f;
            foreach (Vec2 t in testedPositions)
                draw.FillDiamond(new Vector2(t.X, t.Y), size, TestedColor);
        }

        DrawQueryShape();
        draw.Flush();
    }

    void DrawQueryShape()
    {
        if (!mouseInView || queryMode == QueryMode.None) return;
        float size = QueryWorldSize();
        switch (queryMode)
        {
            case QueryMode.Rect:
                draw.RectOutline(MakeQueryRect(new Vec2(mouseWorld.x, mouseWorld.y), size), QueryShapeColor);
                break;
            case QueryMode.Circle:
                draw.CircleOutline(mouseWorld, size, QueryShapeColor);
                break;
            case QueryMode.KNearest:
                foreach (int id in queryResults)
                {
                    Vec2 pos = scene.Entities[id].Pos;
                    draw.Line(mouseWorld, new Vector2(pos.X, pos.Y), QueryShapeColor);
                }
                break;
        }
    }

    // ------------------------------------------------------------------
    // Panneaux (IMGUI : l'interface est entièrement décrite en code)
    //   à gauche : les réglages et les mesures de l'algorithme choisi
    //   à droite : la comparaison en direct de tous les algorithmes
    // ------------------------------------------------------------------

    void OnGUI()
    {
        EnsureStyles();
        DrawPanel(new Rect(10, 10, 330, Screen.height - 20), DrawControls, ref leftPanelRect);
        if (showComparison)
            DrawPanel(new Rect(Screen.width - 350, 10, 340, Screen.height - 20), DrawComparison, ref rightPanelRect);
        else
            rightPanelRect = Rect.zero;
    }

    /// <summary>Dessine un panneau à fond sombre et retient la place qu'il occupe vraiment à l'écran.</summary>
    void DrawPanel(Rect area, Action content, ref Rect used)
    {
        GUILayout.BeginArea(area);
        GUILayout.BeginVertical(panelStyle);
        content();
        GUILayout.EndVertical();
        // La taille réelle n'est connue qu'à l'étape de dessin (Repaint), pas à l'étape de mise en page
        if (Event.current.type == EventType.Repaint)
        {
            Rect r = GUILayoutUtility.GetLastRect();
            used = new Rect(area.x + r.x, area.y + r.y, r.width, r.height);
        }
        GUILayout.EndArea();
    }

    void DrawControls()
    {
        GUILayout.Label("Partitionnement spatial", titleStyle);

        Section("Algorithme");
        algorithm = GUILayout.Toolbar(algorithm, IndexCatalog.Names);
        // Trait de couleur sous le bouton choisi : la couleur de l'algorithme partout dans la démo
        Rect bar = GUILayoutUtility.GetLastRect();
        float w = bar.width / IndexCatalog.Names.Length;
        FillRect(new Rect(bar.x + w * algorithm + 4, bar.yMax + 1, w - 8, 3), AlgoColors.For(algorithm));
        GUILayout.Space(4);
        showStructure = GUILayout.Toggle(showStructure, " Afficher la structure");

        Section("Scène");
        GUILayout.Label("Objets : " + objectCount.ToString("N0"), labelStyle);
        // Curseur logarithmique : de 100 à 20 000
        float t = Mathf.Log(objectCount / 100f) / Mathf.Log(200f);
        float newT = GUILayout.HorizontalSlider(t, 0f, 1f);
        if (!Mathf.Approximately(newT, t)) objectCount = Mathf.RoundToInt(100f * Mathf.Pow(200f, newT));
        GUILayout.Space(4);
        distribution = (Distribution)GUILayout.Toolbar((int)distribution, DistributionLabels);
        sizes = (SizeMode)GUILayout.Toolbar((int)sizes, SizeLabels);
        GUILayout.BeginHorizontal();
        moving = GUILayout.Toggle(moving, " En mouvement");
        if (GUILayout.Button("Nouvelle graine")) seed++;
        GUILayout.EndHorizontal();
        showCollisionLinks = GUILayout.Toggle(showCollisionLinks, " Relier les objets en collision");

        Section("Requête à la souris");
        queryMode = (QueryMode)GUILayout.Toolbar((int)queryMode, QueryLabels);
        if (queryMode == QueryMode.KNearest)
        {
            GUILayout.Label("k = " + k, labelStyle);
            k = Mathf.RoundToInt(GUILayout.HorizontalSlider(k, 1, 50));
        }
        else if (queryMode != QueryMode.None)
        {
            GUILayout.Label("Taille de la zone", labelStyle);
            querySize = GUILayout.HorizontalSlider(querySize, 0.01f, 0.3f);
        }
        showTested = GUILayout.Toggle(showTested, " Montrer les objets examinés");

        Section("Mesures (" + IndexCatalog.Names[algorithm] + ")");
        Stat("Images par seconde", $"{fps:0}");
        Stat("Construction", $"{buildMs:0.00} ms");
        Stat("Mise à jour", moving ? $"{updateMs:0.00} ms" : "à l'arrêt");
        Stat("Collisions", $"{pairsMs:0.00} ms · {pairs.Count:N0} paires");
        Stat("Mémoire", $"{index.MemoryBytes() / 1024f:0.0} Ko");
        if (queryMode != QueryMode.None)
        {
            Stat("Requête", $"{queryMs * 1000f:0.0} µs · {queryResults.Count} résultats");
            // Part des objets examinés : la force brute examine tout, une bonne structure presque rien
            float share = scene.Count > 0 ? (float)queryTests / scene.Count : 0f;
            Stat("Objets examinés", $"{queryTests:N0} sur {scene.Count:N0} ({share * 100f:0.#} %)");
            Rect r = GUILayoutUtility.GetRect(10, 6, GUILayout.ExpandWidth(true));
            FillRect(r, new Color(1f, 1f, 1f, 0.08f));
            FillRect(new Rect(r.x, r.y, Mathf.Max(2f, r.width * Mathf.Clamp01(share)), r.height), TestedColor);
        }

        Section("Légende");
        Legend(CollidingColor, "en collision");
        Legend(QueriedColor, "trouvé par la requête");
        Legend(TestedColor, "examiné par l'algorithme");

        GUILayout.Space(6);
        if (algorithm == 0 && objectCount > 8000)
            GUILayout.Label("Force brute + beaucoup d'objets = lent. C'est normal, c'est O(n²) !", smallStyle);
        GUILayout.Label("Molette : zoom · Clic droit : déplacer la vue", smallStyle);
    }

    void DrawComparison()
    {
        GUILayout.Label("Comparaison en direct", titleStyle);
        GUILayout.Label("Tous les algorithmes sur cette même scène, mesurés chaque seconde.", smallStyle);
        if (!comparer.HasResults) return;

        AlgorithmComparer.Result[] results = comparer.Results;

        Section("Reconstruction / mise à jour");
        double[] rebuild = new double[results.Length];
        for (int i = 0; i < results.Length; i++) rebuild[i] = results[i].RebuildMs;
        LogBars(results, rebuild, v => v < 0.001 ? "rien à faire" : $"{v:0.00} ms");

        Section("Trouver toutes les collisions");
        double[] times = new double[results.Length];
        for (int i = 0; i < results.Length; i++) times[i] = results[i].PairsMs;
        LogBars(results, times, v => double.IsNaN(v) ? "trop lent" : $"{v:0.00} ms");

        Section("Tests d'intersection (collisions)");
        double[] tests = new double[results.Length];
        for (int i = 0; i < results.Length; i++) tests[i] = results[i].PairsTests;
        LogBars(results, tests, v => $"{v:N0}");

        // Le gain par rapport à la force brute (le nombre de tests est toujours connu)
        GUILayout.Space(6);
        double bruteTests = results[0].PairsTests;
        for (int i = 1; i < results.Length; i++)
            if (results[i].PairsTests > 0)
                GUILayout.Label($"{results[i].Name} : {bruteTests / results[i].PairsTests:N0} fois moins de tests que la force brute", labelStyle);

        GUILayout.Space(6);
        if (results[0].PairsTestsComputed)
            GUILayout.Label($"Force brute : collisions non mesurées au-delà de {AlgorithmComparer.BruteForcePairsMaxN:N0} objets " +
                            "(l'image se figerait) ; ses tests sont calculés : n(n-1)/2.", smallStyle);
        GUILayout.Label("Échelle logarithmique : chaque trait vertical = ×10.", smallStyle);
        GUILayout.Label("Dans l'éditeur Unity, le code est moins optimisé : les vrais chiffres sont ceux du banc .NET.", smallStyle);
    }

    /// <summary>
    /// Une barre par algorithme, sur une échelle logarithmique : sinon la force brute écraserait tout
    /// (elle peut être 1000 fois plus lente) et on ne pourrait pas comparer les autres entre eux.
    /// </summary>
    void LogBars(AlgorithmComparer.Result[] results, double[] values, Func<double, string> format)
    {
        double min = double.MaxValue, max = 0;
        foreach (double v in values)
            if (v > 0 && !double.IsNaN(v)) { min = Math.Min(min, v); max = Math.Max(max, v); }
        double lo = max > 0 ? Math.Floor(Math.Log10(min)) : 0;
        double hi = max > 0 ? Math.Ceiling(Math.Log10(max)) : 1;
        if (hi <= lo) hi = lo + 1;

        for (int i = 0; i < results.Length; i++)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(results[i].Name, labelStyle, GUILayout.Width(88));
            Rect r = GUILayoutUtility.GetRect(100, 16, GUILayout.ExpandWidth(true));
            r.y += 2; r.height -= 4;

            FillRect(r, new Color(1f, 1f, 1f, 0.05f));
            for (double d = lo + 1; d < hi; d++) // graduations : une par puissance de 10
                FillRect(new Rect(r.x + r.width * (float)((d - lo) / (hi - lo)), r.y, 1, r.height), new Color(1f, 1f, 1f, 0.15f));

            double v = values[i];
            if (v > 0 && !double.IsNaN(v))
            {
                float f = Mathf.Clamp01((float)((Math.Log10(v) - lo) / (hi - lo)));
                FillRect(new Rect(r.x, r.y, Mathf.Max(3f, r.width * f), r.height), AlgoColors.For(i));
            }
            GUILayout.Label(format(v), valueStyle, GUILayout.Width(84));
            GUILayout.EndHorizontal();
        }
    }

    // ------------------------------------------------------------------
    // Petits outils d'interface
    // ------------------------------------------------------------------

    void EnsureStyles()
    {
        if (panelStyle != null) return;

        var background = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        background.SetPixel(0, 0, new Color(0.06f, 0.07f, 0.09f, 0.92f));
        background.Apply();

        panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 12) };
        panelStyle.normal.background = background;

        titleStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 16 };
        titleStyle.normal.textColor = Color.white;
        headerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 12 };
        headerStyle.normal.textColor = new Color(0.60f, 0.72f, 0.90f);
        labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12 };
        labelStyle.normal.textColor = new Color(0.85f, 0.87f, 0.90f);
        valueStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleRight };
        smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
        smallStyle.normal.textColor = new Color(0.60f, 0.63f, 0.68f);
    }

    void Section(string title)
    {
        GUILayout.Space(8);
        GUILayout.Label(title.ToUpperInvariant(), headerStyle);
    }

    void Stat(string name, string value)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(name, labelStyle, GUILayout.Width(120));
        GUILayout.Label(value, valueStyle);
        GUILayout.EndHorizontal();
    }

    void Legend(Color color, string text)
    {
        GUILayout.BeginHorizontal();
        Rect r = GUILayoutUtility.GetRect(14, 18, GUILayout.Width(14));
        FillRect(new Rect(r.x, r.y + 4, 10, 10), color);
        GUILayout.Label(text, labelStyle);
        GUILayout.EndHorizontal();
    }

    static void FillRect(Rect r, Color c)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color previous = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    bool MouseOverPanel()
    {
        Vector3 m = Input.mousePosition;
        // IMGUI compte les y depuis le haut de l'écran, Input depuis le bas
        var p = new Vector2(m.x, Screen.height - m.y);
        return leftPanelRect.Contains(p) || rightPanelRect.Contains(p);
    }
}
