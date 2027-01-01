/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2023-09-01                                       
 *   Copyright (C) 2023: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/

using BatInspector;
using libParser;
using libScripter;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Serialization;



namespace BatInspector
{
  public class PrjInfo
  {
    public string Name { get; set; } = "";
    public string SrcDir { get; set; } = "";
    public string DstDir { get; set; } = "";
    public int MaxFileCnt { get; set; } 
    public double MaxFileLenSec { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Notes { get; set; } = "";
    public bool CorrectMic { get; set; } = false;
    public string GpxFile { get; set; } = "";
    public bool LocSourceGpx { get; set; }
    public bool LocSourceKml { get; set; }
    public bool LocSourceTxt { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public bool IsProjectFolder { get; set; } 
    public bool OverwriteLocation { get; set; }
    public bool RemoveSource { get; set; }
    public string WavSubDir { get; set; } = AppParams.DIR_WAVS;
    public ModelParams ModelParams { get; set; } = new ModelParams();

    public bool IncludeSubDirs { get; set; } = false;

    public string Location { get; set; } = "";
    public string Creator { get; set; } = "";
    public enMetaData MetaData { get; set; } = enMetaData.XML;
    public string RecorderId { get; set; } = "";
   }



  public abstract class PrjBase
  {
    protected Analysis[] _analysis;
    protected ModelParams _modelParams;

    bool _recordsSorted = false;
    public Analysis Analysis { get { return _analysis[SelectedModelIndex]; } }
    public int SelectedModelIndex { get; set; } = 0;
    public bool IsBirdPrj {  get { return ((_modelParams != null) && (_modelParams.Type == enModel.BIRDNET)); } }

    static protected readonly XmlSerializer PrjSerializer = new XmlSerializer(typeof(BatExplorerProjectFile));
    /// <summary>
    /// 
    /// </summary>
    /// <param name="updateCtls"></param>
    /// <param name="modelParams">model parameters for project/query</param>
    /// <param name="modelCount"> number of available models</param>
    /// <param name="recordsSorted">true for projects (records are always sorted)</param>
    public PrjBase(bool updateCtls, ModelParams modelParams, int modelCount, bool recordsSorted)
    {
      _recordsSorted = recordsSorted;
      _analysis = new Analysis[modelCount];
      for (int i = 0; i < _analysis.Length; i++)
        _analysis[i] = new Analysis(updateCtls, enModel.BAT_DETECT2);
      _modelParams = modelParams;
    }

    public abstract string getFullFilePath(string path);
    public abstract PrjRecord[] getRecords();

    public ModelParams SelectedModelParams { get { return _modelParams; } set { _modelParams = value; } }



    /// <summary>
    /// find a file in the project
    /// </summary>
    /// <param name="fileName">name of the file (full path or just file name)</param>
    /// <returns>record containing the file information</returns>

    public PrjRecord? findRecord(string wavName)
    {
      PrjRecord? retVal = null;
      PrjRecord[] records = getRecords();

      if (records.Length == 0)
        return null;
      int iFirst = 0;
      int iLast = records.Length - 1;
      if (_recordsSorted)
      {
        while (true)
        {
          int i = (iLast - iFirst) / 2 + iFirst;
          PrjRecord rec = records[i];
          if (wavName.ToLower().Contains(rec.File.ToLower()))
          {
            retVal = rec;
            break;
          }
          else if ((iLast - iFirst) == 1)
            iFirst = iLast;
          else if ((iLast - iFirst) == 0)
            break;
          else if (string.CompareOrdinal(rec.File.ToLower(), Path.GetFileName(wavName).ToString().ToLower()) < 0)
            iFirst = i;
          else
            iLast = i;
        }
      }
      else
      {
        foreach(PrjRecord rec in records)
        {
          if (wavName.ToLower().Contains(rec.File.ToLower()))
          {
            retVal = rec;
            break;
          }
        }
      }
      return retVal;
    }
  }

  public class Project : PrjBase
  {
    private string _prjFileName = "";
    private string _wavSubDir = "";
    public const double MIC_SOFTENING = 0.7;   // the frequency response of the microphone is not fully compensated

    private bool _ok;
    private string _selectedDir = "";
    private BatExplorerProjectFile? _batExplorerPrj;
    private bool _reloadInGui;
    private string _extension;
    bool _changed = false;

    public bool Ok { get { return _ok; } }

    public List<PrjRecord> Records
    {
      get
      {
        if ((_batExplorerPrj != null) && (_batExplorerPrj.Records != null))
          return _batExplorerPrj.Records;
        else
          return new List<PrjRecord>();
      }
    }
    public string Name { get { return _prjFileName; } }
    public string WavSubDir { get { return _wavSubDir; } }
    public string Notes
    {
      get
      {
        return _batExplorerPrj != null ? _batExplorerPrj.Notes : "";
      }
      set
      {
        if (_batExplorerPrj != null)
        {
          _batExplorerPrj.Notes = value;
          _changed = true;
        }
      }
    }
    public string Created
    {
      get
      {
        if (_batExplorerPrj != null)
          return _batExplorerPrj.Created;
        else
          return "";
      }
      set
      {
        if (_batExplorerPrj != null)
        {
          _batExplorerPrj.Created = value;
          _changed = true;
        }
      }
    }

    public string CreatedBy
    {
      get
      {
        if (_batExplorerPrj != null)
          return _batExplorerPrj.CreatedBy;
        else
          return "";
      }
      set
      {
        if (_batExplorerPrj != null)
        {
          _batExplorerPrj.CreatedBy = value;
          _changed = true;
        }
      }
    }

    public string Location
    {
      get
      {
        if (_batExplorerPrj != null)
          return _batExplorerPrj.Location;
        else
          return "";
      }
      set
      {
        if (_batExplorerPrj != null)
        {
          _batExplorerPrj.Location = value;
          _changed = true;
        }
      }
    }

    public enMetaData MetaData { get { return (_batExplorerPrj != null) && (_batExplorerPrj.MetaData == "Guano") ? enMetaData.GUANO : enMetaData.XML; } }

    public string PrjDir { get { return _selectedDir; } }

    public ModelParams[] AvailableModelParams { get { return _batExplorerPrj!.Models; } }

    public string ReportName { get { return getReportName(SelectedModelIndex); } }

    public string SummaryName { get { return getSummaryName(SelectedModelIndex); } }

    public bool ReloadInGui { get { return _reloadInGui; } set { _reloadInGui = value; } }

    public string PrjId
    {
      get
      {
        string retVal = "";
        if ((Analysis != null) && (Analysis.Files != null) && (Analysis.Files.Count > 0))
        {
          BatRecord r = PrjMetaData.retrieveMetaData(this, Analysis.Files[0].Name);
          bool ok = DateTime.TryParse(r.DateTime, out DateTime t);
          if (ok)
            retVal = $"{r.SN}_{t.Year}{t.Month.ToString("00")}{t.Day.ToString("00")}";
        }
        return retVal;
      }

    }

    public string TriggerSettings
    {
      get
      {
        string retVal = "";
        if ((Analysis != null) && (Analysis.Files != null) && (Analysis.Files.Count > 0))
        {
          BatRecord r = PrjMetaData.retrieveMetaData(this, Analysis.Files[0].Name);
          retVal = r.Trigger.getTriggerSettings();
        }
        return retVal;
      }
    }

    public string AmpSettings
    {
      get
      {
        string retVal = "";
        if ((Analysis != null) && (Analysis.Files != null) && (Analysis.Files.Count > 0))
        {
          BatRecord r = PrjMetaData.retrieveMetaData(this, Analysis.Files[0].Name);
          retVal = $"Gain: {r.Gain}; InputFilter:{r.InputFilter}";
        }
        return retVal;
      }
    }




    public string DeviceId
    {
      get
      {
        string retVal = "";
        if ((Analysis != null) && (Analysis.Files != null) && (Analysis.Files.Count > 0))
        {
          BatRecord r = PrjMetaData.retrieveMetaData(this, Analysis.Files[0].Name);
          retVal = r.SN;
        }
        return retVal;
      }
    }

    public string MicId
    {
      get
      {
        if ((_batExplorerPrj != null) && (_batExplorerPrj.Microphone != null))
          return _batExplorerPrj.Microphone.Id;
        else
          return "";

      }
    }


    public FreqResponseRecord[]? MicFreqResponse
    {
      get
      {
        if ((_batExplorerPrj != null) && (_batExplorerPrj.Microphone != null))
          return _batExplorerPrj.Microphone.FrequencyResponse;
        else
          return null;
      }
    }

    public Project(bool updateCtls, ModelParams modelParams, int modelCount, string wavSubDir = "")
    : base(updateCtls, modelParams, modelCount, true)
    {
      _wavSubDir = wavSubDir;
      _extension = AppParams.EXT_BATSPY;
    }

    public string getAnnotationDir()
    {
      return Path.Combine(PrjDir, _modelParams.SubDir, AppParams.ANNOTATION_SUBDIR);
    }

    public string getModelDir()
    {
      return Path.Combine(PrjDir, _modelParams.SubDir);
    }

    public string getReportName(int modelIndex)
    {
      if ((modelIndex >= 0) && (modelIndex < AvailableModelParams.Length))
      {
        ModelParams mp = AvailableModelParams[modelIndex];
        if ((mp.Type == enModel.BAT_DETECT2) && (mp.DataSet == ModelBatDetect2.BD2_DEFAULT_MODEL))
          return Path.Combine(PrjDir, mp.SubDir, AppParams.PRJ_REPORT);
        else
          return Path.Combine(PrjDir, mp.SubDir, $"report_{mp.Name}_{mp.DataSet}.csv");
      }
      else
        DebugLog.log($"model index {modelIndex} out of range  ( 0.. {AvailableModelParams.Length - 1}", enLogType.ERROR);
      return "";
    }

    public static string getReportName(string dir, ModelParams mp, string dataSet)
    {
      if ((mp.Type == enModel.BAT_DETECT2) && (mp.DataSet == ModelBatDetect2.BD2_DEFAULT_MODEL))
        return Path.Combine(dir, mp.SubDir, AppParams.PRJ_REPORT);
      else
        return Path.Combine(dir, mp.SubDir, $"report_{mp.Name}_{dataSet}.csv");
    }

    public string getSummaryName(int modelIndex)
    {
      if ((modelIndex >= 0) && (modelIndex < AvailableModelParams.Length))
      {
        ModelParams mp = AvailableModelParams[modelIndex];
        if ((mp.Type == enModel.BAT_DETECT2) && (mp.DataSet == ModelBatDetect2.BD2_DEFAULT_MODEL))
          return Path.Combine(PrjDir, mp.SubDir, AppParams.PRJ_SUMMARY);
        else
          return Path.Combine(PrjDir, mp.SubDir, $"summary_{mp.Name}_{mp.DataSet}.csv");
      }
      else
        DebugLog.log($"model index {modelIndex} out of range  ( 0.. {AvailableModelParams.Length - 1}", enLogType.ERROR);
      return "";
    }
    public static string getSummaryName(string dir, ModelParams mp, string dataSet)
    {
      if ((mp.Type == enModel.BAT_DETECT2) && (mp.DataSet == ModelBatDetect2.BD2_DEFAULT_MODEL))
        return Path.Combine(dir, mp.SubDir, AppParams.PRJ_SUMMARY);
      else
        return Path.Combine(dir, mp.SubDir, $"summary_{mp.Name}_{dataSet}.csv");
    }

    public static string containsProject(string dir, out bool isCompressed)
    {
      DirectoryInfo d = new DirectoryInfo(dir);
      return containsProject(d, out isCompressed);
    }

    /// <summary>
    /// checks wether a directory contains a project
    /// </summary>
    /// <param name="dir"></param>
    /// <returns></returns>
    public static string containsProject(DirectoryInfo dir, out bool isCompressed)
    {
      string retVal = "";
      isCompressed = false;
      try
      {
        string[] files = System.IO.Directory.GetFiles(dir.FullName, "*" + AppParams.EXT_PRJ,
                         System.IO.SearchOption.TopDirectoryOnly);

        if (files.Length > 0)
          retVal = files[0];
        else
        {
          files = System.IO.Directory.GetFiles(dir.FullName, "*" + AppParams.EXT_BATSPY,
                  System.IO.SearchOption.TopDirectoryOnly);

          if (files.Length > 0)
            retVal = files[0];
        }
        string zippedWavs = Path.Combine(dir.FullName, AppParams.DIR_WAVS) + ".zip";
        isCompressed = File.Exists(zippedWavs);
      }
      catch { }
      return retVal;
    }

    /// <summary>
    /// checks if a directory contains a report
    /// </summary>
    /// <param name="dir">directory info of directory to check</param>
    /// <param name="repName">naem of the report to search for</param>
    /// <returns></returns>
    public static string containsReport(DirectoryInfo dir, enModel model, ModelParams modelParams, out string summaryName)
    {
      string repName = "";
      summaryName = "";
      if (containsProject(dir, out bool zipped) != "")
      {
        Project prj = new Project(false, modelParams, App.Model.DefaultModelParams.Length);
        prj.readPrjFile(dir.FullName);
        repName = prj.getReportName(prj.SelectedModelIndex);
        summaryName = prj.getSummaryName(prj.SelectedModelIndex);
      }
      return repName;
    }

    /// <summary>
    /// checks wether a directory contains wav files
    /// </summary>
    /// <param name="dir"></param>
    /// <returns></returns>
    public static bool containsWavs(DirectoryInfo dir)
    {
      bool retVal = false;
      try
      {
        string[] files = System.IO.Directory.GetFiles(dir.FullName, "*" + AppParams.EXT_WAV,
                         System.IO.SearchOption.TopDirectoryOnly);
        if (files.Length > 0)
          retVal = true;
      }
      catch { }
      return retVal;
    }

    /// <summary>
    /// checks wether the manual evaluation of calls is completed (no more todo entries) or not
    /// </summary>
    /// <param name="dir"></param>
    /// <returns></returns>
    public static bool evaluationDone(DirectoryInfo dir, ModelParams[]? mp)
    {
      bool retVal = false;
      string sumName = "";
      string reportName = "";
      if (mp != null)
      {
        for (int i = 0; i < mp.Length; i++)
        {
          if (mp[i].Enabled)
          {
            sumName = getSummaryName(dir.FullName, mp[i], mp[i].DataSet);
            reportName = getReportName(dir.FullName, mp[i], mp[i].DataSet);
          }
        }
      }
      // legacy format
      else
      {
        sumName = Path.Combine(dir.FullName, "bd2", AppParams.SUM_REPORT);
        reportName = Path.Combine(dir.FullName, "bd2", AppParams.PRJ_REPORT);
      }

      if (File.Exists(sumName))
      {
        Csv csv = new Csv();
        csv.read(sumName, ";", true);
        int col = csv.findInCol("todo", Cols.SPECIES_MAN);
        retVal = (col == 0);
      }
      else if (File.Exists(reportName))
      {
        Csv csv = new Csv();
        {
          csv.read(reportName, ";", true);
          int colSp = csv.findInRow(1, Cols.SPECIES_MAN);
          if (colSp > 0)
          {
            int row = csv.findInCol("todo", colSp);
            if (row == 0)
              retVal = true;
          }
        }
      }
      return retVal;
    }

    public void assignNewModelParams(ModelParams[] pars)
    {
      if (_batExplorerPrj != null)
        _batExplorerPrj.Models = pars;
    }

    public int applyFilter(Filter filter, FilterItem filterItem)
    {
      int retVal = 0;
      if ((Analysis?.Files.Count > 0) && (Records.Count > 0))
      {
        foreach (PrjRecord rec in Records)
        {
          AnalysisFile? f = Analysis.find(rec.File);
          if (f != null)
          {
            rec.Selected = filter.apply(filterItem, f);
          }
          else
            rec.Selected = false;
        }
      }
      return retVal;
    }


    public void exportFiles(string outputDir, bool withXml = true, bool withPng = true)
    {
      int countWav = 0;
      if (Directory.Exists(outputDir))
      {
        DebugLog.log($"start files export from Project {Name}", enLogType.INFO);
        foreach (PrjRecord rec in Records)
        {
          if (rec.Selected)
          {
            string srcWavName = Path.Combine(PrjDir, WavSubDir, rec.File);
            string srcXmlName = srcWavName.ToLower().Replace("wav", "xml");
            string srcPngName = srcWavName.ToLower().Replace("wav", "png");
            string dstWavName = Path.Combine(outputDir, Path.GetFileName(rec.File));
            string dstXmlName = Path.Combine(outputDir, Path.GetFileNameWithoutExtension(rec.File)) + ".xml";
            string dstPngName = Path.Combine(outputDir, Path.GetFileNameWithoutExtension(rec.File)) + ".png";
            if (File.Exists(srcWavName))
            {
              File.Copy(srcWavName, dstWavName, true);
              countWav++;
            }
            if (withXml && File.Exists(srcXmlName))
              File.Copy(srcXmlName, dstXmlName, true);
            if (withPng && File.Exists(srcPngName))
              File.Copy(srcPngName, dstPngName, true);
          }
        }
        DebugLog.log($"{countWav} files exported from project {Name}", enLogType.INFO);
      }
      else
        DebugLog.log("could not find target directory " + outputDir, enLogType.ERROR);
    }


    public bool checkModelType()
    {
      bool retVal = (_batExplorerPrj != null) &&
                    (
                      (_batExplorerPrj.ProjectType == "Birds") && (AvailableModelParams[SelectedModelIndex].Type == enModel.BIRDNET) ||
                      (_batExplorerPrj.ProjectType != "Birds") && (AvailableModelParams[SelectedModelIndex].Type != enModel.BIRDNET)
                    );
      return retVal;
    }

    /// <summary>
    /// select the default model according to project type and location
    /// </summary>
    public void SelectDefaultModel()
    {
      if (Ok)
      {
        if ((_batExplorerPrj != null) && (_batExplorerPrj.ProjectType == "Birds"))
        {
          _modelParams = ModelParams.GetModelParams(App.Model.getClassifier(enModel.BIRDNET).Name,
                                     App.Model.DefaultModelParams);
          _modelParams.DataSet = "WorldWide";
          SelectedModelIndex = App.Model.getModelIndex(enModel.BIRDNET);
        }
        else
        {
          double lat = 0;
          double lon = 0;
          if (Records.Count > 0)
          {
            BatRecord r = PrjMetaData.retrieveMetaData(this, Records[0].File);
            PrjMetaData.parsePosition(r.GPS.Position, out lat, out lon);
          }
          _modelParams = ModelParams.GetModelParams(App.Model.getClassifier(enModel.BAT_DETECT2).Name,
                                     App.Model.DefaultModelParams);
          SelectedModelIndex = App.Model.getModelIndex(enModel.BAT_DETECT2);
          _modelParams.DataSet = BaseModel.getDefaultModel(enModel.BAT_DETECT2, lat, lon);
        }
        foreach (ModelParams m in AvailableModelParams)
          m.Enabled = false;
        AvailableModelParams[SelectedModelIndex].Enabled = true;
      }
    }


    /// <summary>
    /// returns the selected files according to search pattern and file creation time
    /// </summary>
    /// <param name="prjInfo"></param>
    /// <param name="searchPattern"></param>
    /// <returns>a list of file names</returns>
    private static string[] getSelectedFiles(PrjInfo prjInfo, string searchPattern)
    {
      string wavDir = prjInfo.IsProjectFolder ? Path.Combine(prjInfo.SrcDir, prjInfo.WavSubDir) : prjInfo.SrcDir;
      List<string> fileNames = new List<string>();
      crawlForFiles(prjInfo, wavDir, fileNames, searchPattern);
      return fileNames.ToArray();
    }

    private static void crawlForFiles(PrjInfo prjInfo, string wavDir, List<string> files, string searchPattern)
    {
      // search in subdirs
      string[] dirs = Directory.GetDirectories(wavDir);
      if (prjInfo.IncludeSubDirs)
      {
        foreach (string dir in dirs)
        {
          DebugLog.log($"include files from sub directory '{dir}'", enLogType.INFO);
          crawlForFiles(prjInfo, dir, files, searchPattern);
        }
      }

      // search in current dir
      string[] filesInDir = Directory.GetFiles(wavDir, searchPattern);
      foreach (string file in filesInDir)
      {
        DateTime fileTime = PrjMetaData.getDateTimeFromFileName(file);
        if ((prjInfo.StartTime <= fileTime) && (fileTime <= prjInfo.EndTime))
          files.Add(file);
      }
    }


    /*
    private static bool removeAppleTempFiles(PrjInfo info)
    {
      bool retVal = true;
      string[] files = getSelectedFiles(info, "._*.wav");
      if (files.Length > 0)
      {
        MessageBoxResult res = MessageBox.Show(BatInspector.Properties.MyResources.msgDeleteIntermediate,
                                               BatInspector.Properties.MyResources.msgQuestion,
                                               MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (res == MessageBoxResult.Yes)
        {
          foreach (string file in files)
            File.Delete(file);
        }
        else
        {
          DebugLog.log("project creation aborted", enLogType.INFO);
          retVal = false;
        }
      }
      return retVal;
    }
    */



    private static bool createPrjDirStructure(string prjDir, out string wavDir, string wavSubDir)
    {
      bool retVal = true;
      DebugLog.log("creating project " + prjDir, enLogType.INFO);
      if (string.IsNullOrEmpty(wavSubDir))
        wavDir = prjDir;
      else
        wavDir = Path.Combine(prjDir, wavSubDir);
      if (Directory.Exists(prjDir))
      {
        DebugLog.log("directory '" + prjDir + "' already exists, project creation of folder structure aborted!", enLogType.WARNING);
        retVal = false;
      }
      else
        Directory.CreateDirectory(prjDir);
      if (!Directory.Exists(wavDir))
        Directory.CreateDirectory(wavDir);
      return retVal;
    }


    internal static string[] findSoundFiles(PrjInfo info, out string extension)
    {
      extension = "*.wav";
      string[] retVal = getSelectedFiles(info, extension);
      if (retVal.Length == 0)
      {
        extension = "*.raw";
        retVal = getSelectedFiles(info, extension);
        if (retVal.Length == 0)
        {
          extension = "*.flac";
          retVal = getSelectedFiles(info, extension);
        }
      }
      return retVal;
    }

    /// <summary>
    /// time-expanded recordings can not be imported. The factor is not considered anywhere in the program,
    /// therefore frequencies and durations would be wrong
    /// </summary>
    /// <returns>false if there are time-expanded recordings, the user is informed</returns>
    private static bool checkTimeExpansion(string[] files)
    {
      string[] expanded = files.Where(f => (Path.GetExtension(f).ToLower() == AppParams.EXT_WAV) && (Guano.readTimeExpansion(f) > 1)).ToArray();
      if (expanded.Length == 0)
        return true;
      DebugLog.log($"import cancelled, {expanded.Length} of {files.Length} recordings are time-expanded (Guano field TE)", enLogType.ERROR);
      UserQuestion.showError($"{BatInspector.Properties.MyResources.msgTimeExpanded} {expanded.Length}/{files.Length}\n{expanded[0]}");
      return false;
    }

    // not before all questions are answered
    private static void showImportMessage()
    {
      if (App.Model.Status.State == enAppState.IMPORT_PRJ)
        App.Model.Status.Msg = BatInspector.Properties.MyResources.FrmCreatePrjImportingProject;
    }

    /// <returns>successfully imported source files</returns>
    private static string[] importFlacFiles(string[] files, string wavDir, PrjInfo info)
    {
      // key: file in project. If two source files have the same name, only the last one is contained in the project
      Dictionary<string, string> imported = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
      foreach (string file in files)
      {
        string name = Path.GetFileName(file);
        string dest = Path.Combine(wavDir, name);
        dest = Path.ChangeExtension(dest, AppParams.EXT_WAV);
        WavFile wavFile = new WavFile();
        wavFile.importFlac(file, true);
        if (wavFile.AudioSamples.Length > 2048)
        {
          if (wavFile.saveFileAs(dest) != 0)
          {
            DebugLog.log($"file {name} not imported, error writing {dest}", enLogType.ERROR);
            imported.Remove(dest);
            continue;
          }
          imported[dest] = file;
          DateTime time = PrjMetaData.getDateTimeFromFileName(file);
          double[] pos = new double[2];
          pos[0] = info.Latitude;
          pos[1] = info.Longitude;
          ElekonInfoFile.create(dest, pos[0], pos[1], time, info.RecorderId);
        }
        else
          DebugLog.log($"file {name} not imported because it is too short", enLogType.INFO);
      }
      return imported.Values.ToArray();
    }

    /// <returns>successfully imported source files</returns>
    private static string[] importRawFiles(string[] files, string wavDir, PrjInfo info)
    {
      // key: file in project. If two source files have the same name, only the last one is contained in the project
      Dictionary<string, string> imported = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
      RawImportParams pars = new RawImportParams()
      {
        SampleRate = 500000,
        Channels = 1,
        BitsPerSample = 16
      };

      foreach (string file in files)
      {
        string name = Path.GetFileName(file);
        string dest = Path.Combine(wavDir, name);
        dest = Path.ChangeExtension(dest, AppParams.EXT_WAV);
        WavFile wavFile = new WavFile();
        wavFile.importRaw(file, pars);
        if (wavFile.AudioSamples.Length > 2048)
        {
          if (wavFile.saveFileAs(dest) != 0)
          {
            DebugLog.log($"file {name} not imported, error writing {dest}", enLogType.ERROR);
            imported.Remove(dest);
            continue;
          }
          imported[dest] = file;
          DateTime time = PrjMetaData.getDateTimeFromFileName(file);
          double[] pos = new double[2];
          pos[0] = info.Latitude;
          pos[1] = info.Longitude;
          ElekonInfoFile.create(dest, pos[0], pos[1], time, info.RecorderId);
        }
        else
          DebugLog.log($"file {name} not imported because it is too short", enLogType.INFO);
      }
      return imported.Values.ToArray();
    }

    /// <summary>
    /// check if there are recordings in a directory (including all sub directories)
    /// </summary>
    private static bool containsRecordings(string dir)
    {
      string[] extensions = { AppParams.EXT_WAV, ".raw", ".flac" };
      try
      {
        int count = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Count(
                                f => extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase));
        if (count > 0)
          DebugLog.log($"{count} recording(s) in '{dir}' not transferred to the project, source directory is kept", enLogType.WARNING);
        return count > 0;
      }
      catch (Exception ex)
      {
        DebugLog.log($"unable to check '{dir}' for remaining recordings, source directory is kept: {ex.Message}", enLogType.WARNING);
        return true;
      }
    }

    public static async Task backup(string srcDir, string dstDir)
    {
      bool srcZipped = false;
      bool dstZipped = false;
      if (containsProject(srcDir, out srcZipped) == "")
      {
        DebugLog.log($"no project found in {srcDir}, backup of project aborted", enLogType.WARNING);
        return;
      }
      DebugLog.log($"backing up project {srcDir} ...", enLogType.INFO);
      if (!Directory.Exists(dstDir))
      {
        Utils.CopyFolder(srcDir, dstDir, true, true);
        await zipProject(dstDir);
      }
      else
      {
        if(containsProject(dstDir, out dstZipped) != "")
        {
          DirectoryInfo srcDirInfo = new DirectoryInfo(dstDir);
          DirectoryInfo[] srcDirs = srcDirInfo.GetDirectories();

          // if source and target have same zip status, just copy all files and folders
          if (dstZipped == srcZipped)
          {
            Utils.CopyFolder(srcDir, dstDir, true, true);
          }

          // if src is zipped and dst is not, remove dst WAV folder and then copy all files
          else if (srcZipped)
          {
            string dstWavDir = Path.Combine(dstDir, AppParams.DIR_WAVS);
            if (Directory.Exists(dstWavDir))
              Directory.Delete(dstWavDir, true);
            Utils.CopyFolder(srcDir, dstDir, true, true);
          }

          // if dst ist zipped and src is not, remove dst ZIP file and then copy all files
          else
          {
            string dstZipFile = Path.Combine(dstDir, AppParams.DIR_WAVS + ".zip");
            if (File.Exists(dstZipFile))
              File.Delete(dstZipFile);
            Utils.CopyFolder(srcDir, dstDir, true, true);
            await zipProject(dstDir);
          }

          if (!dstZipped)
            await zipProject(dstDir);
        }
        else
        {
          Utils.CopyFolder(srcDir, dstDir, true, true);
        }
      }
    }


    public static string getPrjType(string prjName)
    {
      string retVal = "";
      if (Directory.Exists(prjName))
      {
        Project p = new Project(false, App.Model.DefaultModelParams[0], 1, AppParams.DIR_WAVS);
        p.readPrjFile(prjName);
        if (p._batExplorerPrj != null)
          retVal = p._batExplorerPrj.ProjectType;
      }
      return retVal;
    }

    public static bool copyFromBatspy(PrjInfo info, ModelParams modelParams)
    {
      bool retVal = false;
      try
      {
        DebugLog.log("start copying project(s): " + info.Name, enLogType.INFO);
        string[] files = findSoundFiles(info, out string soundFileExtension);
        if (!checkTimeExpansion(files))
          return false;
        showImportMessage();
        if (files.Length > 0)
        {
          DebugLog.log("copy wav files...", enLogType.INFO);
          string fullDir = Path.Combine(info.DstDir, info.Name);
          createPrjDirStructure(fullDir, out string wavDir, info.WavSubDir);
          Utils.copyFiles(files, wavDir, info.RemoveSource);
          string[] xmlFiles = getSelectedFiles(info, "*.xml");
          DebugLog.log("copy xml files...", enLogType.INFO);
          Utils.copyFiles(xmlFiles, wavDir, info.RemoveSource);

          files = System.IO.Directory.GetFiles(info.SrcDir, "*" + AppParams.EXT_BATSPY,
                 System.IO.SearchOption.TopDirectoryOnly);
          if (files.Length > 0)
          {
            string dstPrj = Path.Combine(fullDir, Path.GetFileName(files[0]));
            File.Copy(files[0], dstPrj, true);
          }

          Project prjSrc = Project.createFrom(info.SrcDir);
          Project prj = new Project(false, modelParams, App.Model.DefaultModelParams.Length);
          DirectoryInfo dir = new DirectoryInfo(fullDir);
          prj.fillFromDirectory(dir, info.WavSubDir, info.Notes, info.Location);
          prj.CreatedBy = info.Creator;
          prj._batExplorerPrj!.Microphone.FrequencyResponse = prjSrc.MicFreqResponse;
          prj._batExplorerPrj!.Microphone.Id = prjSrc.MicId;
          prj._batExplorerPrj!.MicCorrected = prjSrc._batExplorerPrj!.MicCorrected;
          //  prj._batExplorerPrj.MetaData = info.MetaData == enMetaData.GUANO ? "Guano" : "Xml";
          prj._batExplorerPrj!.ProjectType = prjSrc._batExplorerPrj!.ProjectType;
          prj._batExplorerPrj!.MetaData = prjSrc._batExplorerPrj!.MetaData;
          prj.SelectedModelIndex = prjSrc.SelectedModelIndex;


          if (modelParams != null)
            prj._modelParams = modelParams;
          else
            prj.SelectDefaultModel();
          prj.writePrjFile();

          // before splitting, because the time of a recording is needed to find its position
          if (info.OverwriteLocation)
            PrjMetaData.overwriteLocations(info, wavDir, prj.MetaData);
          splitFiles(wavDir, info);
          if (info.CorrectMic)
          {
            prj.initPrjRecordsFromWavFiles();   // some recordings may have been split
            prj.applyMicCorrection(MIC_SOFTENING);
          }
          retVal = true;
        }
      }
      catch (Exception e)
      {
        DebugLog.log("error copying Project " + info.Name + " " + e.ToString(), enLogType.ERROR);
        retVal = false;
      }

      return retVal;
    }


    public bool createPrjFromSelected(string prjName, string dstDir)
    {
      bool retVal = true;
      string fullDir = Path.Combine(dstDir, prjName);
      List<PrjRecord> records = new List<PrjRecord>();
      Project prj = new Project(false, this._modelParams, _analysis.Length, _wavSubDir);
      prj.SelectedModelIndex = this.SelectedModelIndex;
      prj._selectedDir = fullDir;
      string wavDstDir = Path.Combine(fullDir, prj.WavSubDir);
      string wavSrcDir = Path.Combine(_selectedDir, prj.WavSubDir);
      List<string> prjFiles = new List<string>();
      if (Records != null)
      {
        foreach (PrjRecord rec in Records)
        {
          if (rec.Selected)
          {
            AnalysisFile? file = Analysis.find(rec.File);
            if (file != null)
            {
              prj.Analysis.addFile(file, true);
              records.Add(rec);
              string[] files = Directory.GetFiles(wavSrcDir, rec.Name + ".*");
              foreach (string f in files)
                prjFiles.Add(f);
            }
            else
              DebugLog.log($"file {rec.File} not found in project {Name}", enLogType.WARNING);
          }
        }
      }
      if (records.Count > 0)
      {
        retVal = createPrjDirStructure(fullDir, out string wavDir, AppParams.DIR_WAVS);
        prj._modelParams = _modelParams;
        prj._batExplorerPrj = new BatExplorerProjectFile("wavs", records);
        prj._batExplorerPrj.Records = records;
        prj._batExplorerPrj.Models = this._batExplorerPrj!.Models;
        prj._batExplorerPrj.MetaData = this._batExplorerPrj!.MetaData;
        for (int i = 0; i < prj._batExplorerPrj.Models.Length; i++)
          prj._batExplorerPrj.Models[i] = this._batExplorerPrj!.Models[i];
        prj._batExplorerPrj.Microphone = _batExplorerPrj!.Microphone;
        string modelDir = Path.Combine(prj._selectedDir, prj.AvailableModelParams[prj.SelectedModelIndex].SubDir);
        Directory.CreateDirectory(modelDir);
        Utils.copyFiles(prjFiles.ToArray(), wavDstDir);
        prj.Analysis.save(prj.ReportName, this.Notes, prj.SummaryName);
        prj._wavSubDir = AppParams.DIR_WAVS;
        prj._ok = true;
        prj._prjFileName = Path.Combine(prj._selectedDir, prjName + AppParams.EXT_BATSPY);
        prj._batExplorerPrj.Name = prj._prjFileName;
        prj._changed = true;
        prj.Created = DateTime.Now.ToString(AppParams.GPX_DATETIME_FORMAT);
        prj.Notes = this.Notes;
        prj.Location = this.Location;
        prj.writePrjFile();
      }
      return retVal;
    }

    //SaveSelectedAsProject blabla F:\bat\test

    public static bool createPrjFromQuery(string prjName, string remarks, List<sqlRow> query, string dstDir)
    {
      bool retVal = true;
      retVal = createPrjDirStructure(dstDir, out string wavDir, AppParams.DIR_WAVS);
      Csv report = new Csv();

      string[] colNames = query[0].getColNames();
      report.initColNames(colNames, true);
      Enum.TryParse<enModel>(query[0].getField(DBBAT.CLASSI).ToString(), out enModel classifier);

      string fName = "";
      List<PrjRecord> records = new List<PrjRecord>();
      Project prj = new Project(false, App.Model.DefaultModelParams[0], App.Model.DefaultModelParams.Length, AppParams.DIR_WAVS);

      for (int row = 0; row < query.Count; row++)
      {
        BaseModel.addReportRow(classifier, report, query[row]);
        string fileName = Path.Combine(query[row].getField(DBBAT.PATH_TO_WAV).ToString(),
                                       query[row].getField(DBBAT.WAV_FILE_NAME).ToString());
        if (fName != fileName)
        {
          prj.addRecord(fileName, ref records);
          App.Model.MySQL.copyFile(fileName, wavDir);
          fileName = fileName.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
          App.Model.MySQL.copyFile(fileName, wavDir);
          fName = fileName;
        }
      }

      prj._batExplorerPrj = new BatExplorerProjectFile("wavs", records);
      prj._wavSubDir = AppParams.DIR_WAVS;
      prj._ok = true;
      prj._prjFileName = prjName + AppParams.EXT_BATSPY;
      prj._batExplorerPrj.Name = prj._prjFileName;
      prj._changed = true;
      prj.Created = DateTime.Now.ToString(AppParams.GPX_DATETIME_FORMAT);
      prj.Notes = remarks;
      prj.Location = "";
      prj._selectedDir = dstDir;
      prj.writePrjFile();

      return retVal;
    }

    /// <summary>
    /// create one or multiple projects from a directory containing WAV files
    /// </summary>
    /// <param name="info">parameters to specify project</param>
    /// <param name="regions"></param>
    /// <param name="speciesInfo"></param>
    /// <returns>true if a project was created</returns>
    public static bool createPrjFromWavs(PrjInfo info, ModelParams modelParams, bool askIfTimeFromFile = true)
    {
      Stopwatch t = new Stopwatch();
      t.Start();
      bool retVal = true;
      if ((info.MaxFileCnt == 0) || info.MaxFileLenSec == 0)
      {
        DebugLog.log("error creating project, maxFiles or maxFileLen == 0", enLogType.ERROR);
        return false;
      }
      try
      {
        DebugLog.log($"start creating project(s): {info.Name} at {t.Elapsed}", enLogType.INFO);
        string[] files;
        string soundFileExtension = "";
        bool removeSrcDir = false;

        files = findSoundFiles(info, out soundFileExtension);
        if (!checkTimeExpansion(files))
          return false;
        if (files.Length > 0)
        {
          bool ok = PrjMetaData.checkDateTimeInFileName(files[0]);
          if (!ok & askIfTimeFromFile)
          {
            t.Stop();
            bool useFileDate = UserQuestion.ask(enQuestion.USE_FILE_DATE);
            t.Start();
            if (!useFileDate)
              return false;
          }
        }
        showImportMessage();

        if (files.Length > 0)
        {
          // copy files to a single project at destination and create project
          DebugLog.log($"copy wav files... at {t.Elapsed}", enLogType.INFO);
          string fullDir = Path.Combine(info.DstDir, info.Name);
          createPrjDirStructure(fullDir, out string wavDir, info.WavSubDir);
          string[] importedFiles = new string[0];
          if (soundFileExtension == "*.wav")
            Utils.copyFiles(files, wavDir, info.RemoveSource);
          else if (soundFileExtension == "*.raw")
            importedFiles = importRawFiles(files, wavDir, info);
          else if (soundFileExtension == "*.flac")
            importedFiles = importFlacFiles(files, wavDir, info);

          // WAV files have been moved, converted files still have to be deleted
          if (info.RemoveSource && (info.SrcDir != fullDir))
          {
            foreach (string file in importedFiles)
              File.Delete(file);
            removeSrcDir = !containsRecordings(info.SrcDir);
          }

          string[] xmlFiles = getSelectedFiles(info, "*.xml");
          DebugLog.log($"copy xml files... at {t.Elapsed}", enLogType.INFO);
          Utils.copyFiles(xmlFiles, wavDir, info.RemoveSource);

          // create project
          Project prj = new Project(false, modelParams, App.Model.DefaultModelParams.Length);
          DirectoryInfo dir = new DirectoryInfo(fullDir);
          DebugLog.log($"creating project... at {t.Elapsed}", enLogType.INFO);
          prj.fillFromDirectory(dir, info.WavSubDir, info.Notes, info.Location);
          // copy location files if present, they are still needed in the source directory if there are recordings left
          DebugLog.log($"copy location files... at {t.Elapsed}", enLogType.INFO);
          string[] gpxFiles = Directory.GetFiles(info.SrcDir, "*.gpx");
          Utils.copyFiles(gpxFiles, prj.PrjDir, removeSrcDir);
          string[] kmlFiles = Directory.GetFiles(info.SrcDir, "*.kml");
          Utils.copyFiles(kmlFiles, prj.PrjDir, removeSrcDir);
          string[] txtFiles = Directory.GetFiles(info.SrcDir, "*.txt");
          Utils.copyFiles(txtFiles, prj.PrjDir, removeSrcDir);

          // for raws info files get created in importRawFiles()
          if (!info.IsProjectFolder && (soundFileExtension == "*.wav"))
          {
            DebugLog.log($"create xml info files... at {t.Elapsed}", enLogType.INFO);
            prj.createXmlInfoFiles(info);
          }

          PrjMetaData.replaceLocations(info, wavDir, t);
          if (info.OverwriteLocation && (info.MetaData == enMetaData.GUANO))
            PrjMetaData.copyLocationsToGuano(wavDir);

          splitFiles(prj, info);
        }
        else
        {
          // do not continue, the source directory must not be removed in this case
          DebugLog.log("No matching sound files in directory " + info.SrcDir, enLogType.ERROR);
          return false;
        }
        // remove src project
        if (removeSrcDir)
          Directory.Delete(info.SrcDir, true);
        DebugLog.log($"creation of project done at {t.Elapsed}", enLogType.INFO);
      }
      catch (Exception e)
      {
        DebugLog.log("error creating Project " + info.Name + " " + e.ToString(), enLogType.ERROR);
        retVal = false;
      }
      return retVal;
    }

    /// <summary>
    /// split all files in prj that are longer than the specified max. length
    /// </summary>
    /// <param name="prj"></param>
    /// <param name="info"></param>
    private static void splitFiles(Project prj, PrjInfo info)
    {
      DebugLog.log("split files exceeding max. length", enLogType.INFO);

      string prjWavDir = Path.Combine(prj.PrjDir, prj.WavSubDir);
      splitFiles(prjWavDir, info);
      prj.fillFromDirectory(new DirectoryInfo(prj.PrjDir), prj.WavSubDir, info.Notes, info.Location);
      // fillFromDirectory() creates new project data, therefore set these values at the end
      prj.CreatedBy = info.Creator;
      prj._batExplorerPrj!.MetaData = info.MetaData == enMetaData.GUANO ? "Guano" : "Xml";
      prj.writePrjFile();
    }

    private static void splitFiles(string prjWavDir, PrjInfo info)
    {
      string[] files = Directory.GetFiles(prjWavDir, "*" + AppParams.EXT_WAV);
      WavFile wavFile = new WavFile();
      wavFile.readFile(files[0]);
      uint sampleRate = wavFile.FormatChunk.Frequency;
      int maxFileLen = (int)((double)sampleRate * 2 * info.MaxFileLenSec + 2048);

      foreach (string f in files)
      {
        FileInfo fileInfo = new FileInfo(f);
        if (fileInfo.Length > maxFileLen)
        {
          string[]? names = Project.splitWav(f, info.MaxFileLenSec);
          if (names?.Length > 1)
          {
            PrjMetaData.createSplitXmls(f, names, info.MaxFileLenSec);
            string oldXml = f.Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
            if (File.Exists(oldXml))
              File.Delete(oldXml);
          }
        }
      }
    }

    /// <summary>
    /// split a project into multiple projects
    /// </summary>
    /// <param name="prj">the project to split</param>
    public static List<string> splitProject(Project prj, int prjCnt, BatSpeciesRegions regions, ModelParams modelParams, int modelCount)
    {
      List<string> retVal = new List<string>();
      string wavSrc = Path.Combine(prj.PrjDir, prj.WavSubDir);
      string[] files = Directory.GetFiles(wavSrc, "*.wav");
      int fileCnt = files.Length / prjCnt;

      for (int p = 0; p < prjCnt; p++)
      {
        int iFirst = p * fileCnt;
        if ((p + 1) == prjCnt)
          fileCnt = files.Length - iFirst;
        string dirName = prj.PrjDir + "_" + p.ToString("D2");
        bool ok = createPrjDirStructure(dirName, out string wavDir, prj.WavSubDir);
        if (!ok)
          return retVal;
        DebugLog.log("Creating project " + dirName, enLogType.INFO);

        string[] prjFiles = new string[fileCnt];
        Array.Copy(files, iFirst, prjFiles, 0, fileCnt);
        Utils.copyFiles(prjFiles, wavDir, true);

        string[] xmlFiles = new string[prjFiles.Length];
        for (int i = 0; i < xmlFiles.Length; i++)
          xmlFiles[i] = prjFiles[i].ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
        Utils.copyFiles(xmlFiles, wavDir, true);

        string[] gpxFiles = Directory.GetFiles(prj.PrjDir, "*.gpx");
        Utils.copyFiles(gpxFiles, dirName);
        string[] kmlFiles = Directory.GetFiles(prj.PrjDir, "*.kml");
        Utils.copyFiles(kmlFiles, dirName);
        string[] txtFiles = Directory.GetFiles(prj.PrjDir, "*.txt");
        Utils.copyFiles(txtFiles, dirName);

        Project dstprj = new Project(false, modelParams, modelCount);
        dstprj.fillFromDirectory(new DirectoryInfo(dirName), AppParams.DIR_WAVS, prj.Notes, prj.Location);
        dstprj.assignNewModelParams(prj.AvailableModelParams);
        copyAnalysisPart(prj, dstprj);
        retVal.Add(dirName);
      }
      return retVal;
    }

    public static Project? combineProjects(List<Project> prjs, string dir, string prjName)
    {
      if (prjs.Count == 0)
        return null;
      string destDir = Path.Combine(dir, prjName);
      bool ok = createPrjDirStructure(destDir, out string wavDir, prjs[0].WavSubDir);
      Project retVal = new Project(false,
                                   prjs[0].SelectedModelParams,
                                   prjs[0].AvailableModelParams.Length, prjs[0].WavSubDir);
      retVal._selectedDir = destDir;
      string[] report = new string[prjs[0].AvailableModelParams.Length];
      for (int i = 0; i < report.Length; i++)
        report[i] = "";

      foreach (Project prj in prjs)
      {
        DebugLog.log($"append project {prj.Name}", enLogType.INFO);
        if (retVal._batExplorerPrj == null)
          retVal._batExplorerPrj = prj._batExplorerPrj;
        else
          retVal._batExplorerPrj.Records.AddRange(prj.Records);
        string wavPath = Path.Combine(prj.PrjDir, prj.WavSubDir);
        string wavDest = Path.Combine(retVal.PrjDir, retVal.WavSubDir);
        Utils.CopyFolder(wavPath, wavDest);
        for (int i = 0; i < prjs[0].AvailableModelParams.Length; i++)
        {

          string modPath = Path.Combine(prj.PrjDir, prj.AvailableModelParams[i].SubDir);
          string modDest = Path.Combine(retVal.PrjDir, prj.AvailableModelParams[i].SubDir);
          if (Directory.Exists(modPath))
            Utils.CopyFolder(modPath, modDest);
          appendToReport(ref report[i], prj.getReportName(i));
        }
      }
      retVal._changed = true;
      retVal._prjFileName = Path.Combine(retVal.PrjDir, prjName + AppParams.EXT_BATSPY);
      retVal.writePrjFile();
      for (int i = 0; i < prjs[0].AvailableModelParams.Length; i++)
      {
        if (report[i] != "")
          File.WriteAllText(retVal.getReportName(i), report[i]);
      }
      retVal.Analysis.read(retVal.ReportName, retVal.AvailableModelParams, retVal.MetaData);
      retVal.Analysis.createSummary(retVal.SummaryName, "");
      return retVal;
    }

    private static void appendToReport(ref string report, string reportName)
    {
      if (File.Exists(reportName))
      {
        if (report == "")
          report = File.ReadAllText(reportName);
        else
        {
          string[] lines = File.ReadAllLines(reportName);
          StringBuilder str = new StringBuilder();
          for (int i = 1; i < lines.Length; i++)
            str.AppendLine(lines[i]);
          report += str;
        }
      }
    }
    private static void copyAnalysisPart(Project prjSrc, Project prjDest)
    {
      if (prjDest.Records != null)
      {
        foreach (PrjRecord rec in prjDest.Records)
        {
          AnalysisFile? f = prjSrc._analysis[prjSrc.SelectedModelIndex].getAnalysis(rec.File);
          if (f != null)
            prjDest.Analysis.addFile(f, true);
        }
        string? dir = Path.GetDirectoryName(prjDest.getReportName(prjDest.SelectedModelIndex));
        if ((dir != null) && !Directory.Exists(dir))
          Directory.CreateDirectory(dir);
        prjDest.Analysis.save(prjDest.getReportName(prjDest.SelectedModelIndex), prjDest.Notes, prjDest.SummaryName);
      }
      else
        DebugLog.log($"copyAnalysisPart: no records in project {prjDest.Name}", enLogType.WARNING);
    }


    public static ModelParams[]? readModelParams(string prjFile)
    {
      ModelParams[]? retVal = null;
      try
      {
        string xml = File.ReadAllText(prjFile);
        if (Path.GetExtension(prjFile) == AppParams.EXT_BATSPY)
        {
          TextReader reader = new StringReader(xml);
          BatExplorerProjectFile? pf = (BatExplorerProjectFile?)PrjSerializer.Deserialize(reader);
          if (pf != null)
            retVal = pf.Models;
        }
      }
      catch
      {
        DebugLog.log($"project file {prjFile} corrupt", enLogType.ERROR);
      }
      return retVal;
    }

    public static Project createFrom(string prjDir)
    {
      Project retVal = new Project(false,
                                   App.Model.DefaultModelParams[App.Model.getModelIndex(AppParams.Inst.DefaultModel)],
                                   App.Model.DefaultModelParams.Length);
      retVal.readPrjFile(prjDir);
      retVal._selectedDir = prjDir;
      return retVal;
    }

    public void readPrjFile(string prjDir)
    {
      try
      {
        string[] files = System.IO.Directory.GetFiles(prjDir, "*" + AppParams.EXT_BATSPY,
                   System.IO.SearchOption.TopDirectoryOnly);
        if (files.Length == 0)
        {
          files = System.IO.Directory.GetFiles(prjDir, "*" + AppParams.EXT_PRJ,
                     System.IO.SearchOption.TopDirectoryOnly);
          _extension = AppParams.EXT_PRJ;
        }
        if (files.Length > 0)
        {
          _prjFileName = files[0];
          _selectedDir = prjDir;
          string xml = File.ReadAllText(_prjFileName);
          if (_extension == AppParams.EXT_PRJ)
            _prjFileName = Path.Combine(Path.GetDirectoryName(_prjFileName) ?? "", Path.GetFileNameWithoutExtension(_prjFileName) + AppParams.EXT_BATSPY);
          TextReader reader = new StringReader(xml);
          _batExplorerPrj = (BatExplorerProjectFile?)PrjSerializer.Deserialize(reader);
          if (_batExplorerPrj != null)
          {
            if (_batExplorerPrj.Created == null)
              _batExplorerPrj.Created = "";
            if (_batExplorerPrj.Notes == null)
              _batExplorerPrj.Notes = "";
            if (string.IsNullOrEmpty(_batExplorerPrj.CreatedBy))
              _batExplorerPrj.CreatedBy = "insert name of person";
            if (_batExplorerPrj.Models == null)
              _batExplorerPrj.Models = App.Model.DefaultModelParams;
            if (Directory.Exists(Path.Combine(_selectedDir, AppParams.DIR_WAVS)))
              _wavSubDir = AppParams.DIR_WAVS;
            else
              _wavSubDir = "";
            if (string.IsNullOrEmpty(_batExplorerPrj.MetaData))
              _batExplorerPrj.MetaData = "Xml";
            _modelParams = setModelParams();
            if (_batExplorerPrj.ProjectType == "Birds")
            {
              for (int i = 0; i < AvailableModelParams.Length; i++)
              {
                AvailableModelParams[i].Enabled = AvailableModelParams[i].Type == enModel.BIRDNET;
              }
            }
            else if (_batExplorerPrj.ProjectType == "Bats")
            {
              for (int i = 0; i < AvailableModelParams.Length; i++)
              {
                AvailableModelParams[i].Enabled = AvailableModelParams[i].Type == enModel.BAT_DETECT2;
              }
            }
            SelectedModelIndex = 0;
            for (int i = 0; i < AvailableModelParams.Length; i++)
            {
              if (AvailableModelParams[i].Enabled)
              {
                SelectedModelIndex = i;
                break;
              }
            }
//            initPrjRecordsFromWavFiles();
            _ok = true;
            _changed = false;
          }
          else
            DebugLog.log("error reading project file: " + prjDir, enLogType.ERROR);
        }
      }
      catch (Exception ex)
      {
        DebugLog.log("error reading project file: " + prjDir + " :" + ex.ToString(), enLogType.ERROR);
        _ok = false;
      }
    }

    public void close()
    {
      try
      {
        if (_selectedDir.Contains(AppParams.AppDataPath))
          Directory.Delete(_selectedDir, true);
      }
      catch { }
    }

    public void initPrjRecordsFromAnalysis()
    {
      string dir = Path.Combine(_selectedDir, _wavSubDir);
      _batExplorerPrj!.Records = new List<PrjRecord>();
      foreach (AnalysisFile f in Analysis.Files)
      {
        string wavName = Path.Combine(dir, f.Name);
        bool wavExists = File.Exists(wavName);
        Records.Add(new PrjRecord(f.Name, wavExists));
      }
    }

    public void initPrjRecordsFromWavFiles()
    {
      DirectoryInfo dir = new DirectoryInfo(Path.Combine(_selectedDir, _wavSubDir));
      FileInfo[] wavFiles = dir.GetFiles("*.wav");
      List<string> wavNames = new List<string>();
      foreach (FileInfo wavFile in wavFiles)
        wavNames.Add(wavFile.Name);
      wavNames.Sort();
      _batExplorerPrj!.Records = new List<PrjRecord>();
      for (int i = 0; i < wavNames.Count; i++)
        _batExplorerPrj.Records.Add(new PrjRecord(wavNames[i], true));
    }
    private ModelParams setModelParams()
    {
      ModelParams retVal = App.Model.DefaultModelParams[0];
      if (_batExplorerPrj != null)
      {
        foreach (ModelParams m in _batExplorerPrj.Models)
        {
          if (m.Enabled)
          {
            retVal = m;
            break;
          }
        }
      }
      return retVal;
    }

    public void writePrjFile()
    {
      if ((_batExplorerPrj != null) && _changed)
      {
        _batExplorerPrj.FileVersion = "3";
        TextWriter writer = new StreamWriter(_prjFileName);
        PrjSerializer.Serialize(writer, _batExplorerPrj);
        writer.Close();
        _changed = false;
        DebugLog.log("project '" + _prjFileName + "' saved", enLogType.INFO);
      }
    }

    public void removeFile(string wavName)
    {
      if (_batExplorerPrj == null)
        return;
      List<PrjRecord> list = _batExplorerPrj.Records.ToList();
      foreach (PrjRecord rec in list)
      {
        if (rec.File == wavName)
        {
          list.Remove(rec);
          _changed = true;
          break;
        }
      }
      _batExplorerPrj.Records = list;
    }



    public void removeFilesNotInReport()
    {
      List<PrjRecord> newList = new List<PrjRecord>();
      string destDir = Path.Combine(this.PrjDir, AppParams.DIR_DEL);
      if (!Directory.Exists(destDir))
        Directory.CreateDirectory(destDir);
      if (_batExplorerPrj == null)
        return;
      foreach (PrjRecord rec in _batExplorerPrj.Records)
      {
        if (Analysis.find(rec.File) == null)
        {
          string name = Path.Combine(PrjDir, WavSubDir, rec.File);
          DebugLog.log("delete file " + name, enLogType.DEBUG);
          try
          {
            lock (rec)
            {
              if (File.Exists(name))
                File.Move(name, Path.Combine(destDir, Path.GetFileName(name)));
              name = name.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
              if (File.Exists(name))
                File.Move(name, Path.Combine(destDir, Path.GetFileName(name)));
              name = name.Replace(AppParams.EXT_INFO, AppParams.EXT_IMG);
              if (File.Exists(name))
                File.Move(name, Path.Combine(destDir, Path.GetFileName(name)));
              _changed = true;
            }
          }
          catch (Exception ex)
          {
            DebugLog.log("error removing files from project: " + name + ", " + ex.ToString(), enLogType.ERROR);
          }
        }
        else
          newList.Add(rec);
      }
      _batExplorerPrj.Records = newList;
      writePrjFile();
    }



    public async Task addFiles(string[] files, bool removeSrc = false)
    {
      List<PrjRecord> list = new List<PrjRecord>();
      if (_batExplorerPrj == null)
        return;
      foreach (PrjRecord rec in _batExplorerPrj.Records)
        list.Add(rec);
      foreach (string file in files)
      {
        _changed = true;
        addRecord(file, ref list);
        WavFile wFile = new WavFile();
        wFile.readFile(file);
        _analysis[SelectedModelIndex].addFile(ReportName, file, (int)wFile.FormatChunk.Frequency,
                            (double)wFile.AudioSamples.Length / wFile.FormatChunk.Frequency);
      }

      _batExplorerPrj.Records = list;
      _batExplorerPrj.Records.Sort();

      string dstPath = Path.Combine(PrjDir, _wavSubDir);
      List<string> fileList = new List<string>();
      foreach (string file in files)
      {
        fileList.Add(file);
        string xmlFile = file.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
        if (File.Exists(xmlFile))
          fileList.Add(xmlFile);
      }
      Utils.copyFiles(fileList.ToArray(), dstPath, removeSrc);
      writePrjFile();
      if (_analysis[SelectedModelIndex]?.IsEmpty == false)
        _analysis[SelectedModelIndex]?.save(ReportName, Notes, SummaryName);
      _reloadInGui = true;
    }

    /// <summary> frequency response is known and was not compensated yet </summary>
    public bool CanCorrectMic { get { return (MicFreqResponse?.Length > 0) && (_batExplorerPrj?.MicCorrected == false); } }

    public void applyMicCorrection(double softening)
    {
      if (_batExplorerPrj == null)
        return;
      if (!(MicFreqResponse?.Length > 0))
      {
        DebugLog.log("mic correction not possible, frequency response of the microphone is unknown", enLogType.ERROR);
        return;
      }
      if (_batExplorerPrj.MicCorrected == false)
      {
        DebugLog.log("applying mic correction...", enLogType.INFO);
        foreach (PrjRecord record in _batExplorerPrj.Records)
        {
          string path = Path.Combine(_selectedDir, _wavSubDir, record.File);
          applyMicCorrection(path, softening);
        }
        _batExplorerPrj.MicCorrected = true;
        _changed = true;
        writePrjFile();
      }
      else
        DebugLog.log("mic correction already applied", enLogType.INFO);
    }


    private void applyMicCorrection(string wavFile, double softening)
    {
      try
      {
        SoundEdit result = new SoundEdit();
        if (result.readWav(wavFile) != 0)
        {
          DebugLog.log($"mic correction: could not read {wavFile}", enLogType.ERROR);
          return;
        }
        result.applyFreqResponse(_batExplorerPrj!.Microphone.FrequencyResponse, softening);
        result.saveAs(wavFile, WavSubDir);
      }
      catch (Exception ex)
      {
        DebugLog.log($"error applying mic correction to {wavFile}, {ex.ToString()}", enLogType.ERROR);
      }
    }


    private void addRecord(string filePath, ref List<PrjRecord> list)
    {
      PrjRecord rec = new PrjRecord();
      string name = Path.GetFileName(filePath);
      rec.File = name;
      //      name = Path.GetFileNameWithoutExtension(filePath);
      //      rec.Name = name;
      list.Add(rec);
    }




    /// <summary>
    /// split a wav file into parts of equal length, the original file is deleted afterwards.
    /// The last part contains the remaining samples.
    /// </summary>
    /// <param name="fName">full name of the wav file</param>
    /// <param name="size">length of a part [s]</param>
    /// <returns>names of the created files, null in case of an error (original file is kept)</returns>
    private static string[]? splitWav(string fName, double size)
    {
      const int MIN_REST = 1024;   // a shorter rest [samples] is added to the last part
      WavFile wav = new WavFile();
      List<string> names = new List<string>();
      try
      {
        if (wav.readFile(fName) != 0)
          return null;
        int sampleRate = (int)wav.FormatChunk.Frequency;
        int sampleCnt = wav.AudioSamples.Length;
        int partLen = (int)(sampleRate * size);
        int cnt = sampleCnt / partLen;
        if ((sampleCnt - cnt * partLen) > MIN_REST)
          cnt++;
        if (cnt <= 1)
          return new string[] { fName };

        for (int i = 0; i < cnt; i++)
        {
          int iStart = i * partLen;
          int iEnd = (i == (cnt - 1)) ? sampleCnt - 1 : iStart + partLen - 1;
          short[] samples = new short[iEnd - iStart + 1];
          Array.Copy(wav.AudioSamples, iStart, samples, 0, samples.Length);
          WavFile newWav = new WavFile();
          newWav.createFile(sampleRate, 0, samples.Length - 1, samples);
          if (wav.Guano != null)
            newWav.addGuanoMetaData(wav, (double)iStart / sampleRate, (double)samples.Length / sampleRate);
          string name = Path.GetDirectoryName(fName) + "/" +
                        Path.GetFileNameWithoutExtension(fName) + "_" + i.ToString("D3") + Path.GetExtension(fName);
          names.Add(name);
          if (newWav.saveFileAs(name) != 0)
            throw new IOException("could not write file " + name);
        }
        File.Delete(fName);
        return names.ToArray();
      }
      catch (Exception ex)
      {
        DebugLog.log("Error splitting wav file: " + fName + ":" + ex.ToString(), enLogType.ERROR);
        // keep the original file and remove incomplete parts
        if (File.Exists(fName))
        {
          foreach (string name in names)
          {
            if (File.Exists(name))
              File.Delete(name);
          }
        }
      }
      return null;
    }


    /// <summary>
    /// create an elekon compatible project from a directory that contains wav files
    /// </summary>
    /// <param name="dir">directory info of prj directory</param>
    /// <param name="wavSubDir">subdir with leading '/' for wav files</param>
    public void fillFromDirectory(DirectoryInfo dir, string wavSubDir = "", string notes = "", string loc = "")
    {
      try
      {
        string dirName = Path.Combine(dir.FullName, wavSubDir);
        string[] files = System.IO.Directory.GetFiles(dirName, "*.wav",
                         System.IO.SearchOption.TopDirectoryOnly);
        List<PrjRecord> records = new List<PrjRecord>();
        _selectedDir = dir.FullName;
        for (int i = 0; i < files.Length; i++)
          addRecord(files[i], ref records);

        _batExplorerPrj = new BatExplorerProjectFile("wavs", records);
        _wavSubDir = wavSubDir;
        _ok = true;
        _prjFileName = Path.GetFileName(dir.FullName);
        _batExplorerPrj.Name = _prjFileName;
        _prjFileName = Path.Combine(dir.FullName, _prjFileName + AppParams.EXT_BATSPY);
        _changed = true;
        Created = DateTime.Now.ToString(AppParams.GPX_DATETIME_FORMAT);
        Notes = notes;
        Location = loc;
        writePrjFile();
      }
      catch (Exception ex)
      {
        DebugLog.log("error creating prject: " + ex.ToString(), enLogType.ERROR);
      }
    }

    public void createXmlInfoFiles(PrjInfo info)
    {
      bool replaceAll = false;
      DebugLog.log("creating xml info files...", enLogType.INFO);
      bool msgBoxShown = false;
      //gpx gpxFile = gpx.read(info.GpxFile);
      foreach (PrjRecord record in _batExplorerPrj!.Records)
      {
        bool create = replaceAll;
        string fullName = Path.Combine(_selectedDir, _wavSubDir, record.File);
        if (File.Exists(fullName))
        {
          if (File.Exists(fullName.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO)))
          {
            if (!msgBoxShown)
            {
              if (UserQuestion.ask(enQuestion.REPLACE_INFO_FILES))
              {
                replaceAll = true;
                DebugLog.log("replacing existing xml files...", enLogType.INFO);
                create = true;
              }
              else
                DebugLog.log("copy existing xml files...", enLogType.INFO);

              msgBoxShown = true;
            }
          }
          else
            create = true;
          if (create)
          {
            DateTime time = PrjMetaData.getDateTimeFromFileName(fullName);
            double[] pos = new double[2];
            pos[0] = info.Latitude;
            pos[1] = info.Longitude;
            //     if (gpxFile != null)
            //       pos = gpxFile.getPosition(time);
            ElekonInfoFile.create(fullName, pos[0], pos[1], time, info.RecorderId);
          }
        }
      }
    }

    public async Task recovery(bool delFiles, bool changedFiles)
    {
      if (changedFiles)
      {
        ColorTable colorTable = new ColorTable();
        colorTable.createColorLookupTable();

        string srcDir = Path.Combine(PrjDir, AppParams.DIR_ORIG);
        string dstDir = Path.Combine(PrjDir, WavSubDir);
        DirectoryInfo dir = new DirectoryInfo(srcDir);
        foreach (FileInfo file in dir.GetFiles())
        {
          string wavName = "";
          if (Path.GetExtension(file.FullName).ToLower() == AppParams.EXT_CSV)
          {
            wavName = Path.GetFileNameWithoutExtension(file.FullName) + AppParams.EXT_WAV;
            _analysis[SelectedModelIndex].undo(file.FullName);
            File.Delete(file.FullName);
            _analysis[SelectedModelIndex].save(ReportName, Notes, SummaryName);
            _analysis[SelectedModelIndex].read(ReportName, AvailableModelParams, MetaData);
            _analysis[SelectedModelIndex].updateControls(wavName);
          }
          else
          {
            string dstFile = Path.Combine(dstDir, file.Name);
            if (File.Exists(dstFile))
              File.Delete(dstFile);
            File.Copy(file.FullName, dstFile);
            File.Delete(file.FullName);
            if (Path.GetExtension(file.FullName).ToLower() == AppParams.EXT_WAV)
            {
              string pngName = file.FullName.Replace(AppParams.EXT_WAV, AppParams.EXT_IMG);
              ViewModel.createPng(file.FullName, pngName, AppParams.FFT_WIDTH, colorTable);
            }
          }
        }
        DebugLog.log("original files of Prj '" + Name + "' recovered", enLogType.INFO);
      }
      if (delFiles)
      {
        string srcDir = Path.Combine(PrjDir, AppParams.DIR_DEL);
        DirectoryInfo dir = new DirectoryInfo(srcDir);
        List<string> files = new List<string>();
        foreach (FileInfo file in dir.GetFiles("*.wav"))
          files.Add(file.FullName);
        await addFiles(files.ToArray(), true);
        DebugLog.log("deleted files of Prj '" + Name + "' recovered", enLogType.INFO);
      }
    }

    public override string getFullFilePath(string wavName)
    {
      string retVal = Path.Combine(_selectedDir, _wavSubDir, wavName);
      return retVal;
    }

    public override PrjRecord[] getRecords()
    {
      return _batExplorerPrj!.Records.ToArray();
    }

    public static bool parseLatitude(string coordStr, out double coord)
    {
      return parseGeoCoord(coordStr, out coord, "N", "S", 90);
    }


    public static bool parseLongitude(string coordStr, out double coord)
    {
      return parseGeoCoord(coordStr, out coord, "E", "W", 180);
    }



    /// <summary>
    /// parse geographical coordinates, two formats are allowed:
    /// 1.: plain double e.g. 49.657489, -33.5679864
    /// 2.: degrees and minutes e.g. "49° 38.012 N", "8° 37.443 W"
    /// </summary>
    /// <param name="coordStr">coordinat as string</param>
    /// <param name="coord">output coordinate</param>
    /// <param name="hem1">hemesphere character positive direction</param>
    /// <param name="hem2">hemisphere character negative direction</param>
    /// <param name="maxDeg">max value for degrees</param>
    /// <returns></returns>
    static bool parseGeoCoord(string coordStr, out double coord, string hem1, string hem2, int maxDeg)
    {
      bool retVal = true;
      bool ok = double.TryParse(coordStr, NumberStyles.Any, CultureInfo.InvariantCulture, out coord);
      if (ok)
      {
        if ((coord < -maxDeg) || (coord > maxDeg))
          retVal = false;
      }
      else
      {
        int deg = 0;
        int sign = 0;
        int pos = coordStr.IndexOf("°");
        if (pos >= 0)
        {
          string degStr = coordStr.Substring(0, pos);
          retVal = int.TryParse(degStr, out deg);
        }
        else
          retVal = false;
        coord = 0;
        int pos2 = coordStr.IndexOf(hem1);
        if (pos2 < 0)
        {
          pos2 = coordStr.IndexOf(hem2);
          if (pos2 >= 0)
            sign = 1;
          else
            retVal = false;
        }

        if ((deg < -maxDeg) || (deg > maxDeg))
          retVal = false;

        if (retVal)
        {
          string minStr = coordStr.Substring(pos + 1, pos2 - pos - 1);
          retVal = double.TryParse(minStr, NumberStyles.Any, CultureInfo.InvariantCulture, out double minval);
          if ((minval >= 60) || (minval < 0))
            retVal = false;
          if (retVal)
          {
            coord = deg + minval / 60;
            if (sign == 1)
              coord *= -1;
          }
        }
      }
      return retVal;
    }

    /// <summary>
    /// extract a zipped project
    /// </summary>
    /// <param name="zipFile"></param>
    /// <param name="dstDir"></param>
    /// <returns>the name of the project created directory</returns>
    public static string decompressToTemp(string srcDir, string dstDir)
    {
      string retVal = "";
      try
      {
        DebugLog.log($"extracting {srcDir}...", enLogType.INFO);
        int pos = srcDir.LastIndexOf(Path.DirectorySeparatorChar);
        string tempDir = Path.Combine(dstDir, srcDir.Substring(pos + 1));
        Utils.CopyDir(srcDir, tempDir);
        string records = Path.Combine(tempDir, AppParams.DIR_WAVS) + ".zip";
        ZipFile.ExtractToDirectory(records, tempDir);
        File.Delete(records);
        DirectoryInfo d = new DirectoryInfo(dstDir);
        DirectoryInfo[] dirs = d.GetDirectories();
        if (dirs.Length > 0)
        {
          retVal = containsProject(dirs[0], out bool zipped);
          if (retVal != "")
            retVal = dirs[0].FullName;
        }
      }
      catch (Exception ex)
      {
        DebugLog.log($"error decompressing: {srcDir} :" + ex.ToString(), enLogType.ERROR);
      }
      return retVal;
    }


    public static async Task zipProject(string prjDir)
    {
      try
      {
        DirectoryInfo dir = new DirectoryInfo(prjDir);
        DirectoryInfo[] dirs = dir.GetDirectories();
        foreach (DirectoryInfo d in dirs)
        {
          await zipProject(d.FullName).ConfigureAwait(false);
        }

        string wavDir = Path.Combine(prjDir, AppParams.DIR_WAVS);
        if (Project.containsProject(prjDir, out bool zipped) != "")
        {
          await Task.Run(() =>
          {
            App.Model.cleanup(prjDir, false, false, true, false, true);
            if (!zipped)
            {
              DebugLog.log($"zipping {prjDir}...", enLogType.INFO);
              ZipFile.CreateFromDirectory(wavDir, wavDir + ".zip", CompressionLevel.Optimal, true);
              Directory.Delete(wavDir, true);
            }
            else
              DebugLog.log($"{prjDir} is already compressed", enLogType.INFO);
            DebugLog.log("zipping done", enLogType.INFO);
          }).ConfigureAwait(false);
        }
      }
      catch (Exception ex)
      {
        DebugLog.log("error zipping project: " + prjDir + " :" + ex.ToString(), enLogType.ERROR);
      }
    }

    public static async Task unzipProject(string prjDir)
    {
      try
      {
        DirectoryInfo dir = new DirectoryInfo(prjDir);
        DirectoryInfo[] dirs = dir.GetDirectories();
        foreach (DirectoryInfo d in dirs)
        {
          await unzipProject(d.FullName);
        }
        if (Project.containsProject(prjDir, out bool zipped) != "")
        {
          if (!zipped)
            DebugLog.log($"{prjDir} is already uncompressed", enLogType.INFO);
          else
          {
            string zipFile = Path.Combine(prjDir, AppParams.DIR_WAVS + ".zip");
            DebugLog.log($"unzipping {zipFile}...", enLogType.INFO);
            ZipFile.ExtractToDirectory(zipFile, prjDir);
            File.Delete(zipFile);
            DebugLog.log("unzipping done", enLogType.INFO);
          }
        }
      }
      catch (Exception ex)
      {
        DebugLog.log("error unzipping project: " + prjDir + " :" + ex.ToString(), enLogType.ERROR);
      }
    }

  }
}
