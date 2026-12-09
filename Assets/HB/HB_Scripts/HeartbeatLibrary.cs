using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>A saved heartbeat loaded back from CSV.</summary>
public class HeartbeatRecording
{
    public string participant;
    public string filePath;
    public List<HeartSample> samples = new List<HeartSample>(); // arduinoMs = time since recording start

    public float DurationSeconds => samples.Count > 0 ? samples[samples.Count - 1].arduinoMs / 1000f : 0f;
    public int BeatCount => samples.Count(s => s.beat);
    public float AverageBpm
    {
        get
        {
            var valid = samples.Where(s => s.bpm > 0).ToList();
            return valid.Count > 0 ? (float)valid.Average(s => s.bpm) : 0f;
        }
    }
    /// <summary>Times (seconds) of every beat — handy for driving visuals on playback.</summary>
    public List<float> BeatTimes => samples.Where(s => s.beat).Select(s => s.arduinoMs / 1000f).ToList();
}

/// <summary>
/// Loads saved recordings so visuals can replay one person or combine many.
///   var all = HeartbeatLibrary.LoadAll();
/// </summary>
public static class HeartbeatLibrary
{
    public static string DefaultFolder => Path.Combine(Application.persistentDataPath, "HeartbeatRecordings");

    public static List<HeartbeatRecording> LoadAll(string folder = null)
    {
        folder = folder ?? DefaultFolder;
        var list = new List<HeartbeatRecording>();
        if (!Directory.Exists(folder)) return list;

        foreach (string path in Directory.GetFiles(folder, "*.csv").OrderBy(p => p))
        {
            if (Path.GetFileName(path) == "sessions.csv") continue;
            var rec = Load(path);
            if (rec != null && rec.samples.Count > 0) list.Add(rec);
        }
        return list;
    }

    public static HeartbeatRecording Load(string path)
    {
        if (!File.Exists(path)) return null;

        var rec = new HeartbeatRecording { filePath = path, participant = ParticipantFromFileName(path) };
        foreach (string line in File.ReadLines(path).Skip(1)) // skip header
        {
            string[] p = line.Split(',');
            if (p.Length < 5) continue;
            if (long.TryParse(p[0], out long t) && int.TryParse(p[1], out int raw) &&
                int.TryParse(p[2], out int bpm) && int.TryParse(p[3], out int ibi) &&
                int.TryParse(p[4], out int beat))
            {
                rec.samples.Add(new HeartSample { arduinoMs = t, raw = raw, bpm = bpm, ibi = ibi, beat = beat == 1 });
            }
        }
        return rec;
    }

    // "Stella_Smith_20261208_143000.csv" -> "Stella_Smith"
    static string ParticipantFromFileName(string path)
    {
        string[] parts = Path.GetFileNameWithoutExtension(path).Split('_');
        return parts.Length > 2 ? string.Join("_", parts.Take(parts.Length - 2)) : parts[0];
    }
}