using UnityEngine;
using System.Collections.Generic;

public class HeartRateConnect : MonoBehaviour
{

    public int threshold = 550;
    public float bpm = 0;

    float lastBeatTime;
    bool aboveThreshold;
    List<int> vals = new List<int>();

    public LineRenderer line;
    public int maxPts = 200;
    public float graphWidth = 40f;
    public float graphHeight = 4f;

    void OnMessageArrived(string message)
    {
        Debug.Log("raw: " + message);
        if (!int.TryParse(message, out int value))
        {
            return;
        }

        if (value > threshold && !aboveThreshold)
        {
            aboveThreshold = true;
            float now = Time.time;
            float interval = now - lastBeatTime;
            if (lastBeatTime > 0 && interval > 0.3f && interval < 2f)
            {
                bpm = 60f / interval;
                Debug.Log("BPM: " + bpm.ToString("F0"));


            }
            lastBeatTime = now;
        } else if (value < threshold - 30)
        {
            aboveThreshold = false;
        }
        UpdateGraph(value);

    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void OnConnectionEvent(bool success)
    {
        if (success)
        {
            Debug.Log("Serial connected");
        } else
        {
            Debug.Log("Serial not connected");
        }
    }

    void UpdateGraph(int value)
    {
        if (line == null) return;

        vals.Add(value);
        if (vals.Count > maxPts) vals.RemoveAt(0);

        line.positionCount = vals.Count;
        for (int i = 0; i < vals.Count; i++)
        {
            float x = (float)i / (maxPts - 1) * graphWidth;
            float y = vals[i] / 1023f * graphHeight;
            line.SetPosition(i, new Vector3(x, y, 0));
        }
    }
}
