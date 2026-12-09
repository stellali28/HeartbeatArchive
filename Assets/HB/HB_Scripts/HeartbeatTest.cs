using UnityEngine;

public class HeartbeatTest : MonoBehaviour
{
    public ArduinoReader reader;
    public float pulseSize = 1.5f;
    public float shrinkSpeed = 4f;

    Vector3 baseScale;

    void Start()
    {
        baseScale = transform.localScale;
        if (reader == null) reader = FindFirstObjectByType<ArduinoReader>();
        reader.OnBeat += s => transform.localScale = baseScale * pulseSize;
    }

    void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale, Time.deltaTime * shrinkSpeed);
    }
}