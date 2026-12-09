using System.Collections.Generic;
using UnityEngine;

public class Ripples : MonoBehaviour
{
    [Header("Live heartbeat")]
    public ArduinoReader reader;
    public Color calmColor = new Color(0.3f, 0.65f, 1f);
    public Color fastColor = new Color(1f, 0.3f, 0.35f);
    public int calmBpm = 60;
    public int fastBpm = 110;

    [Header("Water (optional)")]
    public WaterTexture water;          // assign to make beats disturb a real water surface
    public float dropStrength = 1.5f;   // how hard each beat hits the water
    public bool drawRings = true;       // the outline rings; turn off when using water

    [Header("Glow lights")]
    public bool useLights = true;       // a colored light per person that flashes on their beat
    public float lightHeight = 0.8f;
    public float lightRange = 4f;
    public float lightFlash = 4f;       // intensity on a beat
    public float lightIdle = 0.3f;      // intensity between beats
    public float lightFade = 3f;

    [Header("Ripple look")]
    public float speed = 1.5f;          // how fast rings expand (units per second)
    public float lifetime = 3f;         // seconds until a ring fades out
    public float startWidth = 0.08f;
    public int echoRings = 2;           // extra rings after the main one, like real water
    public float echoDelay = 0.15f;
    public int segments = 64;           // smoothness of each circle
    public Material lineMaterial;       // optional; leave empty for a default

    [Header("Saved heartbeats")]
    public bool showOthers = true;
    public int maxOthers = 8;           // most recent recordings shown
    public float othersRadius = 3f;     // distance of other people's spots from the center
    [Range(0f, 1f)] public float othersStrength = 0.6f; // dimmer than the live heartbeat
    public bool showControls = true;

    class Ripple
    {
        public LineRenderer line;
        public Vector3 center;
        public Color color;
        public float strength;
        public float age;
    }

    class Pending
    {
        public float time;
        public Vector3 center;
        public Color color;
        public float strength;
    }

    class Source
    {
        public string name;
        public Vector3 position;
        public Color color;
        public List<float> beats;
        public float duration;
        public float t;
        public int next;
        public Light light;
    }

    Light liveLight;

    readonly List<Ripple> active = new List<Ripple>();
    readonly Stack<LineRenderer> unused = new Stack<LineRenderer>();
    readonly List<Pending> pending = new List<Pending>();
    readonly List<Source> others = new List<Source>();
    HeartbeatRecorder recorder;

    void Start()
    {
        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));

        if (reader == null) reader = FindFirstObjectByType<ArduinoReader>();
        if (reader != null) reader.OnBeat += OnLiveBeat;
        else Debug.LogWarning("RipplePool: no ArduinoReader in the scene.");

        recorder = FindFirstObjectByType<HeartbeatRecorder>();
        if (recorder != null) recorder.OnRecordingSaved += OnRecordingSaved;

        LoadOthers();
    }

    void OnDestroy()
    {
        if (reader != null) reader.OnBeat -= OnLiveBeat;
        if (recorder != null) recorder.OnRecordingSaved -= OnRecordingSaved;
    }

    // ---------- Beat sources ----------

    void OnLiveBeat(HeartSample s)
    {
        float k = Mathf.InverseLerp(calmBpm, fastBpm, s.bpm);
        Color c = Color.Lerp(calmColor, fastColor, k);
        if (useLights && liveLight == null) liveLight = CreateLight(Vector3.zero, c, "Live light");
        Drop(Vector3.zero, c, 1f, liveLight);
    }

    void OnRecordingSaved(string path) => LoadOthers();

    public void LoadOthers()
    {
        foreach (Source old in others)
            if (old.light != null) Destroy(old.light.gameObject);
        others.Clear();
        List<HeartbeatRecording> recs = HeartbeatLibrary.LoadAll();
        int start = Mathf.Max(0, recs.Count - maxOthers);
        int n = recs.Count - start;

        for (int i = 0; i < n; i++)
        {
            HeartbeatRecording rec = recs[start + i];
            List<float> beats = rec.BeatTimes;
            if (beats.Count == 0) continue;

            float angle = (float)i / n * Mathf.PI * 2f + Mathf.PI / 2f;
            var src = new Source
            {
                name = rec.participant,
                position = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * othersRadius,
                color = Color.HSVToRGB((float)i / n, 0.55f, 1f),
                beats = beats,
                duration = Mathf.Max(rec.DurationSeconds, beats[beats.Count - 1] + 0.5f)
            };
            if (useLights) src.light = CreateLight(src.position, src.color, rec.participant + " light");
            others.Add(src);
        }
        Debug.Log($"RipplePool: loaded {others.Count} saved heartbeats");
    }

    void UpdateOthers(float dt)
    {
        foreach (Source src in others)
            if (src.light != null) src.light.enabled = showOthers;
        if (!showOthers) return;
        foreach (Source src in others)
        {
            src.t += dt;
            while (src.next < src.beats.Count && src.t >= src.beats[src.next])
            {
                Drop(src.position, src.color, othersStrength, src.light);
                src.next++;
            }
            if (src.t >= src.duration) // loop the recording
            {
                src.t -= src.duration;
                src.next = 0;
            }
        }
    }

    public void Drop(Vector3 center, Color color, float strength, Light glow = null)
    {
        if (water != null) water.Drop(new Vector2(center.x, center.y), strength * dropStrength);
        if (glow != null)
        {
            glow.color = color;
            glow.intensity = lightFlash * strength;
        }
        if (!drawRings) return;

        for (int i = 0; i <= echoRings; i++)
        {
            pending.Add(new Pending
            {
                time = Time.time + i * echoDelay,
                center = center,
                color = color,
                strength = strength * (1f - i * 0.35f)
            });
        }
    }

    void Update()
    {
        UpdateOthers(Time.deltaTime);

        // lights fade back down between beats
        float fade = Time.deltaTime * lightFade;
        if (liveLight != null) liveLight.intensity = Mathf.Lerp(liveLight.intensity, lightIdle, fade);
        foreach (Source src in others)
            if (src.light != null) src.light.intensity = Mathf.Lerp(src.light.intensity, lightIdle * othersStrength, fade);

        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (Time.time < pending[i].time) continue;
            Spawn(pending[i]);
            pending.RemoveAt(i);
        }

        for (int i = active.Count - 1; i >= 0; i--)
        {
            Ripple r = active[i];
            r.age += Time.deltaTime;
            float life = r.age / lifetime;

            if (life >= 1f)
            {
                r.line.enabled = false;
                unused.Push(r.line);
                active.RemoveAt(i);
                continue;
            }

            float radius = r.age * speed;
            Color c = r.color;
            c.a = (1f - life) * r.strength;
            r.line.startColor = c;
            r.line.endColor = c;
            r.line.widthMultiplier = startWidth * (1f - life * 0.7f);

            for (int s = 0; s < segments; s++)
            {
                float a = (float)s / segments * Mathf.PI * 2f;
                r.line.SetPosition(s, r.center + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius);
            }
        }
    }

    void Spawn(Pending p)
    {
        if (p.strength <= 0f) return;
        LineRenderer line = unused.Count > 0 ? unused.Pop() : CreateLine();
        line.positionCount = segments;
        line.enabled = true;
        active.Add(new Ripple { line = line, center = p.center, color = p.color, strength = p.strength });
    }

    Light CreateLight(Vector3 center, Color color, string label)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.transform.position = water != null
            ? water.transform.TransformPoint(new Vector3(center.x, lightHeight, center.y))
            : transform.TransformPoint(center + Vector3.back * lightHeight);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = lightRange;
        l.intensity = lightIdle;
        l.shadows = LightShadows.None;
        return l;
    }

    LineRenderer CreateLine()
    {
        var go = new GameObject("Ripple");
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.material = lineMaterial;
        line.numCapVertices = 0;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }


    void OnGUI()
    {
        if (!showControls) return;
        GUILayout.BeginArea(new Rect(Screen.width - 210, 10, 200, 90), GUI.skin.box);
        showOthers = GUILayout.Toggle(showOthers, $" Show others ({others.Count})");
        if (GUILayout.Button("Reload saved heartbeats")) LoadOthers();
        GUILayout.EndArea();
    }
}
