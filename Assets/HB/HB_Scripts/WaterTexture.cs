using UnityEngine;

/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class WaterTexture : MonoBehaviour
{
    [Header("Size")]
    public float size = 10f;            // width/depth in units
    [Range(32, 200)] public int resolution = 128; // grid cells per side (higher = smoother, slower)

    [Header("Waves")]
    public float stepsPerSecond = 60f;  // wave speed: higher = ripples travel faster
    [Range(0.9f, 0.999f)] public float damping = 0.985f; // lower = ripples die out sooner
    public float heightScale = 0.3f;    // how tall waves look
    public float dropRadius = 3f;       // size of a drop, in grid cells

    float[] current;
    float[] previous;
    Vector3[] vertices;
    Mesh mesh;
    int n;              // vertices per side
    float accumulator;

    void Awake()
    {
        n = resolution + 1;
        current = new float[n * n];
        previous = new float[n * n];
        BuildMesh();
        EnsureMaterial();
    }

    /// <summary>Disturb the water at a position in local X/Z (as x, y of the Vector2).</summary>
    public void Drop(Vector2 localPos, float strength)
    {
        float cell = size / resolution;
        float cx = (localPos.x + size / 2f) / cell;
        float cz = (localPos.y + size / 2f) / cell;
        int r = Mathf.CeilToInt(dropRadius);

        for (int z = (int)cz - r; z <= (int)cz + r; z++)
            for (int x = (int)cx - r; x <= (int)cx + r; x++)
            {
                if (x <= 0 || z <= 0 || x >= n - 1 || z >= n - 1) continue;
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) / dropRadius;
                if (d > 1f) continue;
                current[z * n + x] -= strength * (0.5f + 0.5f * Mathf.Cos(d * Mathf.PI)); // smooth dent
            }
    }

    void Update()
    {
        accumulator += Time.deltaTime * stepsPerSecond;
        int steps = Mathf.Min((int)accumulator, 8);
        accumulator -= (int)accumulator;
        for (int i = 0; i < steps; i++) Step();

        for (int i = 0; i < vertices.Length; i++)
            vertices[i].y = current[i] * heightScale;
        mesh.vertices = vertices;
        mesh.RecalculateNormals();
    }

    // Classic 2D wave simulation: each point moves toward the average of its neighbors,
    // keeping momentum from its last height. Edges stay at 0, so waves reflect off them.
    void Step()
    {
        for (int z = 1; z < n - 1; z++)
            for (int x = 1; x < n - 1; x++)
            {
                int i = z * n + x;
                float next = (current[i - 1] + current[i + 1] + current[i - n] + current[i + n]) * 0.5f - previous[i];
                previous[i] = next * damping;
            }
        float[] t = current; current = previous; previous = t;
    }

    void BuildMesh()
    {
        vertices = new Vector3[n * n];
        var uvs = new Vector2[n * n];
        float cell = size / resolution;
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                vertices[z * n + x] = new Vector3(x * cell - size / 2f, 0f, z * cell - size / 2f);
                uvs[z * n + x] = new Vector2((float)x / resolution, (float)z / resolution);
            }

        var tris = new int[resolution * resolution * 6];
        int t = 0;
        for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
            {
                int i = z * n + x;
                tris[t++] = i; tris[t++] = i + n; tris[t++] = i + 1;
                tris[t++] = i + 1; tris[t++] = i + n; tris[t++] = i + n + 1;
            }

        mesh = new Mesh { name = "Water" };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 4f, size));
        GetComponent<MeshFilter>().mesh = mesh;
    }

    // If no material is assigned, make a dark glossy one that works in Built-in or URP.
    void EnsureMaterial()
    {
        var mr = GetComponent<MeshRenderer>();
        if (mr.sharedMaterial != null && mr.sharedMaterial.name != "Default-Material") return;

        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        var m = new Material(s);
        Color water = new Color(0.02f, 0.06f, 0.12f);
        m.SetColor("_BaseColor", water);
        m.SetColor("_Color", water);
        m.SetFloat("_Smoothness", 0.92f);
        m.SetFloat("_Glossiness", 0.92f);
        m.SetFloat("_Metallic", 0.3f);
        mr.sharedMaterial = m;
    }
}
