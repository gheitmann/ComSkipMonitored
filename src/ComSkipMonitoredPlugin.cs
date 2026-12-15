using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using TvControl;
using TvDatabase;
using TvEngine;
using TvEngine.Events;
using TvLibrary.Interfaces;

namespace ComSkipMonitored
{
  /// <summary>
  /// MediaPortal 1.39 clean-room rebuild of "ComSkip Monitored" (johns11, TV Server plugin):
  /// watches the TV Server recording list, queues finished recordings and runs Comskip
  /// (comskip.exe) on them to mark commercials.
  ///
  /// Settings live in the TV Server database (Setting table):
  ///   ComSkipMonitored_Enabled (true), ComSkipMonitored_ScanDatabase (true),
  ///   ComSkipMonitored_ComskipExe (default: ...\MediaPortal TV Server\comskip\comskip.exe),
  ///   ComSkipMonitored_Parameters (""), ComSkipMonitored_IntervalSeconds (60),
  ///   ComSkipMonitored_QueueFile (default: ...\MediaPortal TV Server\comskip\queue.txt)
  /// </summary>
  public class ComSkipMonitoredPlugin : ITvServerPlugin
  {
    private ITvServerEvent _events;
    private Timer _timer;
    private DateTime _lastScan = DateTime.MinValue;
    private bool _exeMissingLogged;
    private static int _busy;
    private static int _baselineDone;
    private static DateTime _lastMissingLog = DateTime.MinValue;
    private static readonly HashSet<string> _known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static readonly string ServerDir = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Team MediaPortal", "MediaPortal TV Server");

    public static string LogFile
    {
      get { return Path.Combine(Path.Combine(ServerDir, "log"), "ComSkipMonitored.log"); }
    }

    public static string DefaultComskipExe
    {
      get { return Path.Combine(Path.Combine(ServerDir, "comskip"), "comskip.exe"); }
    }

    public static string DefaultQueueFile
    {
      get { return Path.Combine(Path.Combine(ServerDir, "comskip"), "queue.txt"); }
    }

    public static void WriteLog(string format, params object[] args)
    {
      try
      {
        Directory.CreateDirectory(Path.GetDirectoryName(LogFile));
        File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " +
                                    string.Format(CultureInfo.InvariantCulture, format, args) + Environment.NewLine);
      }
      catch (Exception) { }
    }

    #region Settings

    public static string GetStringSetting(TvBusinessLayer layer, string tag, string defaultValue)
    {
      try
      {
        Setting s = layer.GetSetting(tag, defaultValue);
        return string.IsNullOrEmpty(s.Value) ? defaultValue : s.Value;
      }
      catch (Exception) { return defaultValue; }
    }

    public static int GetIntSetting(TvBusinessLayer layer, string tag, int defaultValue)
    {
      try
      {
        int v;
        if (int.TryParse(layer.GetSetting(tag, defaultValue.ToString(CultureInfo.InvariantCulture)).Value,
                         NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
      }
      catch (Exception) { }
      return defaultValue;
    }

    public static bool GetBoolSetting(TvBusinessLayer layer, string tag, bool defaultValue)
    {
      try
      {
        bool v;
        if (bool.TryParse(layer.GetSetting(tag, defaultValue ? "true" : "false").Value, out v)) return v;
      }
      catch (Exception) { }
      return defaultValue;
    }

    public static void SetSetting(TvBusinessLayer layer, string tag, string value)
    {
      try
      {
        Setting s = layer.GetSetting(tag, value);
        s.Value = value;
        s.Persist();
      }
      catch (Exception ex) { WriteLog("cannot save setting {0}: {1}", tag, ex.Message); }
    }

    #endregion

    #region ITvServerPlugin

    public string Name { get { return "ComSkip Monitored"; } }
    public string Version { get { return "1.0.2.999"; } }
    public string Author { get { return "johns11; MediaPortal 1.39 rebuild by gheitmann"; } }
    public bool MasterOnly { get { return true; } }
    public SetupTv.SectionSettings Setup { get { return new ComSkipMonitoredSetup(); } }

    public void Start(IController controller)
    {
      try
      {
        _events = GlobalServiceProvider.Instance.Get<ITvServerEvent>();
        if (_events != null) _events.OnTvServerEvent += OnTvServerEvent;
        InitBaseline();
        _timer = new Timer(Tick, null, 1000, 1000);
        WriteLog("ComSkipMonitored {0} started", Version);
      }
      catch (Exception ex)
      {
        WriteLog("Start failed: {0}", ex);
      }
    }

    public void Stop()
    {
      if (_timer != null) { try { _timer.Dispose(); } catch (Exception) { } _timer = null; }
      if (_events != null) { try { _events.OnTvServerEvent -= OnTvServerEvent; } catch (Exception) { } _events = null; }
      WriteLog("ComSkipMonitored stopped");
    }

    /// <summary>Beim Start vorhandene Aufnahmen merken, damit sie nicht nachtraeglich alle gequeued werden.</summary>
    private static void InitBaseline()
    {
      if (Interlocked.Exchange(ref _baselineDone, 1) != 0) return;
      try
      {
        var layer = new TvBusinessLayer();
        if (!GetBoolSetting(layer, "ComSkipMonitored_SkipExisting", true))
        {
          WriteLog("baseline disabled (ComSkipMonitored_SkipExisting=false)");
          return;
        }
        int n = 0;
        foreach (Recording r in Recording.ListAll())
        {
          try
          {
            if (r.IsRecording) continue;
            string f = r.FileName;
            if (!string.IsNullOrEmpty(f)) { lock (_known) _known.Add(f); n++; }
          }
          catch (Exception) { }
        }
        WriteLog("baseline: {0} existing recording(s) remembered (not queued)", n);
      }
      catch (Exception ex) { WriteLog("baseline error: {0}", ex.Message); }
    }

    private void OnTvServerEvent(object sender, EventArgs eventArgs)
    {
      var args = eventArgs as TvServerEventArgs;
      if (args == null) return;
      if (args.EventType == TvServerEventType.RecordingEnded)
      {
        WriteLog("event RecordingEnded received -> queue scan");
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return;
        try
        {
          var layer = new TvBusinessLayer();
          if (GetBoolSetting(layer, "ComSkipMonitored_Enabled", true) &&
              GetBoolSetting(layer, "ComSkipMonitored_ScanDatabase", true))
            ScanDatabase(layer);
        }
        catch (Exception ex) { WriteLog("event scan error: {0}", ex.Message); }
        finally { Interlocked.Exchange(ref _busy, 0); }
      }
    }

    private void Tick(object state)
    {
      try
      {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return;
        try
        {
          var layer = new TvBusinessLayer();
          if (!GetBoolSetting(layer, "ComSkipMonitored_Enabled", true)) return;
          int interval = GetIntSetting(layer, "ComSkipMonitored_IntervalSeconds", 60);
          if (interval < 1) interval = 1;
          if ((DateTime.Now - _lastScan).TotalSeconds >= interval)
          {
            _lastScan = DateTime.Now;
            if (GetBoolSetting(layer, "ComSkipMonitored_ScanDatabase", true)) ScanDatabase(layer);
          }
          ProcessQueue(layer);
        }
        finally { Interlocked.Exchange(ref _busy, 0); }
      }
      catch (Exception ex)
      {
        WriteLog("Tick error: {0}", ex.Message);
      }
    }

    public static void ScanDatabase(TvBusinessLayer layer)
    {
      try
      {
        string queue = GetStringSetting(layer, "ComSkipMonitored_QueueFile", DefaultQueueFile);
        IList<Recording> recs = Recording.ListAll();
        int queued = 0;
        foreach (Recording r in recs)
        {
          try
          {
            if (r.IsRecording) continue;
            string file = r.FileName;
            if (string.IsNullOrEmpty(file)) continue;
            if (!File.Exists(file)) continue;
            string txt = Path.ChangeExtension(file, ".txt");
            if (File.Exists(txt)) continue; // already processed by comskip
            lock (_known) { if (_known.Contains(file)) continue; }
            if (IsQueued(queue, file)) continue;
            AppendQueue(queue, file);
            lock (_known) { _known.Add(file); }
            queued++;
            WriteLog("queued for comskip: {0}", file);
          }
          catch (Exception ex) { WriteLog("scan entry error: {0}", ex.Message); }
        }
        if (queued > 0) WriteLog("scan: {0} new recording(s) queued ({1} recordings in database)", queued, recs.Count);
      }
      catch (Exception ex) { WriteLog("ScanDatabase error: {0}", ex.Message); }
    }

    private static string[] ReadQueue(string queue)
    {
      if (!File.Exists(queue)) return new string[0];
      var list = new List<string>();
      foreach (string l in File.ReadAllLines(queue))
      {
        string s = l.Trim();
        if (s.Length > 0) list.Add(s);
      }
      return list.ToArray();
    }

    private static bool IsQueued(string queue, string file)
    {
      foreach (string l in ReadQueue(queue))
        if (string.Equals(l, file, StringComparison.OrdinalIgnoreCase)) return true;
      return false;
    }

    private static void AppendQueue(string queue, string file)
    {
      Directory.CreateDirectory(Path.GetDirectoryName(queue));
      File.AppendAllText(queue, file + Environment.NewLine);
    }

    private static void WriteQueue(string queue, IEnumerable<string> lines)
    {
      Directory.CreateDirectory(Path.GetDirectoryName(queue));
      File.WriteAllLines(queue, new List<string>(lines).ToArray());
    }

    public static int ProcessQueue(TvBusinessLayer layer)
    {
      string queue = GetStringSetting(layer, "ComSkipMonitored_QueueFile", DefaultQueueFile);
      string exe = GetStringSetting(layer, "ComSkipMonitored_ComskipExe", DefaultComskipExe);
      string pars = GetStringSetting(layer, "ComSkipMonitored_Parameters", "");
      string[] entries = ReadQueue(queue);
      if (entries.Length == 0) return 0;
      if (!File.Exists(exe))
      {
        if ((DateTime.Now - _lastMissingLog).TotalSeconds >= 600)
        {
          _lastMissingLog = DateTime.Now;
          WriteLog("comskip executable not found: {0} (queue has {1} entry/entries; next check in 10 min)", exe, entries.Length);
        }
        return 0;
      }
      var remaining = new List<string>();
      int done = 0;
      foreach (string file in entries)
      {
        if (!File.Exists(file))
        {
          WriteLog("queue entry not found, dropped: {0}", file);
          continue;
        }
        bool ok = RunComskip(exe, pars, file);
        if (ok) done++;
        else remaining.Add(file);
      }
      WriteQueue(queue, remaining);
      return done;
    }

    private static bool RunComskip(string exe, string pars, string file)
    {
      try
      {
        string args = string.IsNullOrEmpty(pars) ? "\"" + file + "\"" : pars + " \"" + file + "\"";
        var psi = new ProcessStartInfo(exe, args);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WorkingDirectory = Path.GetDirectoryName(file) ?? Path.GetDirectoryName(exe);
        WriteLog("running comskip: \"{0}\" {1}", exe, args);
        using (Process p = Process.Start(psi))
        {
          if (p == null) { WriteLog("comskip could not be started"); return false; }
          if (p.WaitForExit(300000) && p.ExitCode == 0)
          {
            WriteLog("comskip finished ok: {0}", file);
            return true;
          }
          WriteLog("comskip failed (exit code {0}): {1}", p.HasExited ? p.ExitCode.ToString(CultureInfo.InvariantCulture) : "timeout", file);
          return false;
        }
      }
      catch (Exception ex)
      {
        WriteLog("comskip start error: {0}", ex.Message);
        return false;
      }
    }

    #endregion
  }
}
