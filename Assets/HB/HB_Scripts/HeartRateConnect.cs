using UnityEngine;
using System.IO.Ports; // 1. Crucial for serial communication

public class ArduinoReceiver : MonoBehaviour
{
    // 2. Change "COM3" to match the port your Arduino uses in the IDE
    SerialPort dataStream = new SerialPort("COM5", 9600);
    string receivedData;

    void Start()
    {
        // 3. Open the connection and set a short timeout to prevent game freezes
        dataStream.Open();
        dataStream.ReadTimeout = 16; // Roughly 1 frame at 60fps
    }

    void Update()
    {
        // 4. Safely read data inside a try-catch block to handle frame pacing mismatches
        if (dataStream.IsOpen)
        {
            try
            {
                receivedData = dataStream.ReadLine();
                Debug.Log("Arduino Data: " + receivedData);

                // Optional: If you are sending integers/floats, parse it here:
                // float value = float.Parse(receivedData);
            }
            catch (System.TimeoutException)
            {
                // Timeout is expected if Arduino hasn't sent data during this specific frame
            }
        }
    }

    // 5. Always close the port when quitting the game so the COM port isn't locked up
    void OnApplicationQuit()
    {
        if (dataStream != null && dataStream.IsOpen)
        {
            dataStream.Close();
        }
    }
}



//using UnityEngine;
//using System.Collections.Generic;

//public class HeartRateConnect : MonoBehaviour
//{
//    public int threshold = 550;
//    public float bpm = 0;

//    float lastBeatTime;
//    bool aboveThreshold;
//    List<int> vals = new List<int>();

//    public LineRenderer line;
//    public int maxPts = 200;
//    public float graphWidth = 40f;
//    public float graphHeight = 4f;

//    void OnMessageArrived(string message)
//    {
//        Debug.Log("raw: " + message);
//        if (!int.TryParse(message, out int value))
//        {
//            return;
//        }

//        if (value > threshold && !aboveThreshold)
//        {
//            aboveThreshold = true;
//            float now = Time.time;
//            float interval = now - lastBeatTime;
//            if (lastBeatTime > 0 && interval > 0.3f && interval < 2f)
//            {
//                bpm = 60f / interval;
//                Debug.Log("BPM: " + bpm.ToString("F0"));
//            }
//            lastBeatTime = now;
//        } else if (value < threshold - 30)
//        {
//            aboveThreshold = false;
//        }
//        UpdateGraph(value);

//    }

//    // Start is called once before the first execution of Update after the MonoBehaviour is created
//    void OnConnectionEvent(bool success)
//    {
//        if (success)
//        {
//            Debug.Log("Serial connected");
//        } else
//        {
//            Debug.Log("Serial not connected");
//        }
//    }

//    void UpdateGraph(int value)
//    {
//        if (line == null) return;

//        vals.Add(value);
//        if (vals.Count > maxPts) vals.RemoveAt(0);

//        line.positionCount = vals.Count;
//        for (int i = 0; i < vals.Count; i++)
//        {
//            float x = (float)i / (maxPts - 1) * graphWidth;
//            float y = vals[i] / 1023f * graphHeight;
//            line.SetPosition(i, new Vector3(x, y, 0));
//        }
//    }
//}
