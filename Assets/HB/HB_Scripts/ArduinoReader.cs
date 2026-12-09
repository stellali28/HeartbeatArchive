using System;
using System.Collections.Concurrent;
using System.IO.Ports;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>One sample streamed from the Arduino.</summary>
[Serializable]
public struct HeartSample
{
    public long arduinoMs; // Arduino millis() timestamp
    public int raw;        // raw sensor value (waveform)
    public int bpm;        // beats per minute, 0 = no signal
    public int ibi;        // inter-beat interval in ms
    public bool beat;      // true on the sample where a beat happened
}

/// <summary>
/// Reads "millis,raw,bpm,ibi,beat" lines from the Arduino and raises events on the main thread.
///
/// Two ways to get the data:
///   useUdpBridge = false : Unity opens the COM port directly.
///   useUdpBridge = true  : run serial_to_udp.py first. Python reads the COM port and
///                          forwards each line to Unity over UDP (port 5005).
///                          Use this if Unity says "A device attached to the system is not functioning".
/// </summary>
public class ArduinoReader : MonoBehaviour
{
    [Header("Connection")]
    public bool useUdpBridge = true;
    public string portName = "COM5";
    public int baudRate = 9600;
    public int udpPort = 5005;
    public bool connectOnStart = true;
    public bool logPortsOnStart = true;

    /// <summary>Fires for every sample.</summary>
    public event Action<HeartSample> OnSample;
    /// <summary>Fires only on samples where a beat was detected.</summary>
    public event Action<HeartSample> OnBeat;

    public HeartSample Latest { get; private set; }
    public bool IsConnected => (port != null && port.IsOpen) || (udp != null && receivedAnything);

    SerialPort port;
    UdpClient udp;
    volatile bool receivedAnything;
    Thread readThread;
    volatile bool running;
    readonly ConcurrentQueue<string> lines = new ConcurrentQueue<string>();

    void Start()
    {
        if (logPortsOnStart)
            Debug.Log("Available serial ports: " + string.Join(", ", SerialPort.GetPortNames()));
        if (connectOnStart) Connect();
    }

    public void Connect()
    {
        if (port != null || udp != null) return;
        try
        {
            if (useUdpBridge)
            {
                udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, udpPort));
                udp.Client.ReceiveTimeout = 200;
                running = true;
                readThread = new Thread(UdpLoop) { IsBackground = true };
                readThread.Start();
                Debug.Log($"Listening for the Python bridge on UDP port {udpPort}");
            }
            else
            {
                port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One);
                port.Handshake = Handshake.None;
                port.DtrEnable = true;
                port.RtsEnable = true;
                port.ReadTimeout = 100;
                port.NewLine = "\n";
                port.Open();
                running = true;
                readThread = new Thread(SerialLoop) { IsBackground = true };
                readThread.Start();
                Debug.Log($"Connected to Arduino on {portName}");
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"Could not connect ({(useUdpBridge ? "UDP " + udpPort : portName)}): {e.Message}");
            port = null;
            udp?.Close();
            udp = null;
        }
    }

    public void Disconnect()
    {
        running = false;
        udp?.Close(); // unblocks Receive
        if (readThread != null && readThread.IsAlive) readThread.Join(300);
        readThread = null;
        if (port != null && port.IsOpen) port.Close();
        port = null;
        udp = null;
        receivedAnything = false;
    }

    void SerialLoop()
    {
        while (running)
        {
            try { lines.Enqueue(port.ReadLine()); }
            catch (TimeoutException) { }
            catch (Exception e)
            {
                if (running) Debug.LogWarning("Serial read error: " + e.Message);
                Thread.Sleep(100);
            }
        }
    }

    void UdpLoop()
    {
        var from = new IPEndPoint(IPAddress.Any, 0);
        while (running)
        {
            try
            {
                byte[] data = udp.Receive(ref from);
                receivedAnything = true;
                foreach (string line in Encoding.ASCII.GetString(data).Split('\n'))
                    if (line.Trim().Length > 0) lines.Enqueue(line);
            }
            catch (SocketException) { } // timeout, keep waiting
            catch (ObjectDisposedException) { break; }
            catch (Exception e)
            {
                if (running) Debug.LogWarning("UDP read error: " + e.Message);
                Thread.Sleep(100);
            }
        }
    }

    void Update()
    {
        while (lines.TryDequeue(out string line))
            Parse(line);
    }

    void Parse(string line)
    {
        string[] p = line.Trim().Split(',');
        if (p.Length < 5) return; // partial line or boot noise

        if (!long.TryParse(p[0], out long ms) ||
            !int.TryParse(p[1], out int raw) ||
            !int.TryParse(p[2], out int bpm) ||
            !int.TryParse(p[3], out int ibi) ||
            !int.TryParse(p[4], out int beat))
            return;

        var s = new HeartSample { arduinoMs = ms, raw = raw, bpm = bpm, ibi = ibi, beat = beat == 1 };
        Latest = s;
        OnSample?.Invoke(s);
        if (s.beat) OnBeat?.Invoke(s);
    }

    void OnDisable() => Disconnect();
    void OnApplicationQuit() => Disconnect();
}


//using System;
//using System.Collections.Concurrent;
//using System.IO.Ports;
//using System.Threading;
//using UnityEngine;

///// <summary>One sample streamed from the Arduino.</summary>
//[Serializable]
//public struct HeartSample
//{
//    public long arduinoMs; // Arduino millis() timestamp
//    public int raw;        // raw sensor value (waveform)
//    public int bpm;        // smoothed beats per minute, 0 = no signal
//    public int ibi;        // inter-beat interval in ms
//    public bool beat;      // true on the sample where a beat happened
//}

///// <summary>
///// Reads "millis,raw,bpm,ibi,beat" lines from the Arduino on a background thread
///// and raises events on the main thread.
/////
///// SETUP: Edit > Project Settings > Player > Other Settings >
/////        Api Compatibility Level = ".NET Framework" (System.IO.Ports needs it).
///// Close the Arduino IDE Serial Monitor before pressing Play (only one program can open the port).
///// </summary>
//public class ArduinoReader : MonoBehaviour
//{
//    public string portName = "COM5";
//    public int baudRate = 9600;
//    public bool connectOnStart = true;
//    public bool logPortsOnStart = true;

//    /// <summary>Fires for every sample (~50 per second).</summary>
//    public event Action<HeartSample> OnSample;
//    /// <summary>Fires only on samples where a beat was detected.</summary>
//    public event Action<HeartSample> OnBeat;

//    public HeartSample Latest { get; private set; }
//    public bool IsConnected => port != null && port.IsOpen;

//    SerialPort port;
//    Thread readThread;
//    volatile bool running;
//    readonly ConcurrentQueue<string> lines = new ConcurrentQueue<string>();

//    void Start()
//    {
//        if (logPortsOnStart)
//            Debug.Log("Available serial ports: " + string.Join(", ", SerialPort.GetPortNames()));
//        if (connectOnStart) Connect();
//    }

//    public void Connect()
//    {
//        if (IsConnected) return;
//        try
//        {
//            //port = new SerialPort(portName, baudRate)
//            //{
//            //    ReadTimeout = 100,
//            //    NewLine = "\n",
//            //    DtrEnable = true
//            //};
//            port = new SerialPort(portName, 9600, Parity.None, 8, StopBits.One);
//            port.Handshake = Handshake.None;
//            port.DtrEnable = true;
//            port.RtsEnable = true;
//            port.ReadTimeout = 100;
//            port.Open();
//            running = true;
//            readThread = new Thread(ReadLoop) { IsBackground = true };
//            readThread.Start();
//            Debug.Log($"Connected to Arduino on {portName}");
//        }
//        catch (Exception e)
//        {
//            Debug.LogError($"Could not open {portName}: {e.Message}");
//            port = null;
//        }
//    }

//    public void Disconnect()
//    {
//        running = false;
//        if (readThread != null && readThread.IsAlive) readThread.Join(300);
//        readThread = null;
//        if (port != null && port.IsOpen) port.Close();
//        port = null;
//    }

//    void ReadLoop()
//    {
//        while (running)
//        {
//            try
//            {
//                string line = port.ReadLine();
//                lines.Enqueue(line);
//            }
//            catch (TimeoutException) { }
//            catch (Exception e)
//            {
//                if (running) Debug.LogWarning("Serial read error: " + e.Message);
//                Thread.Sleep(100);
//            }
//        }
//    }

//    void Update()
//    {
//        while (lines.TryDequeue(out string line))
//            Parse(line);
//    }

//    void Parse(string line)
//    {
//        string[] p = line.Trim().Split(',');
//        if (p.Length < 5) return; // partial line or boot noise

//        if (!long.TryParse(p[0], out long ms) ||
//            !int.TryParse(p[1], out int raw) ||
//            !int.TryParse(p[2], out int bpm) ||
//            !int.TryParse(p[3], out int ibi) ||
//            !int.TryParse(p[4], out int beat))
//            return;

//        var s = new HeartSample { arduinoMs = ms, raw = raw, bpm = bpm, ibi = ibi, beat = beat == 1 };
//        Latest = s;
//        OnSample?.Invoke(s);
//        if (s.beat) OnBeat?.Invoke(s);
//    }

//    void OnDisable() => Disconnect();
//    void OnApplicationQuit() => Disconnect();
//}