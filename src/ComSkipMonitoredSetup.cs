using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using TvDatabase;

namespace ComSkipMonitored
{
  /// <summary>SetupTV-Sektion fuer ComSkip Monitored.</summary>
  public class ComSkipMonitoredSetup : SetupTv.SectionSettings
  {
    private readonly CheckBox _enabled;
    private readonly CheckBox _scanDatabase;
    private readonly TextBox _comskipExe;
    private readonly TextBox _parameters;
    private readonly NumericUpDown _interval;
    private readonly Label _queueInfo;

    public ComSkipMonitoredSetup()
    {
      Text = "ComSkip Monitored";
      Width = 560;
      Height = 300;

      _enabled = new CheckBox();
      _enabled.Text = "Enable ComSkip Monitored";
      _enabled.Left = 12; _enabled.Top = 12; _enabled.Width = 500;
      Controls.Add(_enabled);

      _scanDatabase = new CheckBox();
      _scanDatabase.Text = "Automatically queue finished recordings from the TV Server database";
      _scanDatabase.Left = 12; _scanDatabase.Top = 40; _scanDatabase.Width = 500;
      Controls.Add(_scanDatabase);

      var lblExe = new Label();
      lblExe.Text = "Comskip executable:";
      lblExe.Left = 12; lblExe.Top = 76; lblExe.Width = 160;
      Controls.Add(lblExe);

      _comskipExe = new TextBox();
      _comskipExe.Left = 180; _comskipExe.Top = 72; _comskipExe.Width = 340;
      Controls.Add(_comskipExe);

      var lblPar = new Label();
      lblPar.Text = "Comskip parameters (optional):";
      lblPar.Left = 12; lblPar.Top = 110; lblPar.Width = 160;
      Controls.Add(lblPar);

      _parameters = new TextBox();
      _parameters.Left = 180; _parameters.Top = 106; _parameters.Width = 340;
      Controls.Add(_parameters);

      var lblInt = new Label();
      lblInt.Text = "Scan interval (seconds):";
      lblInt.Left = 12; lblInt.Top = 146; lblInt.Width = 160;
      Controls.Add(lblInt);

      _interval = new NumericUpDown();
      _interval.Left = 180; _interval.Top = 142; _interval.Width = 80;
      _interval.Minimum = 1; _interval.Maximum = 86400; _interval.Value = 60;
      Controls.Add(_interval);

      _queueInfo = new Label();
      _queueInfo.Left = 12; _queueInfo.Top = 190; _queueInfo.Width = 520; _queueInfo.Height = 80;
      _queueInfo.ForeColor = Color.Gray;
      _queueInfo.Text = "Finished recordings are appended to the queue file and comskip.exe is started for each entry. " +
                        "A recording is skipped when a .txt file from comskip already exists. Log: ...\\MediaPortal TV Server\\log\\ComSkipMonitored.log";
      Controls.Add(_queueInfo);
    }

    public override void LoadSettings()
    {
      try
      {
        var layer = new TvBusinessLayer();
        _enabled.Checked = ComSkipMonitoredPlugin.GetBoolSetting(layer, "ComSkipMonitored_Enabled", true);
        _scanDatabase.Checked = ComSkipMonitoredPlugin.GetBoolSetting(layer, "ComSkipMonitored_ScanDatabase", true);
        _comskipExe.Text = ComSkipMonitoredPlugin.GetStringSetting(layer, "ComSkipMonitored_ComskipExe", ComSkipMonitoredPlugin.DefaultComskipExe);
        _parameters.Text = ComSkipMonitoredPlugin.GetStringSetting(layer, "ComSkipMonitored_Parameters", "");
        _interval.Value = ComSkipMonitoredPlugin.GetIntSetting(layer, "ComSkipMonitored_IntervalSeconds", 60);
        _queueInfo.Text = "Queue file: " + ComSkipMonitoredPlugin.GetStringSetting(layer, "ComSkipMonitored_QueueFile", ComSkipMonitoredPlugin.DefaultQueueFile) +
                          "\r\nLog: " + ComSkipMonitoredPlugin.LogFile;
      }
      catch (System.Exception ex)
      {
        ComSkipMonitoredPlugin.WriteLog("LoadSettings failed: {0}", ex.Message);
      }
    }

    public override void SaveSettings()
    {
      try
      {
        var layer = new TvBusinessLayer();
        ComSkipMonitoredPlugin.SetSetting(layer, "ComSkipMonitored_Enabled", _enabled.Checked ? "true" : "false");
        ComSkipMonitoredPlugin.SetSetting(layer, "ComSkipMonitored_ScanDatabase", _scanDatabase.Checked ? "true" : "false");
        ComSkipMonitoredPlugin.SetSetting(layer, "ComSkipMonitored_ComskipExe", _comskipExe.Text.Trim());
        ComSkipMonitoredPlugin.SetSetting(layer, "ComSkipMonitored_Parameters", _parameters.Text.Trim());
        ComSkipMonitoredPlugin.SetSetting(layer, "ComSkipMonitored_IntervalSeconds", ((int)_interval.Value).ToString(CultureInfo.InvariantCulture));
      }
      catch (System.Exception ex)
      {
        ComSkipMonitoredPlugin.WriteLog("SaveSettings failed: {0}", ex.Message);
      }
    }
  }
}
