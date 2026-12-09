using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Records one person's heartbeat at a time into its own CSV file:
///     [persistentDataPath]/HeartbeatRecordings/Name_yyyyMMdd_HHmmss.csv
/// Columns: time_ms,raw,bpm,ibi_ms,beat
///
/// Also appends a summary row per session to sessions.csv in the same folder:
///     participant,file,started,duration_s,beats,avg_bpm
///
/// Includes a simple on-screen panel (name field + Start/Stop) for the proof of concept.
/// </summary>
public class HeartbeatRecorder : MonoBehaviour
{
    public ArduinoReader reader;
    public string folderName = "HeartbeatRecordings";
    public bool showDebugUI = true;

    public string participantName = "";
    public bool IsRecording { get; private set; }
    public string LastSavedFile { get; private set; }
    public string RecordingsFolder => Path.Combine(Application.persistentDataPath, folderName);

    /// <summary>Fires with the CSV path when a recording is finished.</summary>
    public event Action<string> OnRecordingSaved;

    StreamWriter writer;
    string currentFile;
    string currentName;
    DateTime startedAt;
    long startMs = -1;
    long lastMs = -1;
    long timeOffset;   // keeps time increasing if the Arduino resets mid-recording
    long elapsedMs;
    int beatCount;
    long bpmSum;
    int bpmSamples;

    void OnEnable()
    {
        if (reader == null) reader = FindObjectOfType<ArduinoReader>();
        if (reader != null) reader.OnSample += HandleSample;
    }

    void OnDisable()
    {
        if (reader != null) reader.OnSample -= HandleSample;
        StopRecording();
    }

    public void StartRecording(string name)
    {
        if (IsRecording) StopRecording();

        currentName = Sanitize(name);
        startedAt = DateTime.Now;
        Directory.CreateDirectory(RecordingsFolder);
        currentFile = Path.Combine(RecordingsFolder, $"{currentName}_{startedAt:yyyyMMdd_HHmmss}.csv");

        writer = new StreamWriter(currentFile, false, Encoding.UTF8);
        writer.WriteLine("time_ms,raw,bpm,ibi_ms,beat");

        startMs = -1;
        lastMs = -1;
        timeOffset = 0;
        elapsedMs = 0;
        beatCount = 0;
        bpmSum = 0;
        bpmSamples = 0;
        IsRecording = true;
        Debug.Log($"Recording {currentName} -> {currentFile}");
    }

    public void StopRecording()
    {
        if (!IsRecording) return;
        IsRecording = false;

        writer.Flush();
        writer.Close();
        writer = null;

        float avgBpm = bpmSamples > 0 ? (float)bpmSum / bpmSamples : 0f;
        AppendSessionIndex(avgBpm);

        LastSavedFile = currentFile;
        Debug.Log($"Saved {currentFile} ({elapsedMs / 1000f:F1}s, {beatCount} beats, avg {avgBpm:F0} bpm)");
        OnRecordingSaved?.Invoke(currentFile);
    }

    void HandleSample(HeartSample s)
    {
        if (!IsRecording) return;

        if (startMs < 0) startMs = s.arduinoMs;
        if (lastMs >= 0 && s.arduinoMs < lastMs) // Arduino restarted: continue the timeline
        {
            timeOffset = elapsedMs + 20;
            startMs = s.arduinoMs;
        }
        lastMs = s.arduinoMs;

        elapsedMs = s.arduinoMs - startMs + timeOffset;
        writer.WriteLine($"{elapsedMs},{s.raw},{s.bpm},{s.ibi},{(s.beat ? 1 : 0)}");

        if (s.beat) beatCount++;
        if (s.bpm > 0) { bpmSum += s.bpm; bpmSamples++; }
    }

    void AppendSessionIndex(float avgBpm)
    {
        string indexPath = Path.Combine(RecordingsFolder, "sessions.csv");
        bool isNew = !File.Exists(indexPath);
        using (var w = new StreamWriter(indexPath, true, Encoding.UTF8))
        {
            if (isNew) w.WriteLine("participant,file,started,duration_s,beats,avg_bpm");
            w.WriteLine(string.Join(",",
                currentName,
                Path.GetFileName(currentFile),
                startedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                (elapsedMs / 1000f).ToString("F1", CultureInfo.InvariantCulture),
                beatCount,
                avgBpm.ToString("F1", CultureInfo.InvariantCulture)));
        }
    }

    static string Sanitize(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "anonymous";
        var sb = new StringBuilder();
        foreach (char c in name.Trim())
            sb.Append(char.IsLetterOrDigit(c) || c == '-' ? c : '_');
        return sb.ToString();
    }

    // ---------- Quick proof-of-concept UI ----------
    void OnGUI()
    {
        if (!showDebugUI) return;

        GUILayout.BeginArea(new Rect(10, 10, 320, 230), GUI.skin.box);
        GUILayout.Label(reader != null && reader.IsConnected
            ? $"Arduino connected   BPM: {reader.Latest.bpm}   raw: {reader.Latest.raw}"
            : "Arduino NOT connected (check port name)");

        GUI.enabled = !IsRecording;
        GUILayout.Label("Participant name:");
        participantName = GUILayout.TextField(participantName, 40);
        GUI.enabled = true;

        if (!IsRecording)
        {
            if (GUILayout.Button("Start recording", GUILayout.Height(32)))
                StartRecording(participantName);
        }
        else
        {
            GUILayout.Label($"REC  {elapsedMs / 1000f:F1}s   beats: {beatCount}");
            if (GUILayout.Button("Stop & save", GUILayout.Height(32)))
            {
                StopRecording();
                participantName = "";
            }
        }

        if (!string.IsNullOrEmpty(LastSavedFile))
            GUILayout.Label("Last saved: " + Path.GetFileName(LastSavedFile));
        if (GUILayout.Button("Open recordings folder"))
        {
            Directory.CreateDirectory(RecordingsFolder);
            Application.OpenURL("file://" + RecordingsFolder);
        }
        GUILayout.EndArea();
    }
}