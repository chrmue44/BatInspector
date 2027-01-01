/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2021-08-10                                       
 *   Copyright (C) 2023: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/

using BatInspector.Controls;
using libParser;
using libScripter;
using System;
using System.IO;
using System.Runtime.InteropServices.ComTypes;
using System.Threading;

namespace BatInspector
{
  public class RulerData
  {
    double _min = 0;
    double _max = 100;
    public double Min { get { return _min; } }
    public double Max { get { return _max; } }

    public bool check(double x)
    {
      return ((Min <= x) && (x <= Max));
    }

    public void setRange(double min, double max)
    {
      _min = Math.Min(min, max);
      _max = Math.Max(min, max);
    }

    public void inc(double percent, double max)
    {
      double delta = _max - Min;
      _min += delta * percent;
      _max += delta * percent;
      if(Max > max)
      {
        _max = max;
        _min = Max - delta;
      }
    }
    public void decr(double percent, double min)
    {
      double delta = _max - Min;
      _min -= delta * percent;
      _max -= delta * percent;
      if (Min < min)
      {
        _min = min;
        _max = _min + delta;
      }
    }

    public void limits(double min, double max)
    {
      if (_max > max)
        _max = max;
      if (_min < min)
        _min = min;
    }
  }

  public class Cursor
  {
    double _freq = 0;
    double _time = 0;
    bool _visible = false;

    public double Freq { get { return _freq; } }
    public double Time { get { return _time; } }
    public bool Visible { get { return _visible; } }

    public void set(double t, double f, bool visible)
    {
      _freq = f;
      _time = t;
      _visible = visible;
    }

    public void hide()
    {
      _visible = false;
    }
  }

  /// <summary>
  /// result when cutting out a part of a recording
  /// </summary>
  public enum enCutResult
  {
    NOT_POSSIBLE,     // no range selected or nothing opened, recording is unchanged
    CANCELLED,        // by the user, recording is unchanged
    DONE,
    CALLS_REMOVED,    // done, at least one call was removed
    DELETE_FILE       // no calls would be left, the (unchanged) recording shall be deleted instead
  }

  public class ZoomView
  {
    RulerData _rulerDataT;
    RulerData _rulerDataF;
    RulerData _rulerDataA;
    Cursor _cursor1;
    Cursor _cursor2;
    Spectrum _spectrum;
    Waterfall _wf;
    ColorTable _colorTable;
    BatRecord _fileInfo;
    AnalysisFile _analysis;
    ProcessRunner _proc;
    string _tmp1Wav;
    string _tmp2Wav;
    string _wrkDir;
    ModelState _modelState;

    // state of recording and report before the first change, null if nothing was changed
    byte[]? _undoWav = null;
    List<List<string>>? _undoRows = null;
    int _undoStartRow;
    string _undoReport = "";
    List<string> _undoBackups = new List<string>();   // backup files created since then

    public ZoomView(ColorTable colorTable, ProcessRunner pr, ModelState modelState)
    {
      _colorTable = colorTable;
      _rulerDataT = new RulerData();
      _rulerDataF = new RulerData();
      _rulerDataA = new RulerData();
      _cursor1 = new Cursor();
      _cursor2 = new Cursor();
      _spectrum = new Spectrum();
      _fileInfo = new BatRecord();
      _proc = pr;
      _analysis = new AnalysisFile("", 384000, 3);
      _wf = new Waterfall("", _colorTable, AppParams.FFT_WIDTH, AppParams.Inst.BlackLevel);
      _modelState = modelState;
      _wrkDir = Path.Combine(AppParams.AppDataPath, AppParams.Inst.ModelRootPath,
                             "bd2"); //TODO find a way for multiple models

      _tmp1Wav = Path.Combine(AppParams.AppParamsPath, "temp1.wav");
      _tmp2Wav = Path.Combine(AppParams.AppParamsPath, "temp2.wav");

    }


    public RulerData RulerDataT { get { return _rulerDataT; } }
    public RulerData RulerDataF { get { return _rulerDataF; } }
    public RulerData RulerDataA { get { return _rulerDataA; } }
    public Cursor Cursor1 { get { return _cursor1; } }
    public Cursor Cursor2 { get { return _cursor2; } }
    public Spectrum Spectrum { get { return _spectrum; } }
    public BatRecord FileInfo {  get { return  _fileInfo; } }

    public Waterfall Waterfall {  get { return _wf; } }

    public AnalysisFile Analysis { get { return _analysis; } set { _analysis = value; } }

    public int SelectedCallIdx { get; set; }
    public bool RefreshZoomImg { get; set; } = false;

    /// <summary> a range is selected with both cursors </summary>
    public bool IsRangeSelected { get { return _cursor1.Visible && _cursor2.Visible; } }

    // selected range, it doesn't matter which cursor is left or right
    public double TimeMin { get { return Math.Min(_cursor1.Time, _cursor2.Time); } }
    public double TimeMax { get { return Math.Max(_cursor1.Time, _cursor2.Time); } }
    public double FreqMin { get { return Math.Min(_cursor1.Freq, _cursor2.Freq); } }
    public double FreqMax { get { return Math.Max(_cursor1.Freq, _cursor2.Freq); } }

    public void initWaterfallDiagram(string wavName, enMetaData metaData)
    {
      _wf = new Waterfall(wavName, _colorTable, AppParams.FFT_WIDTH, AppParams.Inst.BlackLevel);
      clearUndo();
      string infoName = wavName.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
      _fileInfo = PrjMetaData.retrieveMetaData(wavName, _wf.Audio.Guano, metaData);
    }

    public void zoomInV()
    {
      double max = (_rulerDataF.Max - _rulerDataF.Min) / 2 + _rulerDataF.Min;
      double min = _rulerDataF.Min;
      _rulerDataF.setRange(min, max);
    }
    public void zoomOutV()
    {
      double max = (_rulerDataF.Max - _rulerDataF.Min) * 2 + _rulerDataF.Min;
      double min = _rulerDataF.Min;
      _rulerDataF.setRange(min, max);
    }

    public void zoomInH()
    {
      double max, min;
      if (AppParams.Inst.ZoomType == enZoomType.LEFT)
      {
        max = (_rulerDataT.Max - _rulerDataT.Min) / 2 + _rulerDataT.Min;
        min = _rulerDataT.Min;
      }
      else
      {
        max = _rulerDataT.Max - (_rulerDataT.Max - _rulerDataT.Min) / 4;
        min = _rulerDataT.Min + (_rulerDataT.Max - _rulerDataT.Min) / 4;
      }
      _rulerDataT.setRange(min, max);
    }
    public void zoomOutH()
    {
      double max, min;
      if (AppParams.Inst.ZoomType == enZoomType.LEFT)
      {
        max = (_rulerDataT.Max - _rulerDataT.Min) * 2 + _rulerDataT.Min;
        min = _rulerDataT.Min;
      }
      else
      {
        max = _rulerDataT.Max + (_rulerDataT.Max - _rulerDataT.Min) / 4;
        min = _rulerDataT.Min - (_rulerDataT.Max - _rulerDataT.Min) / 4;
      }
      _rulerDataT.setRange(min, max);
    }

    public bool moveLeft()
    {
      bool retVal = false;
      if (_rulerDataT.Min > 0)
      {
        retVal = true;
        _rulerDataT.decr(0.25, 0);
      }
      return retVal;
    }

    public bool moveRight(double max)
    {
      bool retVal = false;
      if (_rulerDataT.Max < max)
      {
        retVal = true;
        _rulerDataT.inc(0.25, max);
      }
      return retVal;
    }

    public bool moveUp(double max)
    {
      bool retVal = false;
      if (_rulerDataF.Max < max)
      {
        retVal = true;
        _rulerDataF.inc(0.25, max);
      }
      return retVal;
    }

    public bool moveDown(double min)
    {
      bool retVal = false;
      if (_rulerDataF.Min > min)
      {
        retVal = true;
        _rulerDataF.decr(0.25, min);
      }
      return retVal;
    }



    public void findMaxAmplitude()
    {
      if(_wf != null)
      {
        int iMin = (int)(_rulerDataT.Min * _wf.SamplingRate);
        int iMax = (int)(_rulerDataT.Max * _wf.SamplingRate);
        double max = 0;
        for(int i = iMin; i < iMax; i++)
        {
          double abs = Math.Abs(_wf.Audio.Samples[i]);
          if (max < abs)
            max = abs;
        }
        _rulerDataA.setRange(-max, max);
      }
    }

    /// <summary>
    /// remove all frequencies outside of the selected range and save the file, the original file is kept as backup
    /// </summary>
    /// <param name="prj">opened project or query</param>
    /// <returns>false if it is not possible, the file remains unchanged</returns>
    public bool bandpass(PrjBase? prj)
    {
      if (!canEditRange(prj))
        return false;
      applyBandpass(FreqMin * 1000, FreqMax * 1000);
      saveChanges(prj);
      return true;
    }

    /// <summary>
    /// cut out the selected time range and save file and report, the original data are kept as backup.
    /// Recordings without calls are not displayed in a project, therefore the user is asked if no calls would be left
    /// </summary>
    /// <param name="prj">opened project or query</param>
    public enCutResult cutOut(PrjBase? prj)
    {
      if (!canEditRange(prj))
        return enCutResult.NOT_POSSIBLE;
      if (belongsTo(prj as Project) && (_analysis.Calls.Count > 0) && _analysis.Calls.All(c => isInside(c, TimeMin, TimeMax)))
        return UserQuestion.ask(enQuestion.DELETE_WITHOUT_CALLS) ? enCutResult.DELETE_FILE : enCutResult.CANCELLED;
      if (!checkReportWritable(_analysis.ReportFile))
        return enCutResult.CANCELLED;
      string wavSubDir = getWavSubDir(prj);
      prepareUndo(wavSubDir, true);
      saveWavBackup(_wf.WavName, wavSubDir);
      saveAnalysisBackup(_wf.WavName, wavSubDir);
      bool callsRemoved = removeSection(TimeMin, TimeMax);
      saveChanges(prj);
      return callsRemoved ? enCutResult.CALLS_REMOVED : enCutResult.DONE;
    }

    /// <summary>
    /// check if the displayed recording is part of the project. Single files can be opened independently
    /// </summary>
    private bool belongsTo(Project? prj)
    {
      return (prj != null) && (_wf.WavName != "") &&
             Path.GetFullPath(prj.getFullFilePath(Path.GetFileName(_wf.WavName))).Equals(
             Path.GetFullPath(_wf.WavName), StringComparison.OrdinalIgnoreCase);
    }

    private static bool isInside(AnalysisCall call, double tMin, double tMax)
    {
      double tStart = call.getDouble(Cols.START_TIME);
      return (tMin <= tStart) && (tStart + call.getDouble(Cols.DURATION) / 1000 <= tMax);
    }

    /// <summary>
    /// save the changed recording, the original file is kept as backup
    /// </summary>
    /// <param name="prj">opened project or query, null for single files</param>
    public void saveChanges(PrjBase? prj)
    {
      string wavSubDir = getWavSubDir(prj);
      prepareUndo(wavSubDir, false);
      _wf.Audio.saveAs(_wf.WavName, wavSubDir);
    }

    private void clearUndo()
    {
      _undoWav = null;
      _undoRows = null;
      _undoReport = "";
      _undoBackups.Clear();
    }

    /// <summary>
    /// store the current state if there are no changes yet
    /// </summary>
    private void prepareUndo(string wavSubDir, bool withAnalysis)
    {
      string backup = Path.Combine(getDestPathForOriginal(_wf.WavName, wavSubDir), Path.GetFileName(_wf.WavName));
      if (_undoWav == null)
      {
        _undoWav = File.ReadAllBytes(_wf.WavName);
        if (!File.Exists(backup))
          _undoBackups.Add(backup);
      }
      if (withAnalysis && (_undoRows == null) && (_analysis.ReportFile != ""))
      {
        _undoRows = _analysis.copyReportRows();
        _undoStartRow = _analysis.StartRow;
        _undoReport = _analysis.ReportFile;
        backup = Path.ChangeExtension(backup, AppParams.EXT_CSV);
        if (!File.Exists(backup))
          _undoBackups.Add(backup);
      }
    }

    /// <summary>
    /// check if the report can be saved. It can't if it is opened in another program
    /// </summary>
    private static bool checkReportWritable(string name)
    {
      if ((name == "") || !File.Exists(name))
        return true;
      try
      {
        using (new FileStream(name, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
          return true;
      }
      catch (Exception ex)
      {
        DebugLog.log($"report {name} can not be changed: {ex.Message}", enLogType.ERROR);
        UserQuestion.showError(BatInspector.Properties.MyResources.msgReportNotSaved + "\n" + name);
        return false;
      }
    }

    /// <summary>
    /// restore recording and report as they were when the recording was opened in the zoom view
    /// </summary>
    /// <param name="prj">opened project or query</param>
    /// <param name="callsChanged">true: calls in the report were changed, it has to be read again</param>
    /// <returns>false: there is nothing to restore or it is not possible</returns>
    public bool undoChanges(PrjBase? prj, out bool callsChanged)
    {
      callsChanged = false;
      if (_undoWav == null)
        return false;
      if ((_undoRows != null) && !checkReportWritable(_undoReport))
        return false;

      string wavName = _wf.WavName;
      File.WriteAllBytes(wavName, _undoWav);
      _wf.Audio.readWav(wavName);
      string pngName = Path.ChangeExtension(wavName, AppParams.EXT_IMG);
      if (File.Exists(pngName))
        File.Delete(pngName);

      if (_undoRows != null)
      {
        // another project may have been opened in the meantime
        if (_undoReport.Equals(prj?.Analysis?.ReportFile, StringComparison.OrdinalIgnoreCase))
          callsChanged = prj!.Analysis.replaceCalls(_analysis.Name, _undoStartRow, _undoRows);
        else
        {
          Csv csv = new Csv();
          if (csv.read(_undoReport, ";", true) == 0)
            BatInspector.Analysis.replaceCalls(csv, _analysis.Name, _undoStartRow, _undoRows);
        }
      }
      // backups of the unchanged files are not needed any more
      foreach (string f in _undoBackups)
        File.Delete(f);
      clearUndo();
      return true;
    }

    private bool canEditRange(PrjBase? prj)
    {
      if (!IsRangeSelected)
        return false;
      if (prj == null)
      {
        DebugLog.log("neither project nor query is open, recording is not changed", enLogType.ERROR);
        return false;
      }
      return true;
    }

    private string getWavSubDir(PrjBase? prj)
    {
      return (prj is Project p) ? p.WavSubDir : AppParams.DIR_WAVS;
    }

    /// <summary>
    /// proposal for the name of a file containing the selected call
    /// </summary>
    /// <returns>file name without path, empty if no call is selected</returns>
    public string getCallFileName()
    {
      if ((SelectedCallIdx < 0) || (SelectedCallIdx >= _analysis.Calls.Count))
        return "";
      string retVal = Path.GetFileNameWithoutExtension(_wf.WavName) + $"_Call_{SelectedCallIdx + 1}";
      string spec = _analysis.Calls[SelectedCallIdx].getString(Cols.SPECIES_MAN);
      if (spec.IndexOf('?') < 0)
        retVal += "_" + spec;
      return retVal + AppParams.EXT_WAV;
    }

    /// <summary>
    /// save the displayed part of the recording
    /// </summary>
    public void saveDisplayedPart(string fileName)
    {
      WavFile wav = new WavFile();
      int iStart = (int)(_rulerDataT.Min * _wf.SamplingRate);
      int iEnd = (int)(_rulerDataT.Max * _wf.SamplingRate);
      wav.createFile(1, _wf.SamplingRate, iStart, iEnd, _wf.Audio.Samples);
      if (_wf.Audio.Guano != null)
        wav.addGuanoMetaData(_wf.Audio.Guano, _rulerDataT.Min, _rulerDataT.Max - _rulerDataT.Min);
      wav.saveFileAs(fileName);
    }

    public void applyBandpass(double fMin, double fMax)
    {
      _wf.Audio.FftForward();
      _wf.Audio.bandpass(fMin, fMax);
      _wf.Audio.FftBackward();
    }


    public bool applyMicCorrection()
    {
      bool retVal = false;
      if (App.Model.Prj?.CanCorrectMic == true)
      {        
        _wf.Audio.applyFreqResponse(App.Model.Prj.MicFreqResponse!, Project.MIC_SOFTENING);
        retVal = true;
      }
      else
        DebugLog.log("no mic correction: frequency response is unknown or the recordings of the project are already corrected", enLogType.WARNING);
      return retVal;
    }


    /// <summary>
    /// removes a section of a wav file. Start and end times of affected calls in analysis are adjusted
    /// </summary>
    /// <param name="tMin"></param>
    /// <param name="tMax"></param>
    /// <returns>true if at least one call was removed</returns>
    public bool removeSection(double tMin, double tMax)
    {
      bool retVal = false;
      if (tMin > tMax)
        (tMin, tMax) = (tMax, tMin);
      tMin = Math.Max(tMin, 0);
      tMax = Math.Min(tMax, _wf.Duration);
      double len = tMax - tMin;
      if (len <= 0)
        return false;

      _wf.Audio.removeSection(tMin, tMax);
      if((tMin >= _rulerDataT.Min) && (tMax <= _rulerDataT.Max))
        _rulerDataT.setRange(_rulerDataT.Min, _rulerDataT.Max - len);
      _rulerDataT.limits(0, _wf.Duration);

      // from last to first, because calls may be removed
      for (int i = _analysis.Calls.Count - 1; i >= 0; i--)
      {
        AnalysisCall call = _analysis.Calls[i];
        double tStart = call.getDouble(Cols.START_TIME);
        double tEnd = tStart + call.getDouble(Cols.DURATION) / 1000;
        if (isInside(call, tMin, tMax))
        {
          _analysis.removeCall(i);
          retVal = true;
        }
        else if (Utils.overLap(tMin, tMax, tStart, tEnd))
        {
          // only a part of the call is cut out
          double removed = Math.Min(tEnd, tMax) - Math.Max(tStart, tMin);
          call.setDouble(Cols.DURATION, (tEnd - tStart - removed) * 1000);
          if (tMin < tStart)
            call.setDouble(Cols.START_TIME, tMin);
        }
        else if (tMax <= tStart)
          call.setDouble(Cols.START_TIME, tStart - len);
      }
      if(retVal)
      {
        for (int i = 0; i < _analysis.Calls.Count; i++)
          _analysis.Calls[i].setInt(Cols.NR, i + 1);
      }
      _analysis.saveCsv();
      
      return retVal;
    }

    public void normalize()
    {
      _wf.Audio.normalize();
    }

    /// <summary>
    /// reduce noise with an external tool. The result is saved and displayed when the tool has finished
    /// </summary>
    /// <param name="prj">opened project or query, null for single files</param>
    public void reduceNoise(PrjBase? prj)
    {
 /*     _wf.Audio.FftForward();
      _wf.Audio.reduceNoise(-15);
      _wf.Audio.FftBackward();
*/
      if (_modelState.State == enAppState.TOOL_RUNNING)
        return;
      Waterfall wf = _wf;
      try
      {
        _modelState.State = enAppState.TOOL_RUNNING;
        _modelState.Msg = BatInspector.Properties.MyResources.ZoomViewMsgNoiseReduction;       
        if (File.Exists(_tmp2Wav))
          File.Delete(_tmp2Wav);
        wf.Audio.saveAs(_tmp1Wav, false);
        string exe = Path.Combine(_wrkDir,AppParams.CMD_REDUCE_NOISE);
        string args = _tmp1Wav + " " + _tmp2Wav;
        int ret = _proc.launchCommandLineApp(exe, null, _wrkDir, false, args, false, false, (s, e) => finishNoiseReduction(wf, prj));
        if (ret != 0)
          finishNoiseReduction(wf, prj);
      }
      catch (Exception ex)
      {
        DebugLog.log("error noise reduction: " + ex.ToString(), enLogType.ERROR);
        finishNoiseReduction(wf, prj);
      }
    }

    /// <param name="wf">recording that was displayed when the tool was started</param>
    internal void finishNoiseReduction(Waterfall wf, PrjBase? prj)
    {
      try
      {
        if (wf != _wf)
          DebugLog.log($"noise reduction of {wf.WavName} discarded, another recording was opened", enLogType.WARNING);
        else if (File.Exists(_tmp2Wav) && (wf.Audio.readWav(_tmp2Wav, true) == 0))
          saveChanges(prj);
        else
          DebugLog.log($"noise reduction of {wf.WavName} failed, recording is not changed", enLogType.ERROR);
        if (File.Exists(_tmp1Wav))
          File.Delete(_tmp1Wav);
        if (File.Exists(_tmp2Wav))
          File.Delete(_tmp2Wav);
      }
      catch (Exception ex)
      {
        DebugLog.log("error noise reduction: " + ex.ToString(), enLogType.ERROR);
      }
      _modelState.State = enAppState.IDLE;
      RefreshZoomImg = true;
    }

    public static string getDestPathForOriginal(string wavName, string wavSubDir)
    {
      string? srcPath = Path.GetDirectoryName(wavName);
      if (srcPath == null)
      {
        srcPath = "";
        DebugLog.log("could not get source path for file: " + wavName, enLogType.ERROR);
      }
      // only the last directory of the path counts. Single files may be located anywhere
      string prjPath = Path.GetDirectoryName(srcPath) ?? "";
      if ((wavSubDir != "") && Path.GetFileName(srcPath).Equals(wavSubDir, StringComparison.OrdinalIgnoreCase))
        return Path.Combine(prjPath, AppParams.DIR_ORIG);
      return Path.Combine(srcPath, AppParams.DIR_ORIG);
    }

    public static void saveWavBackup(string wavName, string wavSubDir)
    {
      string dstPath = getDestPathForOriginal(wavName, wavSubDir);
      if(!Directory.Exists(dstPath)) 
        Directory.CreateDirectory(dstPath);
      string dstFile = Path.Combine(dstPath, Path.GetFileName(wavName));
      if (!File.Exists(dstFile))
        File.Copy(wavName, dstFile);
    }

    public void saveAnalysisBackup(string wavName, string wavSubDir)
    {
      string dstPath = getDestPathForOriginal(wavName, wavSubDir);
      if (!Directory.Exists(dstPath))
        Directory.CreateDirectory(dstPath);
      string dstFile = Path.Combine(dstPath, Path.GetFileNameWithoutExtension(wavName)) + AppParams.EXT_CSV;
      if (!File.Exists(dstFile))
        _analysis.saveAs(dstFile);
    }

    public int export(string dstDir, bool incPng, bool incXml, uint timeStretch, string prefix, bool incAxes)
    {
      int retVal = 0;
      try
      {
        if (Directory.Exists(dstDir))
        {
          string srcFile = _wf.WavName;
          string dstFile;
          if (string.IsNullOrEmpty(prefix))
            dstFile = Path.Combine(dstDir, Path.GetFileName(srcFile));
          else
            dstFile = Path.Combine(dstDir, prefix + "_" + Path.GetFileName(srcFile));

          File.Copy(srcFile, dstFile);
          if (timeStretch != 1)
          {
            WavFile wav = new WavFile();
            wav.readFile(dstFile);
            wav.FormatChunk.Frequency = wav.FormatChunk.Frequency / timeStretch;
            if(wav.Guano != null)
            {
              GuanoItem? it = wav.Guano.getField("TE");
              if (it != null)
              {
                it.Value = timeStretch.ToString();
                wav.Guano.setField(it);
                wav.updateGuanoFromItems();
              }
            }
            wav.saveFile();
          }
          if (incPng)
          {
            Sonogram.createFtImageFromWavFile(dstFile, 1024, App.Model.ColorTable, (int)timeStretch, incAxes);
          }
          if (incXml)
          {
            srcFile = _wf.WavName.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
            if (string.IsNullOrEmpty(prefix))
              dstFile = Path.Combine(dstDir, Path.GetFileName(srcFile));
            else
              dstFile = Path.Combine(dstDir, prefix + "_" + Path.GetFileName(srcFile));
            if (File.Exists(srcFile))
              File.Copy(srcFile, dstFile);
            else
              DebugLog.log($"XML file: {srcFile} doesn'exist!", enLogType.WARNING);
          }
        }
        else
        {
          DebugLog.log("unable to export file(s)to directory '" + dstDir + "'", enLogType.ERROR);
          retVal = 1;
        }
      }
      catch (Exception ex) 
      {
        DebugLog.log("unable to export file(s)to directory '" + dstDir + "' " +ex.ToString(), enLogType.ERROR);
      }
      return retVal;
    }
  }
}