using Spatial;
using UnityEngine;

/// <summary>
/// Caméra 2D vue de dessus.
///   Molette : zoom (vers la souris)
///   Clic droit ou clic molette maintenu : déplacer la vue
/// </summary>
public class CameraController2D : MonoBehaviour
{
    Camera cam;
    Vector3 lastMouse;

    public Camera Cam => cam;

    /// <summary>Mis à vrai quand la souris est sur le panneau de contrôle (on ne zoome pas alors).</summary>
    public bool InputBlocked { get; set; }

    void Awake()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.08f, 0.10f);
    }

    /// <summary>Cadre la caméra pour voir tout le monde.</summary>
    public void Frame(Aabb world)
    {
        cam.transform.position = new Vector3(world.Center.X, world.Center.Y, -10f);
        cam.transform.rotation = Quaternion.identity;
        float halfHeight = world.Height * 0.5f;
        float halfWidthAsHeight = world.Width * 0.5f / cam.aspect;
        cam.orthographicSize = Mathf.Max(halfHeight, halfWidthAsHeight) * 1.08f;
    }

    public Vector2 MouseWorld()
    {
        Vector3 p = cam.ScreenToWorldPoint(Input.mousePosition);
        return new Vector2(p.x, p.y);
    }

    /// <summary>Taille d'un pixel écran en unités du monde (utile pour garder les petits objets visibles).</summary>
    public float WorldUnitsPerPixel => 2f * cam.orthographicSize / Mathf.Max(1, Screen.height);

    void Update()
    {
        // Zoom vers la souris : le point sous la souris reste au même endroit
        float scroll = Input.mouseScrollDelta.y;
        if (scroll != 0f && !InputBlocked)
        {
            Vector2 before = MouseWorld();
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * Mathf.Pow(0.9f, scroll), 0.5f, 1e6f);
            Vector2 after = MouseWorld();
            cam.transform.position += (Vector3)(before - after);
        }

        // Déplacement de la vue
        if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            lastMouse = Input.mousePosition;
        if (Input.GetMouseButton(1) || Input.GetMouseButton(2))
        {
            Vector3 a = cam.ScreenToWorldPoint(lastMouse);
            Vector3 b = cam.ScreenToWorldPoint(Input.mousePosition);
            cam.transform.position += a - b;
            lastMouse = Input.mousePosition;
        }
    }
}
