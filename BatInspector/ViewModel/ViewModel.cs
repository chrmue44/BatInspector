/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2021-08-10                                       
 *   Copyright (C) 2023: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/
using BatInspector.Controls;
using BatInspector.Properties;
using libParser;
using libScripter;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Mail;
using System.Threading;
using System.Windows.Forms;



namespace BatInspector
{
  public enum enAppState
  {
    IDLE,
    BUSY,
    IMPORT_PRJ,
    TOOL_RUNNING
  }

  public enum enInstComp
  {
    MAIN,
    PYTHON,
    BAT_DETECT2,
    BIRDNET,
    BATTY_BIRDNET
  }

  public class SpeciesItem
  {
    public string Abbreviation { get; set; } = "";
    public string Name { get; set; } = "";
    public double CharFreqMin { get; set; } 
    public double ChaFreqMax { get; set; } 
    public double DurationMin { get; set; }
    public double DurationMax { get; set; }
    public double CallDistMin { get; set; }
    public double CallDistMax { get; set; }
  }
  
  public class ModelState
  {
    public string? Msg { get; set; } = null;
    public enAppState State { get; set; } = enAppState.IDLE;
  }

  public class ViewModel
  {
    string _selectedDir = "";
    ProcessRunner _proc;
    ZoomView _zoom;
    Filter _filter = new Filter(new List<string>());
    ColorTable _colorTable;
    ScriptRunner _scripter;
    WavFile _wav;
    List<SpeciesInfos> _speciesInfos;
    SumReport _sumReport;
    BatSpeciesRegions _batSpecRegions;
    List<BaseModel> _models;
    CtrlRecorder _recorder;
    Statistic _statistic;
    string _tempCmd = "" ;
    PrjView _view;
    ModelParams[] _defaultModelParams;
    dlgVoid? _callBackEnd = null;
    DataBase _mySql;

    string[] _validSpeciesAbbrevList = new string[0];

    SpeciesInfos[] _validSpeciesList = new SpeciesInfos[0];

    public PrjView View { get { return _view; } }

    public DataBase MySQL { get { return _mySql; } }
    public string SelectedDir { get { return _selectedDir; } }

    public ScriptRunner Scripter { get { return _scripter; } }

   
    public Project Prj { get { return _view.Prj!; } }

    public ZoomView ZoomView { get { return _zoom; } }

    public Filter Filter { get { return _filter; } }

    public ColorTable ColorTable { get { return _colorTable; } }

    public WavFile WavFile { get { return _wav; } }

    public List<SpeciesInfos> SpeciesInfos { get { return _speciesInfos; } }

    public string[] ValidSpeciesAbbrevList { get { return _validSpeciesAbbrevList; } }

    public SpeciesInfos[] ValidSpeciesList { get { return _validSpeciesList; } }

    public System.Windows.Input.Key LastKey { get; set; }

    public SumReport SumReport { get { return _sumReport; } }

    public BatSpeciesRegions Regions { get { return _batSpecRegions; } }

    public bool UpdateUi { get; set; }

    public Query? Query { get { return _view.Query; } set { _view.Query = value; } }

    public ModelState Status { get; set; }

    public Statistic Statistic { get { return _statistic; } }

    public CtrlRecorder Recorder { get { return _recorder; } }

    public ModelParams[] DefaultModelParams { get { return _defaultModelParams; } }

    public ExportPlatforms Export { get; set; } = new ExportPlatforms();


    /// <summary>
    /// currently opened object (prj, query or null)
    /// </summary>
    public PrjBase? CurrentlyOpen
    {
      get
      {
        if ((_view.Prj != null) && (_view.Prj.Ok))
          return _view.Prj;
        else if (_view.Query != null)
          return _view.Query;
        else
          return null;
      }
    }

    public ViewModel()
    {
      if (!AppParams.IsInitialized)
        AppParams.load();
      _batSpecRegions = BatSpeciesRegions.loadFrom(AppParams.Inst.BatInfoPath);
      _proc = new ProcessRunner();
      _speciesInfos = BatInfo.loadFrom(AppParams.Inst.BatInfoPath).Species;
      _colorTable = new ColorTable();
      _colorTable.createColorLookupTable();
      Status = new ModelState();
      _zoom = new ZoomView(_colorTable, _proc, Status);
      _wav = new WavFile();
       _sumReport = new SumReport();
      _models = new List<BaseModel>();
      _view = new PrjView();
      _mySql = new DataBase();
      _view.Query = null;
      int index = 0;
      _validSpeciesAbbrevList =createSpeciesAbbreviationList(0, 0);
      _validSpeciesList = createSpeciesList(0, 0);

      ModelParams[]? mp = BaseModel.readDefaultModelParams();
      if (mp == null)
      {
        _defaultModelParams = new ModelParams[0];
        DebugLog.log("could not read default model parameters, installation may be corrupted!", enLogType.ERROR);
      }
      else
      {
        _defaultModelParams = mp;
        foreach (ModelParams m in _defaultModelParams!)
        {
          _models.Add(BaseModel.Create(index, m.Type));
          index++;
        }
      }
      _view.Prj = new Project(true,
                 DefaultModelParams[getModelIndex(AppParams.Inst.DefaultModel)], DefaultModelParams.Length);

      List<string> species = new List<string>();
      foreach (SpeciesInfos info in _speciesInfos)
        species.Add(info.Abbreviation);
      species.Add("Mbart");
      species.Add("Myotis");
      species.Add("Nyctaloid");
      species.Add("Plecotus");
   //   species.Add("Social"); now in batInfo.json
      species.Add("?");

      _filter = new Filter(species);
      initFilter();
      string scriptDir = AppParams.Inst.ScriptInventoryPath;
      _scripter = new ScriptRunner(ref _proc, scriptDir, updateProgress);
      //_prj.Analysis.init(_prj.SpeciesInfos);
      _recorder = new CtrlRecorder(_colorTable);
      _statistic = new Statistic(AppParams.STATISTIC_CLASSES);
      UpdateUi = false;
    }

    public void updateReport()
    {
      if ((Prj != null) && (Prj.Ok) && File.Exists(Prj.ReportName) && (_view.Prj != null))
        _view.Prj.Analysis.read(Prj.ReportName, DefaultModelParams, _view.Prj.MetaData);
      else if ((Query != null) && File.Exists(Query.ReportName) && (_view.Query != null))
       _view.Query.Analysis.read(Query.ReportName, DefaultModelParams, enMetaData.AUTO);
    }

    public string[] createSpeciesAbbreviationList(double lat, double lon)
    {
      List<string> speciesList = new List<string>();
      ParRegion? reg = App.Model?.Regions.findRegion(lat, lon);
      if (reg != null)
      {
        foreach (string sp in reg.Species)
          speciesList.Add(sp);
        // social calls: generic "Social" and SOC_xxx of the species occurring in the region
        foreach (SpeciesInfos si in _speciesInfos)
        {
          if ((si.Abbreviation.ToLower() == "social") ||
              (si.Abbreviation.StartsWith(BatInspector.SpeciesInfos.SOCIAL_PREFIX) &&
               reg.Species.Exists(x => x.ToLower() == BatInspector.SpeciesInfos.getBaseSpecies(si.Abbreviation).ToLower())))
            speciesList.Add(si.Abbreviation);
        }
      }
      else
      {
        foreach (SpeciesInfos sp in _speciesInfos)
          speciesList.Add(sp.Abbreviation);
        speciesList.Add("Mbart");
        speciesList.Add("Myotis");
        speciesList.Add("Nyctaloid");
        speciesList.Add("Pipistrellus");
        speciesList.Add("Plecotus");
      }
      speciesList.Add("?");
   //   speciesList.Add("Social"); now in batInfo.json
      speciesList.Add("todo");
      return speciesList.ToArray();
    }

    public SpeciesInfos[] createSpeciesList(double lat, double lon)
    {
      List<SpeciesInfos> speciesList = new List<SpeciesInfos>();
      ParRegion? reg = App.Model?.Regions.findRegion(lat, lon);
      if (reg != null)
      {
        foreach (string sp in reg.Species)
        { 
          SpeciesInfos? si = BatInspector.SpeciesInfos.findAbbreviation(sp, SpeciesInfos);
          if(si != null)
            speciesList.Add(si);
        }
        // social calls: generic "Social" and SOC_xxx of the species occurring in the region
        foreach (SpeciesInfos si in _speciesInfos)
        {
          if ((si.Abbreviation.ToLower() == "social") ||
              (si.Abbreviation.StartsWith(BatInspector.SpeciesInfos.SOCIAL_PREFIX) &&
               reg.Species.Exists(x => x.ToLower() == BatInspector.SpeciesInfos.getBaseSpecies(si.Abbreviation).ToLower())))
            speciesList.Add(si);
        }
      }
      else
      {
        foreach (SpeciesInfos sp in _speciesInfos)
          speciesList.Add(sp);
        speciesList.Add(new SpeciesInfos("Mbart", "Myotis mystacinus et brandtii", "Bartfledermaus", 1, "", false, "", null));
        speciesList.Add(new SpeciesInfos("Plecotus", "Plecotus auritus et austriacus", "Langohr", 1, "", false, "", null));
        speciesList.Add(new SpeciesInfos("Pipistrellus", "Pipistrellus", "Pipistrellus", 1, "", false, "", null));
        speciesList.Add(new SpeciesInfos("Nyctaloid", "Nyctaloid", "Nyctaloid", 1, "", false, "", null));
        speciesList.Add(new SpeciesInfos("Myotis","Myotis","Myotis",1,"",false, "", null));
      }
      speciesList.Add(new SpeciesInfos("?","?","?",1, "", false, "", null));
    //  speciesList.Add(new SpeciesInfos("Social", "Social", "Sozialruf", 1, "", false, "", null));
      speciesList.Add(new SpeciesInfos("todo", "todo", "todo", 1, "", false, "", null));
      return speciesList.ToArray();
    }


    public void initQuery(FileInfo file)
    {
      if (Query.isQuery(file))
      {
        _view.Prj = null;
        _view.Query = Query.readQueryFile(file.FullName);
        string? str = Path.GetDirectoryName(file.FullName);
        if(str != null)
         _selectedDir = str;
        else
          DebugLog.log("could not get directory of query file " + file.FullName, enLogType.ERROR);
      }
      else
        _view.Query = null;
    }

    public void initProject(DirectoryInfo dir, bool updateCtls)
    {
      App.Model.View.stopCreatingPngFiles();
      if (Project.containsProject(dir, out bool zipped) != "")
      {
        _view.Query = null;
        _selectedDir = dir.FullName;
        _view.Prj = new Project(updateCtls, DefaultModelParams[getModelIndex(AppParams.Inst.DefaultModel)], DefaultModelParams.Length);
        _view.Prj.readPrjFile(_selectedDir);
        _view.initReport();
        if (Prj.Ok && File.Exists(Prj.ReportName))
        {
          _view.Prj.Analysis.read(Prj.ReportName, DefaultModelParams, Prj.MetaData);
          _view.Prj.Analysis.openSummary(_view.Prj.SummaryName, _view.Prj.Notes);
          if ((_view.Prj.Analysis.Files.Count > 0) && _view.Prj.Analysis.Files[0].getDouble(Cols.TEMPERATURE) <= 0)
          {
            _view.Prj.Analysis.filloutTemperature(_view.Prj);
            _view.Prj.Analysis.save(_view.Prj.ReportName, _view.Prj.Notes, _view.Prj.SummaryName);
          }
          _view.Prj.initPrjRecordsFromAnalysis();
        }
        else
        {
          _view.Prj.Analysis.init();
          _view.Prj.initPrjRecordsFromWavFiles();
        }
        initScripter();
      }
      else if (Project.containsWavs(dir))
      {
        _view.Prj = new Project(updateCtls, DefaultModelParams[getModelIndex(AppParams.Inst.DefaultModel)], DefaultModelParams.Length);
        _view.Prj.fillFromDirectory(dir);
        _selectedDir = dir.FullName;
        initScripter();
      }
      else
        _view.Prj = null;
    }

    void initScripter()
    {
      if (_scripter == null)
        _scripter = new ScriptRunner(ref _proc, _selectedDir, updateProgress);
      else
        _scripter.setWorkDir(_selectedDir);
    }

    void updateProgress(int percent)
    {
      if (percent == 100)
        UpdateUi = true;
    }

    /*
    void checkProject()
    {
      bool ok = true;
      foreach (PrjRecord rec in _view.Prj.Records)
      {
        AnalysisFile a = _view.Prj.Analysis.find(rec.File);
        if (a == null)
        {
          DebugLog.log("mismatch Prj against Report, missing file " + rec.File + " in report", enLogType.ERROR);
          ok = false;
        }
      }
      foreach (AnalysisFile a in _view.Prj.Analysis.Files)
      {
        PrjRecord r = _view.Prj.find(a.Name);
        if (r == null)
        {
          DebugLog.log("mismatch Prj against Report, missing file " + a.Name + " in project", enLogType.ERROR);
          ok = false;
        }
      }
      if (ok)
        DebugLog.log("report and project file are consistent", enLogType.DEBUG);
      else
        DebugLog.log("mismatch between project file and report, please check", enLogType.ERROR, true);
    }
    */

    public void loadSettings()
    {
      AppParams.load();
      initFilter();
    }

    public void saveSettings()
    {
      AppParams.Inst.Filter.Clear();
      foreach (FilterItem fItem in _filter.Items)
      {
        FilterParams fPar = new FilterParams
        {
          Expression = fItem.Expression,
          Name = fItem.Name,
        };
        AppParams.Inst.Filter.Add(fPar);
      }
      AppParams.Inst.save();
    }

    /*
    public void createPngIfMissing(PrjRecord rec, bool fromQuery)
    {
      string fullName = fromQuery ? Path.Combine(_selectedDir, rec.File) : Path.Combine(_selectedDir, _view.Prj.WavSubDir, rec.File);
      string pngName = fullName.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_IMG);
      if (!File.Exists(pngName))
      {
        createPng(fullName, pngName,AppParams.FFT_WIDTH, _colorTable);
      }
    }
    */

    public static void createPng(string wavName, string pngName, int fftWidth, ColorTable colorTable)
    {
      Waterfall wf = new Waterfall(wavName, colorTable, fftWidth, AppParams.Inst.BlackLevel);
      if (wf.Ok)
      {
        wf.generateFtDiagram(0, (double)wf.Audio.Samples.Length / wf.SamplingRate, AppParams.Inst.WaterfallWidth);
        using (Bitmap bmp = wf.generateFtPicture(0, wf.Duration, 0, wf.SamplingRate / 2000, AppParams.Inst.GradientRange))
        {
          if (File.Exists(pngName))
            File.Delete(pngName);
          bmp.Save(pngName);
        }
      }
      else
        DebugLog.log("could not create PNG for " + wavName, enLogType.WARNING);
    }




    /// <summary>
    /// execute command in separate thread
    /// </summary>
    /// <param name="cmd"></param>
    public void executeCmd(string cmd, dlgVoid? callBackEnd)
    {
      _tempCmd = cmd;
      _callBackEnd = callBackEnd;
      Thread thr = new Thread(threadExecCmd);
      thr.Start();
    }

    public void threadExecCmd()
    {
      _scripter.execCmd(_tempCmd);
      if (_callBackEnd != null)
      {
        _callBackEnd();
        _callBackEnd = null;
      }
    }

    public void cancelScript()
    {
      _scripter.cancelExecution();
      DebugLog.log("script execution cancelled manually", enLogType.INFO);
    }

    public void editScript(string path)
    {
      string exe = AppParams.Inst.ExeEditor;
      string scriptName;
      if (!System.IO.Path.IsPathRooted(path))
        scriptName = System.IO.Path.Combine(AppParams.Inst.ScriptInventoryPath, path);
      else
        scriptName = path;
      string args = scriptName;
      _proc.launchCommandLineApp(exe, null, "", false, args, true, false);
    }

    /// <summary>
    /// cut out the selected part of the recording in the zoom view and update the project
    /// </summary>
    public enCutResult cutOut()
    {
      PrjBase? prj = CurrentlyOpen;
      string name = _zoom.Analysis.Name;
      enCutResult retVal = _zoom.cutOut(prj);
      if (retVal == enCutResult.DELETE_FILE)
      {
        _zoom.Waterfall.stop();
        deleteFiles(new List<string> { prj?.findRecord(name)?.File ?? name });
      }
      else if (retVal == enCutResult.CALLS_REMOVED)
      {
        reloadReport(prj, name);
      }
      return retVal;
    }

    /// <summary>
    /// undo all changes since the recording was opened in the zoom view
    /// </summary>
    /// <param name="callsChanged">true: list of calls has changed</param>
    /// <returns>false: there is nothing to restore</returns>
    public bool undoZoomChanges(out bool callsChanged)
    {
      PrjBase? prj = CurrentlyOpen;
      bool retVal = _zoom.undoChanges(prj, out callsChanged);
      if (callsChanged)
        reloadReport(prj, _zoom.Analysis.Name);
      return retVal;
    }

    /// <summary>
    /// read the changed report. Afterwards zoom view and list of recordings have to use the new data,
    /// otherwise further changes would be lost
    /// </summary>
    private void reloadReport(PrjBase? prj, string wavName)
    {
      updateReport();
      AnalysisFile? file = prj?.Analysis.find(wavName);
      if (file != null)
        _zoom.Analysis = file;
      UpdateUi = true;
    }

    public void deleteFiles(List<string> files)
    {
      DebugLog.log("start deleting files", enLogType.INFO);
      _view.Prj?.writePrjFile();

      foreach (string f in files)
        deleteFile(f);

      if((_view.Prj != null) && (_view.Prj.ReportName != null) && (_view.Prj.Notes != null) && (_view.Prj.SummaryName != null))
        _view.Prj.Analysis?.save(_view.Prj.ReportName, _view.Prj.Notes, _view.Prj.SummaryName);
      else
        DebugLog.log("could not save report after deleting files, project or report name is null", enLogType.ERROR);
      DebugLog.log(files.Count.ToString() + " files deleted", enLogType.INFO);
    }

    public void removeDeletedWavsFromReport(string reportName)
    {
      if (_view.Prj?.Analysis != null)
        _view.Prj.Analysis.removeDeletedWavsFromReport(_view.Prj);
    }

    public int deleteFile(string wavName)
    {
      int retVal = 0;
      if ((_view.Prj != null) && _view.Prj.Ok)
      {
        string dirName = Path.Combine(_selectedDir, _view.Prj.WavSubDir);
        string delNameWav = System.IO.Path.GetFileName(wavName);
        string delNamePng = delNameWav.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_IMG);
        IEnumerable<string> delFilesWav = Directory.EnumerateFiles(dirName, delNameWav);
        IEnumerable<string> delFilesPng = Directory.EnumerateFiles(dirName, delNamePng);
        string destDir = Path.Combine(SelectedDir, AppParams.DIR_DEL);
        if (!Directory.Exists(destDir))
          Directory.CreateDirectory(destDir);
        foreach (string f in delFilesWav)
        {
          try
          {
            File.Copy(f, destDir + "/" + System.IO.Path.GetFileName(f));
            File.Delete(f);
            DebugLog.log("delete file " + f, enLogType.DEBUG);
          }
          catch
          {
            retVal = 1;
            DebugLog.log($"unable to remove file {f} from project", enLogType.ERROR);
          }
        }
        foreach (string f in delFilesPng)
        {
          try
          {
            File.Delete(f);
            DebugLog.log("delete file " + f, enLogType.DEBUG);
          }
          catch
          {
            retVal = 1;
            DebugLog.log($"unable to remove file {f} from project", enLogType.ERROR);
          }
        }

        _view.Prj.removeFile(wavName);
        _view.Prj.writePrjFile();
        if (_view.Prj.Analysis.IsEmpty == false)
          _view.Prj.Analysis.removeFile(_view.Prj.ReportName, wavName);
      }
      else
        retVal = 2;
      return retVal;
    }

    public void stopEvaluation()
    {
      if ((Prj != null) && (Prj.Ok))
      {
        if (AppParams.Inst.AllowMoreThanOneModel)
        {
          for (int i = 0; i < Prj.AvailableModelParams.Length; i++)
          {
            if ((i < _models.Count) && (Prj.AvailableModelParams[i].Enabled == true))
            {
              _models[i].stopClassification();
              DebugLog.log("evaluation of species stopped", enLogType.INFO);
            }
          }
        }
        else
          _models[Prj.SelectedModelIndex].stopClassification();
      }
    }

    public int getModelIndex(enModel modType)
    {
      int retVal = -1;
      for (int i = 0; i < _models.Count; i++)
      {
        if (modType == _models[i].Type)
        {
          retVal = i;
          break;
        }
      }
      return retVal;
    }

    public int getModelIndex(string modelName)
    {
      int retVal = -1;
      for (int i = 0; i < _models.Count; i++)
      {
        if (modelName == _models[i].Name)
        {
          retVal = i;
          break;
        }
      }
      return retVal;
    }
    /// <summary>
    /// evaluation of bat species
    /// </summary>
    public int evaluate(bool cli)
    {
      int retVal = 2;
      if ((Prj != null) && Prj.Ok)
      {
        if (AppParams.Inst.AllowMoreThanOneModel)
        {
          for (int i = 0; i < Prj.AvailableModelParams.Length; i++)
          {
            if ((i < _models.Count) && (Prj.AvailableModelParams[i].Enabled == true))
            {
              string path = Path.Combine(AppParams.Inst.ModelRootPath, Prj.AvailableModelParams[Prj.SelectedModelIndex].SubDir);
              if (Directory.Exists(path))
              {
                _models[i].cleanUpAnnotations(Prj);
                retVal = _models[i].classify(Prj, false, cli);
              }
              else
                DebugLog.log($"could not start classification, model {_models[Prj.SelectedModelIndex].Name} not installed!", enLogType.ERROR);
            }
          }
        }
        else
        {
          bool removeEmptyFiles = true;
          for (int i = 0; i < Prj.AvailableModelParams.Length; i++)
          {
            string report = Prj.getReportName(i);
            if (File.Exists(report))
              removeEmptyFiles = false;
          }
          string path = Path.Combine(AppParams.Inst.ModelRootPath, Prj.AvailableModelParams[Prj.SelectedModelIndex].SubDir);
          if (Directory.Exists(path))
          {
            _models[Prj.SelectedModelIndex].cleanUpAnnotations(Prj);
            retVal = _models[Prj.SelectedModelIndex].classify(Prj, removeEmptyFiles, cli);
          }
          else
            DebugLog.log($"could not start classification, model {_models[Prj.SelectedModelIndex].Name} not installed!", enLogType.ERROR);
        }
        _view.Prj?.writePrjFile();
      }
      DebugLog.log("evaluation of species done", enLogType.INFO);
      return retVal;
    }

    public BaseModel getClassifier(enModel type)
    {
      BaseModel retVal = new ModelBatDetect2(0);
      foreach (BaseModel m in _models)
      {
        if (type == m.Type)
        {
          retVal = m;
          break;
        }
      }
      return retVal;
    }

    /*
        public ModelParams[] getDefaultModelParams()
        {
          ModelParams[] retVal = new ModelParams[AppParams.Inst.Models.Count];
          for (int i = 0; i < AppParams.Inst.Models.Count; i++)
          {
            BaseModel c = getClassifier(AppParams.Inst.Models[i].ModelType);
            retVal[i] = new ModelParams()
            {
              Name = c.Name,
              Type = c.Type,
              Parameters = c.getDefaultModelParams(),
              DataSet = BaseModel.getDataSetItems(c.Type)[0],
              Enabled = (i == 0)
            };
          }
          return retVal;
        }
        */

    public int createReport(Project prj)
    {
      int retVal = 0;
      if (prj != null)
      {
        if (AppParams.Inst.AllowMoreThanOneModel)
        {
          for (int i = 0; i < prj.AvailableModelParams.Length; i++)
          {
            if ((i < _models.Count) && (prj.AvailableModelParams[i].Enabled == true))
            {
              retVal = _models[i].createReport(prj);
            }
          }
        }
        else
          retVal = _models[prj.SelectedModelIndex].createReport(prj);
      }
      return retVal;
    }



    private void initFilter()
    {
      _filter.Items.Clear();
      foreach (FilterParams p in AppParams.Inst.Filter)
      {
        FilterItem it = new FilterItem(_filter.Items.Count, p.Name, p.Expression);
        _filter.Items.Add(it);
      }
    }

    private bool tidyUpProject(DirectoryInfo dir, bool delWavs, bool pngs, bool delOrig, bool delAnn)
    {
      bool retVal = true;
      DebugLog.log($"tidying up {dir}...", enLogType.INFO);
      try
      {
        if (delWavs)
        {
          string delDir = Path.Combine(dir.FullName, AppParams.DIR_DEL);
          if (Directory.Exists(delDir))
          {
            Directory.Delete(delDir, true);
            DebugLog.log("deleted files permanently removed from project " + dir.Name, enLogType.INFO);
          }
        }
        if (delOrig)
        {
          string origDir = Path.Combine(dir.FullName, AppParams.DIR_ORIG);
          if (Directory.Exists(origDir))
          {
            Directory.Delete(origDir, true);
            DebugLog.log("original files permanently removed from project " + dir.Name, enLogType.INFO);
          }
        }
        if (delAnn)
        {
          Project prj = Project.createFrom(dir.FullName);
          string annDir = prj.getAnnotationDir();
          if (Directory.Exists(annDir))
          {
            Directory.Delete(annDir, true);
            DebugLog.log("AI annotation files permanently removed from project " + dir.Name, enLogType.INFO);
          }
          DirectoryInfo d = new DirectoryInfo(prj.getModelDir());
          if (Directory.Exists(d.FullName))
          {
            FileInfo[] files = d.GetFiles("*.bak");
            foreach (FileInfo f in files)
              File.Delete(f.FullName);
          }
        }
        if (pngs)
        {
          FileInfo[] files = dir.GetFiles("*.png");
          foreach (FileInfo file in files)
            File.Delete(file.FullName);
          string dirRecords = Path.Combine(dir.FullName, AppParams.DIR_WAVS);
          if (!Directory.Exists(dirRecords))
            dirRecords = dir.FullName;
          DirectoryInfo dirWavs = new DirectoryInfo(dirRecords);
          files = dirWavs.GetFiles("*.png");
          foreach (FileInfo file in files)
            File.Delete(file.FullName);
          DebugLog.log("PNG files deleted in project " + dir.FullName, enLogType.INFO);
        }
      }
      catch (Exception ex)
      {
        DebugLog.log($"error tidying up project {dir.FullName}, {ex.Message}", enLogType.ERROR);
        retVal = false;
      }
      return retVal;
    }

    private bool checkProjectMem(DirectoryInfo dir, ref int wavSpace, ref int pngSpace, ref int origSpace, ref int annSpace)
    {
      bool retVal = true;
      try
      {
        string delDir = Path.Combine(dir.FullName, AppParams.DIR_DEL);
        if (Directory.Exists(delDir))
        {
          DirectoryInfo d = new DirectoryInfo(delDir);
          foreach (FileInfo file in d.GetFiles())
            wavSpace += (int)(file.Length / 1024);
        }

        string origDir = Path.Combine(dir.FullName, AppParams.DIR_ORIG);
        if (Directory.Exists(origDir))
        {
          DirectoryInfo d = new DirectoryInfo(origDir);
          foreach (FileInfo file in d.GetFiles())
            origSpace += (int)(file.Length / 1024);
        }
        Project prj = Project.createFrom(dir.FullName);
        string annDir = prj.getAnnotationDir();
        if (Directory.Exists(annDir))
        {
          DirectoryInfo d = new DirectoryInfo(annDir);
          foreach (FileInfo file in d.GetFiles())
            annSpace += (int)(file.Length / 1024);
        }

        FileInfo[] files = dir.GetFiles("*.png");
        foreach (FileInfo file in files)
          pngSpace += (int)(file.Length / 1024);
        string dirRecords = Path.Combine(dir.FullName, AppParams.DIR_WAVS);
        if (!Directory.Exists(dirRecords))
          dirRecords = dir.FullName;

        DirectoryInfo dirWavs = new DirectoryInfo(dirRecords);
        files = dirWavs.GetFiles("*.png");
        foreach (FileInfo file in files)
          pngSpace += (int)(file.Length / 1024);
      }
      catch
      {
        retVal = false;
      }
      return retVal;
    }
    private bool crawlTidyUp(DirectoryInfo dir, bool delWavs, bool pngs, bool delOrig, bool delAnn)
    {
      if (!dir.Exists)
        return false;
      DirectoryInfo[] dirs = dir.GetDirectories();
      bool ok = true;
      if (Project.containsProject(dir, out bool zipped) != "")
        ok = tidyUpProject(dir, delWavs, pngs, delOrig, delAnn);
      else
      {
        foreach (DirectoryInfo d in dirs)
        {
          if (Project.containsProject(d, out zipped) != "")
            ok = tidyUpProject(d, delWavs, pngs, delOrig, delAnn);
          else
            ok = crawlTidyUp(d, delWavs, pngs, delOrig, delAnn);
          if (!ok)
            break;
        }
      }
      return ok;
    }

    private bool crawlCheckSpace(DirectoryInfo dir, ref int wavSpace, ref int pngSpace, ref int origSpace, ref int annSpace)
    {
      if (!dir.Exists)
        return false;

      DirectoryInfo[] dirs = dir.GetDirectories();

      bool ok = true;
      if (Project.containsProject(dir, out bool zipped) != "")
        ok = checkProjectMem(dir, ref wavSpace, ref pngSpace, ref origSpace, ref annSpace);
      else
      {
        foreach (DirectoryInfo d in dirs)
        {
          DebugLog.log($"checking for disk space to free in directory {d.FullName}", enLogType.INFO);
          if (Project.containsProject(d, out zipped) != "")
            ok = checkProjectMem(d, ref wavSpace, ref pngSpace, ref origSpace, ref annSpace);
          else
            ok = crawlCheckSpace(d, ref wavSpace, ref pngSpace, ref origSpace, ref annSpace);
          if (!ok)
            break;
        }
      }
      return ok;
    }


    public void cleanup(string root, bool delWavs, bool logs, bool pngs, bool delOrig, bool delAnn)
    {
      if (Directory.Exists(root))
      {
        DirectoryInfo dir = new DirectoryInfo(root);
        crawlTidyUp(dir, delWavs, pngs, delOrig, delAnn);
      }

      if (logs && Directory.Exists(AppParams.LogDataPath))
      {
        DirectoryInfo dir = new DirectoryInfo(AppParams.LogDataPath);
        foreach (FileInfo f in dir.GetFiles())
        {
          if (f.FullName != DebugLog.FileName)
            File.Delete(f.FullName);
        }
      }
    }

    public void backup(string root, string dest)
    {
      if (!Directory.Exists(root))
      {
        DebugLog.log($"backup source directory {root} does not exist", enLogType.ERROR);
        return;
      }
      if(!Directory.Exists(dest))
      {
        DebugLog.log($"backup destination directory {dest} does not exist", enLogType.ERROR);
        return;
      }
      bool isPrjDir = false;
      DirectoryInfo currentDir = new DirectoryInfo(root);
      DirectoryInfo[] dirs = currentDir.GetDirectories();
      foreach (DirectoryInfo d in dirs)
      {
        string srcDir = Path.Combine(root, d.Name);
        string destDir = Path.Combine(dest, d.Name);
        isPrjDir = (Project.containsProject(d, out bool zipped) != "");
        if (isPrjDir)
        {
          Task t = Project.backup(srcDir, destDir);
        }
        else
        {
          if (!Directory.Exists(destDir))
            Directory.CreateDirectory(destDir);
          backup(srcDir, destDir);
        }
      }
      if(!isPrjDir)
      {
        FileInfo[] files = currentDir.GetFiles();
        Utils.copyFiles(files, dest, false, true, true);
      }
    }

    public void checkMem(string root, out int wavSpace, out int logSpace, out int pngSpace, out int origSpace, out int annSpace)
    {
      wavSpace = 0;
      logSpace = 0;
      pngSpace = 0;
      origSpace = 0;
      annSpace = 0;
      if (Directory.Exists(root))
      {
        DirectoryInfo dir = new DirectoryInfo(root);
        crawlCheckSpace(dir, ref wavSpace, ref pngSpace, ref origSpace, ref annSpace);
      }

      if (Directory.Exists(AppParams.LogDataPath))
      {
        DirectoryInfo dir = new DirectoryInfo(AppParams.LogDataPath);
        foreach (FileInfo f in dir.GetFiles())
          logSpace += (int)(f.Length / 1024);
      }
    }



    public string[] getLastLogs(TimeSpan timeSpan)
    {
      DirectoryInfo dir = new DirectoryInfo(AppParams.LogDataPath);
      FileInfo[] files = dir.GetFiles("*.log");
      Array.Sort(files, delegate (FileInfo f1, FileInfo f2)
      {
        int res = (f1.LastWriteTime > f2.LastWriteTime) ? 1 : -1;
        if (f1.LastWriteTime == f2.LastWriteTime)
          res = 0;
        return res;
      });

      List<string> retVal = new List<string>();
      DateTime now = DateTime.Now;
      for (int i = files.Length - 1; i >= 0; i--)
      {
        FileInfo f = files[i];
        retVal.Add(f.FullName);
        if ((now - f.LastWriteTimeUtc) > timeSpan)
          break;
      }
      return retVal.ToArray();
    }

    public string[] getInstallationLogs()
    {
      DirectoryInfo dir = new DirectoryInfo(AppParams.LogDataPath);
      FileInfo[] files = dir.GetFiles("*.inst_log");
      string[] retVal = new string[files.Length];
      for (int i = 0; i < files.Length; i++)
      {
        retVal[i] = files[i].FullName;
      }
      return retVal;
    }

    public void sendEmail(string receiver, string subject, string body, string[] files)
    {
      try
      {
        using MailMessage mailMessage = new MailMessage("me@my.home", AppParams.ERROR_RECIPIENT, subject, body);
        mailMessage.IsBodyHtml = false;
        for(int i = 0; i < files.Length; i++)
          mailMessage.Attachments.Add(new Attachment(files[i]));

        string f = "report_" + DateTime.Now.ToString("yyMMddhhmmss") + ".eml";
        string filename = Path.Combine(AppParams.LogDataPath, f);
        if (File.Exists(filename))
          File.Delete(filename);
        mailMessage.Save(filename);

        // UseShellExecute is needed to open a document with the assigned application
        Process.Start(new ProcessStartInfo(filename) { UseShellExecute = true });
      }
      catch (Exception ex)
      {
        DebugLog.log($"unable to send error report: {ex.ToString()}\n Perhaps no standard mail client defined?", enLogType.ERROR);
      }
    }

    /// <returns>true if the project was created</returns>
    public bool createProject(PrjInfo info, bool inspect, bool cli)
    {
      bool ok = false;
      if (info.IsProjectFolder)
        ok = Project.copyFromBatspy(info, info.ModelParams);
      else
        ok = Project.createPrjFromWavs(info, info.ModelParams);
      if (!ok)
      {
        App.Model.Status.State = enAppState.IDLE;
        return false;
      }
      string prjPath = Path.Combine(info.DstDir, info.Name);
      DirectoryInfo dir = new DirectoryInfo(prjPath);
      initProject(dir, false);
      if (this.Prj?.Ok == true)
      {
        if (inspect)
        {
          Status.Msg = BatInspector.Properties.MyResources.MainWindowMsgClassification;
          evaluate(cli);
          initProject(dir, false);  // re init project to take deleted files into account
        }
        if (Prj.Records.Count > info.MaxFileCnt)
        {
          double prjCnt = (double)Prj.Records.Count / info.MaxFileCnt;
          if (prjCnt > (int)prjCnt)
            prjCnt += 1;
          List<string> prjs = Project.splitProject(Prj, (int)prjCnt, Regions, info.ModelParams, DefaultModelParams.Length);
          initProject(new DirectoryInfo(prjs[0]), false);
          // remove src project
          Directory.Delete(prjPath, true);
        }
        if (!cli)
          Prj.ReloadInGui = true;
      }
      return true;
    }

    public bool checkInstalltionComponent(enInstComp comp)
    {
      bool retVal = false;
      bool ret1, ret2, ret3, ret4;
      switch (comp)
      {
        case enInstComp.MAIN:
          ret1 = Directory.Exists(AppParams.AppDataPath);
          if (!ret1)
            DebugLog.log("MainApplication: Application data path not found", enLogType.ERROR);
          ret2 = File.Exists(AppDomain.CurrentDomain.BaseDirectory + AppParams.HELP_FILE_DE);
          if (!ret2)
            DebugLog.log("MainApplication: Help files not found", enLogType.ERROR);
          ret3 = Directory.Exists(AppDomain.CurrentDomain.BaseDirectory + "/de");
          if (!ret3)
            DebugLog.log("MainApplication: Ressource files not found", enLogType.ERROR);
          ret4 = Directory.Exists(AppParams.AppDataPath + "/dat");
          if (!ret4)
            DebugLog.log("MainApplication: additional application data not found", enLogType.ERROR);
          retVal = ret1 && ret2 && ret3 && ret4;
          break;

        case enInstComp.BAT_DETECT2:
          ret1 = File.Exists(AppParams.AppDataPath + "/models/bd2/run.bat");
          if (!ret1)
            DebugLog.log("BatDetect2: start script not found", enLogType.ERROR);
          ret2 = Directory.Exists(AppParams.AppDataPath + "/models/bd2/_venv");
          if (!ret2)
            DebugLog.log("BatDetect2: virtual environment missing", enLogType.ERROR);
          ret3 = Directory.Exists(AppParams.AppDataPath + "/models/bd2/batdetect2/models");
          if (!ret3)
            DebugLog.log("BatDetect2: models missing", enLogType.ERROR);
          retVal = ret1 && ret2 && ret3;
          break;

        case enInstComp.BIRDNET:
          ret1 = File.Exists(AppParams.AppDataPath + "/models/birdnet/run.bat");
          if (!ret1)
            DebugLog.log("BirdNET: start script not found", enLogType.ERROR);
          ret2 = Directory.Exists(AppParams.AppDataPath + "/models/birdnet/_venv");
          if (!ret2)
            DebugLog.log("BirdNET: virtual environment missing", enLogType.ERROR);
          ret3 = Directory.Exists(AppParams.AppDataPath + "/models/birdnet/birdnet_analyzer");
          if (!ret3)
            DebugLog.log("Birdnet: python scripts missing", enLogType.ERROR);
          retVal = ret1 && ret2 && ret3;
          break;

        case enInstComp.BATTY_BIRDNET:
          ret1 = File.Exists(AppParams.AppDataPath + "/models/bbnet/run.bat");
          if (!ret1)
            DebugLog.log("Batty BirdNET: start script not found", enLogType.ERROR);
          ret2 = Directory.Exists(AppParams.AppDataPath + "/models/bbnet/_venv");
          if (!ret2)
            DebugLog.log("Batty BirdNET: virtual environment missing", enLogType.ERROR);
          ret3 = Directory.Exists(AppParams.AppDataPath + "/models/bbnet/checkpoints");
          if (!ret3)
            DebugLog.log("Batty Birdnet: python scripts missing", enLogType.ERROR);
          retVal = ret1 && ret2 && ret3;
          break;

        case enInstComp.PYTHON:
          ret1 = Directory.Exists(AppDomain.CurrentDomain.BaseDirectory + "/python311");
          if (!ret1)
            DebugLog.log("Python: installation directory missing", enLogType.ERROR);
          ret2 = File.Exists(AppDomain.CurrentDomain.BaseDirectory + "/python311/python.exe");
          if (!ret2)
            DebugLog.log("Python: executable missing", enLogType.ERROR);
          ret3 = Directory.Exists(AppDomain.CurrentDomain.BaseDirectory + "/python311/Lib");
          if (!ret3)
            DebugLog.log("Python: libraries missing", enLogType.ERROR);
          retVal = ret1 && ret2 && ret3;
          break;
      }
      return retVal;
    }

  }


  public static class MailUtility
  {
    /// <summary>
    /// save an email to a file
    /// </summary>
    /// <param name="addUnsentHeader">true: the mail client shall open it as new message that can be edited and sent</param>
    public static void Save(this MailMessage message, string filename, bool addUnsentHeader = true)
    {
      // SmtpClient writes the mail to a file with a random name, therefore use an own directory
      string tmpDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
      Directory.CreateDirectory(tmpDir);
      try
      {
        using (SmtpClient client = new SmtpClient())
        {
          client.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
          client.PickupDirectoryLocation = tmpDir;
          client.Send(message);
        }

        using (FileStream dst = File.Create(filename))
        {
          if (addUnsentHeader)
            dst.Write(System.Text.Encoding.ASCII.GetBytes("X-Unsent: 1\r\n"));
          using (FileStream src = File.OpenRead(Directory.GetFiles(tmpDir)[0]))
            src.CopyTo(dst);
        }
      }
      finally
      {
        Directory.Delete(tmpDir, true);
      }
    }
  }
}
