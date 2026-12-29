/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2021-08-10                                       
 *   Copyright (C) 2023: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/

using BatInspector.Controls;
using BatInspector.Forms;
using BatInspector.Properties;
using libParser;
using libScripter;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Documents;
using System.Xml.Serialization;

namespace BatInspector
{
  public delegate void dlgTestRun();
  public struct TestRun
  {
    public dlgTestRun? dlg = null;
    public bool runOnStartup = false;

    public TestRun(dlgTestRun d, bool run)
    {
      dlg = d;
      runOnStartup = run;
    }
  }

  public class Tests
  {
    int _errors = 0;
    TestRun[] _tests;

    public Tests()
    {
      _tests = new TestRun[]
      {
        //    new TestRun(testBioAcoustics, false),
        new TestRun(testFft, false),
        new TestRun(testDenoising, false),
        new TestRun(testActivityDiagr, false),
        new TestRun(testSimCall, false),
        new TestRun(testReportModelBatdetect2, false),
        new TestRun(updateSummaries, false),
        new TestRun(() => adjustTimesInReport("F:/bat/2023/20230408_4_SW"), false),
        new TestRun(() => testCreatePrjInfoFiles("F:/bat/2023/20230408_4_SW", 49.7670333333333, 8.63353333333333), false),
        new TestRun(() => testQuery(), false),
        new TestRun(calcNoiseLevel, false),
        new TestRun(testSplitWavs, false),
        new TestRun(testCreatePngCpp, false),
        new TestRun(testGuano, false),
        new TestRun(testElekonBra, false),
        new TestRun(testMySql, false),
        new TestRun(testFlacImport, false),
        new TestRun(testCreateMicSpectrumFromNoiseFile, false),
        new TestRun(() => testSoundEditApplyFreqResponse("20250428_210228", 1.0), false),
        new TestRun(() => testSoundEditApplyFreqResponse("20250428_210836", 1.0), false),
        new TestRun(() => testSoundEditApplyFreqResponse("20250428_noise", 1.0), false),
      };
    }
         /*
        //checkIfWavFilesExist(); // not a test, a one time function
        //fixAnnotationIds(); // not a test, a one time function
        //testWriteModParams(); //not a test, a one time function
        //adjustJsonIds(); //not a test, a one time function
        //adjustJsonAnnotationCallsAtBorder(); //not a test, a one time function
        //updatePrjsInMySqlDb();
        //createSweep();
    */

    public int exec(bool all)
    {
      foreach (TestRun t in _tests)
      {
        if (all || t.runOnStartup)
          t.dlg?.Invoke();
      }
      
      if (_errors == 0)
      {
        DebugLog.clear();
        DebugLog.log("Tests passed", enLogType.INFO);
      }
      else
        DebugLog.log("Tests failed", enLogType.INFO);
      return _errors;
    }




  /*  private int testBioAcoustics()
    {
      //  string wavFile = "C:/Users/chrmu/bat/2022/20220816/Records/20220816_0027.wav";
      string wavFile = "C:/Users/chrmu/bat/2022/20220906/Records/20220906_0005.wav";
#pragma warning disable IDE0059 // Unnecessary assignment of a value
      ThresholdDetectItem[]items = BioAcoustics.analyzeCalls(wavFile, out int sampleRate, out double duration);
#pragma warning restore IDE0059 // Unnecessary assignment of a value
      return 0;
    }*/


    private void testSimCall()
    {
      List<FreqItem> l = new List<FreqItem>
      {
        new FreqItem(100000, 0, 0),
        new FreqItem(100000, 5e-3, 0),
        new FreqItem(95000, 7e-3, 0.02),
        new FreqItem(80000, 10e-3, 0.05),
        new FreqItem(60000, 15e-3, 0.08),
        new FreqItem(40000, 25e-3, 0.1),
        new FreqItem(25000, 28e-3, 0.08),
        new FreqItem(22000, 29e-3, 0),
        new FreqItem(22000, 500e-3, 0)
      };
      SimCall call = new SimCall(l);
      call.create(384000,"test.wav",true);
    }


    private void createSweep()
    {
      List<FreqItem> l = new List<FreqItem>
      {
        new FreqItem(1000, 0.0, 0.7),
        new FreqItem(1200, 0.1, 0.7),
        new FreqItem(1500, 0.2, 0.7),
        new FreqItem(1800, 0.3, 0.7),
        new FreqItem(2200, 0.4, 0.7),
        new FreqItem(2700, 0.5, 0.7),
        new FreqItem(3300, 0.6, 0.7),
        new FreqItem(3900, 0.7, 0.7),
        new FreqItem(4700, 0.8, 0.7),
        new FreqItem(5600, 0.9, 0.7),
        new FreqItem(6800, 1.0, 0.7),
        new FreqItem(8200, 1.1, 0.7),
        new FreqItem(10000, 1.2, 0.7),
        new FreqItem(12000, 1.3, 0.7),
        new FreqItem(15000, 1.4, 0.7),
        new FreqItem(18000, 1.5, 0.7),
        new FreqItem(22000, 1.6, 0.7),
        new FreqItem(27000, 1.7, 0.7),
        new FreqItem(33000, 1.8, 0.7),
        new FreqItem(39000, 1.9, 0.7),
        new FreqItem(47000, 2.0, 0.7),
        new FreqItem(56000, 2.1, 0.7),
        new FreqItem(68000, 2.2, 0.7),
        new FreqItem(82000, 2.3, 0.7),
        new FreqItem(100000, 2.4, 0.7),
        new FreqItem(120000, 2.5, 0.7),
        new FreqItem(150000, 2.6, 0.7),
        new FreqItem(180000, 2.7, 0.7),
      };
      SimCall call = new SimCall(l);
      call.create(384000, "f:\\prj\\BatInspector\\TestData\\out\\constsweep.wav", false);
      List<FreqItem> l2 = new List<FreqItem>
      {
        new FreqItem(1000, 0.0, 0.1),
        new FreqItem(1200, 0.1, 0.1),
        new FreqItem(1500, 0.2, 0.1),
        new FreqItem(1800, 0.3, 0.1),
        new FreqItem(2200, 0.4, 0.1),
        new FreqItem(2700, 0.5, 0.1),
        new FreqItem(3300, 0.6, 0.1),
        new FreqItem(3900, 0.7, 0.1),
        new FreqItem(4700, 0.8, 0.1),
        new FreqItem(5600, 0.9, 0.1),
        new FreqItem(6800, 1.0, 0.1),
        new FreqItem(8200, 1.1, 0.1),
        new FreqItem(10000, 1.2, 0.1),
        new FreqItem(12000, 1.3, 0.1),
        new FreqItem(15000, 1.4, 0.1),
        new FreqItem(18000, 1.5, 0.1),
        new FreqItem(22000, 1.6, 0.1),
        new FreqItem(27000, 1.7, 0.2),
        new FreqItem(33000, 1.8, 0.3),
        new FreqItem(39000, 1.9, 0.4),
        new FreqItem(47000, 2.0, 0.5),
        new FreqItem(56000, 2.1, 0.6),
        new FreqItem(68000, 2.2, 0.7),
        new FreqItem(82000, 2.3, 0.8),
        new FreqItem(100000, 2.4, 0.9),
        new FreqItem(120000, 2.5, 1.0),
        new FreqItem(150000, 2.6, 1.0),
        new FreqItem(180000, 2.7, 1.0),
      };
      SimCall call2 = new SimCall(l2);
      call2.create(384000, "f:\\prj\\BatInspector\\TestData\\out\\boostsweep.wav", false);
    }


    private void testReportModelBatdetect2()
    {
      List <SpeciesInfos> species = BatInfo.loadFrom("F:/BatInspector/dat").Species;
      ModelBatDetect2 model = new ModelBatDetect2(1);
      string WavDir = "G:\\bat\\2022\\20220326\\Records";
      string AnnotationDir = "G:\\bat\\2022\\20220326\\ann";
      string reportName = "G:\\bat\\2022\\20220326\\bd2\\report.csv";
      model.createReportFromAnnotations(0.5, species, WavDir, AnnotationDir, reportName, enRepMode.REPLACE, enMetaData.XML);
      ModelParams modelParams = App.Model.DefaultModelParams[App.Model.getModelIndex(AppParams.Inst.DefaultModel)];
      Project prj = new Project(false, modelParams, App.Model.DefaultModelParams.Length);
      Analysis a = new Analysis(false, enModel.BAT_DETECT2);
      a.read(reportName, App.Model.DefaultModelParams, prj.MetaData);
      a.save(reportName, prj.Notes, prj.SummaryName);
    }

    private void testQuery()
    {
      string srcDir = "D:\\bat\\2023\\Ententeich";
      string dstDir = "D:\\bat\\Queries";
      string name = "test";
      string query = "(FreqMin > 18000) && (FreqMin < 21000) && (SpeciesAuto == \"NLEI\")";
      ModelParams modelParams = App.Model.DefaultModelParams[App.Model.getModelIndex(AppParams.Inst.DefaultModel)];
      Query qry = new Query(name, srcDir, dstDir, query,  
                            modelParams, App.Model.DefaultModelParams.Length);
      qry.evaluate();      
    }

    private void updateSummaries()
    {
      string rootDir = "G:/bat/2023";
      DirectoryInfo dirInfo = new DirectoryInfo(rootDir);
      foreach (DirectoryInfo subDir in dirInfo.GetDirectories())
      {
        string repName = Project.containsReport(subDir, enModel.BAT_DETECT2, App.Model.DefaultModelParams[0], out string summaryName);
        if (repName != "")
        {
          ModelParams modelParams = App.Model.DefaultModelParams[App.Model.getModelIndex(AppParams.Inst.DefaultModel)];
          Project p = new Project(false, modelParams, App.Model.DefaultModelParams.Length);
          Analysis a = new Analysis(false, enModel.BAT_DETECT2);
          a.read(repName, App.Model.DefaultModelParams, p.MetaData);
          string sumName = repName.Replace(AppParams.PRJ_REPORT, AppParams.PRJ_SUMMARY);
          a.createSummary(sumName, p.Notes);
        }
      }
    }

    private void testCreatePrjInfoFiles(string prjName, double lat, double lon)
    {
      PrjInfo i = new PrjInfo();
      i.Latitude = lat;
      i.Longitude = lon;
      DirectoryInfo dirInfo = new DirectoryInfo(prjName);
      App.Model.initProject(dirInfo, false);
      App.Model.Prj.createXmlInfoFiles(i);
    }


    private void testFft()
    {
      uint size = 256;
      double[] samples = new double[size];
      int scale = 100;
      Random random = new Random();
      Csv src = new Csv();
      for (int i = 0; i < size; i++)
      {
        double phi = 5.0 * 2 * Math.PI * i / size;
        samples[i] = Math.Cos(phi) * scale + random.NextDouble() * scale / 30;
        src.addRow();
        src.setCell(i, 1, samples[i]);
      }
      src.saveAs("src.csv");
      int handle = BioAcoustics.getFft(size, enWIN_TYPE.HANN);
      double[] specC = BioAcoustics.calculateFftComplexOut(handle, samples);
      BioAcoustics.applyBandpassFilterComplex(ref specC, 2, 10, 256);
      handle = BioAcoustics.getFft(size, enWIN_TYPE.HANN);
      double[] reversed = BioAcoustics.calculateFftReversed(handle, specC);
      Csv csv = new Csv();
      for (int i = 0; i < reversed.Length; i++)
      {
        csv.addRow();
        csv.setCell(i + 1, 1, reversed[i]);
      }
      csv.saveAs("test.csv");
    }

    private void testDenoising()
    {
      WavFile w = new WavFile();
      string file = AppParams.DriveLetter + "bat\\d\\2023\\Seeheim\\Ententeich\\20230520_SW\\Records\\JA_N_20230520_212801.wav";
      
      w.readFile(file);
      SoundEdit result = new SoundEdit((int)w.FormatChunk.Frequency, w.AudioSamples.Length);
      result.copySamples(w.AudioSamples);
      result.FftForward();
      result.bandpass(15000, 40000);
      result.FftBackward();
      string newName = file.ToLower().Replace(".wav", "_edit.wav");
      result.saveAs(newName, "Records");
    }

    private void testSoundEditApplyFreqResponse(string name, double softening)
    {
      WavFile w = new WavFile();

      string prjDir = "F:\\prj\\BatInspector\\TestData\\wavTest";
      string wavDir = prjDir;
      string file = wavDir + "\\" + name + ".wav";
      string newFile = wavDir + "\\" + name + "_new.wav";
      string prjFile = prjDir + "\\20250428_BAT.batspy";
      w.readFile(file);
      SoundEdit result = new SoundEdit((int)w.FormatChunk.Frequency, w.AudioSamples.Length);
      result.copySamples(w.AudioSamples);

      string xml = File.ReadAllText(prjFile);
      TextReader reader = new StringReader(xml);
      XmlSerializer ser = new XmlSerializer(typeof(BatExplorerProjectFile));
      BatExplorerProjectFile? batExplorerPrj = (BatExplorerProjectFile?)ser.Deserialize(reader);
      assert("batExplorerPrj != null", batExplorerPrj != null); 
      result.applyFreqResponse(batExplorerPrj!.Microphone!.FrequencyResponse, softening);
      
      WavFile outFile = new WavFile();
      outFile.createFile(1, (int)w.FormatChunk.Frequency, 0, result.Samples.Length - 1, result.Samples);
      outFile.saveFileAs(newFile);
    }

    private void testCreateMicSpectrumFromNoiseFile()
    {
      WavFile w = new WavFile();
      string prjDir = "F:\\prj\\BatInspector\\TestData\\wavTest";
      string wavDir = prjDir;
      string file = wavDir + "\\20250428_noise.wav";
      string prjFile = prjDir + "\\20250428_BAT.batspy";
      string micFile = prjDir + "\\testMicResponse.txt";
      w.readFile(file);
      SoundEdit result = new SoundEdit((int)w.FormatChunk.Frequency, w.AudioSamples.Length);
      result.copySamples(w.AudioSamples);

      FreqResponseRecord[] r=  result.createMicSpectrumFromNoiseFile();
      string xml = File.ReadAllText(prjFile);
      TextReader reader = new StringReader(xml);
      XmlSerializer ser = new XmlSerializer(typeof(BatExplorerProjectFile));
      BatExplorerProjectFile? batExplorerPrj = (BatExplorerProjectFile?)ser.Deserialize(reader);
      assert("batExplorerPrj != null", batExplorerPrj != null);
      batExplorerPrj!.Microphone!.FrequencyResponse = r;

      TextWriter writer = new StreamWriter(prjFile);
      ser.Serialize(writer, batExplorerPrj);
      writer.Close();

      string text = "";
      foreach (FreqResponseRecord rec in r)
      {
        text += $"{rec.Frequency.ToString("0.0", CultureInfo.InvariantCulture)}, {rec.Amplitude.ToString("0.0", CultureInfo.InvariantCulture)}\n".ToString(System.Globalization.CultureInfo.InvariantCulture);
      }
      File.WriteAllText(micFile, text);
    }



    private void calcNoiseLevel()
    {
      WavFile w = new WavFile();
      w.readFile("F:\\bat\\d\\2023\\TestRecording\\20230715\\Records\\20230715_224211.wav");
      double v = w.calcEffVoltage(0.1, 0.3);
      double db = Math.Log10(v) * 20;
      w.readFile("G:\\bat\\2023\\TestRecording\\20230715\\Records\\20230716_170418.wav");
      v = w.calcEffVoltage(0.1, 0.3);
      db = Math.Log10(v) * 20;
      w.readFile("G:\\bat\\2023\\TestRecording\\20230715\\Records\\20230716_171555.wav");
      v = w.calcEffVoltage(0.1, 0.3);
      db = Math.Log10(v) * 20;
       
      /* result for Rev B:
       * -80dB for ADC only (shortcut pin 3-5 header to analog board
       * -73dB for analog board (shortcut mic input on sub-D)
       * -57dB for mic pre amp (shortcut mic input on pre amp)
       */
    }

    private void adjustTimesInReport()
    {
      string rootDir = "G:/bat/2023";
      DirectoryInfo dirInfo = new DirectoryInfo(rootDir);
      foreach (DirectoryInfo subDir in dirInfo.GetDirectories())
      {
        string repName = Project.containsReport(subDir, enModel.BAT_DETECT2, App.Model.DefaultModelParams[0], out string summaryName);
        if (repName != "")
        {
          App.Model.initProject(subDir, false);
          foreach(AnalysisFile f in App.Model.Prj.Analysis.Files)
          {
            BatRecord rec = PrjMetaData.retrieveMetaData(App.Model.Prj, f.Name);
            foreach(AnalysisCall c in f.Calls)
              c.setString(Cols.REC_TIME, rec.DateTime);
          }
          App.Model.Prj.Analysis.save(App.Model.Prj.ReportName, App.Model.Prj.Notes, App.Model.Prj.SummaryName);
        }
      }
    }


    private void adjustJsonAnnotationCallsAtBorder()
    {
      string dirName = "F:\\bat\\trainingBd2\\ann";
      DirectoryInfo dir = new DirectoryInfo(dirName);
      FileInfo[] files = dir.GetFiles();
      int count = 0;
      int countEcho = 0;
      int countSocial = 0;
      foreach (FileInfo file in files)
      {
        Bd2AnnFile? f = Bd2AnnFile.loadFrom(file.FullName);
        if (f == null)
          continue;
        foreach (Bd2Annatation a in f.Annatations)
        {
          if(a.Event == "Echolocation")
            countEcho++;
          if(a.Event == "Social")
            countSocial++;
          if ((a.start_time < 0.0001) && (a.Event == "Echolocation") && (a.Class.ToLower() == "unknown"))
          {
            count++;
            a.Class = "Bat";
            DebugLog.log("file " + f.id + "1st call: " + a.Event + ", " + a.Class, enLogType.INFO);
          }
          if (((f.duration - a.end_time) < 0.0001) && (a.Event == "Echolocation") && (a.Class.ToLower() == "unknown"))
          {
            count++;
            a.Class = "Bat";
            DebugLog.log("file " + f.id + "last call: " + a.Event + ", " + a.Class, enLogType.INFO);
          }
        }
      //  f.save();
      }
      DebugLog.log("echolocation: "+ countEcho.ToString() + "social: " + countSocial.ToString() + " edge cases:" + count.ToString(), enLogType.INFO);
      
    }

    private void adjustTimesInReport(string prjName)
    {
      DirectoryInfo subDir = new DirectoryInfo(prjName);
      
      string repName = Project.containsReport(subDir, enModel.BAT_DETECT2, App.Model.DefaultModelParams[0], out string summaryName);
      if (repName != "")
      {
        App.Model.initProject(subDir, false);
        foreach (AnalysisFile f in App.Model.Prj.Analysis.Files)
        {
          BatRecord rec = PrjMetaData.retrieveMetaData(App.Model.Prj, f.Name);
          foreach (AnalysisCall c in f.Calls)
            c.setString(Cols.REC_TIME, rec.DateTime);
        }
        App.Model.Prj.Analysis.save(App.Model.Prj.ReportName, App.Model.Prj.Notes, App.Model.Prj.SummaryName);
      }
    }



    private void testActivityDiagr()
    {
      string bmpName = "F:\bat\bmptest.bmp";
      frmActivity frm = new frmActivity(bmpName);
      frm.Show();
      frm.setup();
      int ticksPerHour = 60 / 5;
      ActivityData data = new ActivityData(ticksPerHour);
      data.StartDate = new DateTime(2024, 3, 25);
      data.EndDate = new DateTime(2024, 6, 25);
      DateTime currDay = data.StartDate;
      int d = 0;
      while(currDay < data.EndDate)
      {
        int t = 24 * ticksPerHour;
        DailyActivity dailyData = new DailyActivity(currDay, ticksPerHour);
        data.Add(dailyData);
        for(int h = 0; h < t; h++)
        {
          int val = 0;
          if(h < 6 * ticksPerHour)
            val = 5 + (12 * ticksPerHour - 2*h);
          else if(h > 20 * ticksPerHour)
            val = 2 + h - 19 * ticksPerHour;
          data.Days[d].Counter[h] = val;
        }
        d++;
        currDay = currDay.AddDays(1);
      }
      frm.createPlot(data);
    }

    private void testWriteModParams()
    {
      ModelParams[] mp = new ModelParams[2];
      mp[0] = new ModelParams();
      mp[0].Name = "BatDetect2";
      mp[0].Type = enModel.BAT_DETECT2;
      mp[0].DataSet = "UK_Bat_Species";
      mp[0].Enabled = true;
      mp[0].Parameters = new ModelParItem[1];
      mp[0].Parameters[0] = new ModelParItem()
      {
        Name = "minimal Probability",
        Type = enDataType.DOUBLE,
        Decimals = 2,
        Value = "0.5"
      };
      mp[0].AvailableDataSets = new string[1];
      mp[0].AvailableDataSets[0] = "UK_Bat_Species";

      mp[1] = new ModelParams();
      mp[1].Name = "BattyBirdNET";
      mp[1].Type = enModel.BATTY_BIRD_NET;
      mp[1].DataSet = "BattyBirdNET-Bavaria-256kHz";
      mp[1].Enabled = false; 
      
      mp[1].Parameters = new ModelParItem[2];
      mp[1].AvailableDataSets = new string[15];
      mp[1].AvailableDataSets[0] = "BattyBirdNET-Bavaria-256kHz";
      mp[1].AvailableDataSets[1] = "BattyBirdNET-Bavaria-144kHz";
      mp[1].AvailableDataSets[2] = "BattyBirdNET-EU-256kHz";
      mp[1].AvailableDataSets[3] = "BattyBirdNET-EU-144kHz";
      mp[1].AvailableDataSets[4] = "BattyBirdNET-MarinCounty-256kHz";
      mp[1].AvailableDataSets[5] = "BattyBirdNET-MarinCounty-144kHz";
      mp[1].AvailableDataSets[6] = "BattyBirdNET-Scotland-256kHz";
      mp[1].AvailableDataSets[7] = "BattyBirdNET-Scotland-144kHz";
      mp[1].AvailableDataSets[8] = "BattyBirdNET-SouthWales-256kHz";
      mp[1].AvailableDataSets[9] = "BattyBirdNET-Sweden-256kHz";
      mp[1].AvailableDataSets[10] = "BattyBirdNET-Sweden-144kHz";
      mp[1].AvailableDataSets[11] = "BattyBirdNET-UK-256kHz";
      mp[1].AvailableDataSets[12] = "BattyBirdNET-UK-144kHz";
      mp[1].AvailableDataSets[13] = "BattyBirdNET-USA-256kHz";
      mp[1].AvailableDataSets[14] = "BattyBirdNET-USA-144kHz";

      mp[1].Parameters[0] = new ModelParItem()
      {
        Name = "minimal Probability",
        Type = enDataType.DOUBLE,
        Decimals = 2,
        Value = "0.5"
      };
      mp[1].Parameters[1] = new ModelParItem()
      {
        Name = "Sensitivity",
        Type = enDataType.DOUBLE,
        Decimals = 2,
        Value = "1.0"
      };

      BaseModel.writeModelParams(mp, "F:\\batInspector\\dat\\default_model_params.xml");
    }

    private void testSplitWavs()
    {
      string path = "F:/prj/BatInspector/TestData/wavTest";
      string wavName = path + "/Eptesicus_serotinus_Ski0113_S1_From2475052ms_To2501559ms.wav";
      string jsonName = path + "/Eptesicus_serotinus_Ski0113_S1_From2475052ms_To2501559ms.wav.json";
      double splitLengh = 0.7;
      WavFile.splitWav(wavName, splitLengh, true);
      Bd2AnnFile.splitAnnotation(jsonName, splitLengh, true);
    }

    private void testCreatePngCpp()
    {
      string path = "F:/prj/BatInspector/TestData/wavTest";
      string wavName = path + "/Eptesicus_serotinus_Ski0113_S1_From2475052ms_To2501559ms.wav";
//      WavFile wav = new WavFile();
//      wav.readFile(wavName);
      BioAcoustics.setColorTable();
      Stopwatch sw = new Stopwatch();
      sw.Start();
      BioAcoustics.createPngFromWav(wavName, 1024, 512, 70);
      string pngName = path + "/Eptesicus_serotinus_Ski0113_S1_From2475052ms_To2501559ms_part.png";
      BioAcoustics.createPngFromWavPart(wavName, pngName, 1, 1.5, 0, 200, 1024, 512, 70);
      sw.Stop();
    }

    private void crawlDir(string dir, int sel, string loc, string prjCreator)
    {
      DirectoryInfo dInfo = new DirectoryInfo(dir);
      DirectoryInfo[] dirs = dInfo.GetDirectories();
      foreach (DirectoryInfo d in dirs)
        crawlDir(d.FullName, sel, loc, prjCreator);

      FileInfo[] fileInfo = dInfo.GetFiles("*.batspy");
      if (fileInfo.Length == 0)
        fileInfo = dInfo.GetFiles("*.bpr");
      if (fileInfo.Length > 0)
      {
        ModelParams modelParams = App.Model.DefaultModelParams[App.Model.getModelIndex(AppParams.Inst.DefaultModel)];
        Project prj = new Project(false, modelParams, App.Model.DefaultModelParams.Length);
        prj.readPrjFile(dir);
        prj.Analysis.read(prj.ReportName, App.Model.DefaultModelParams, prj.MetaData);
        switch (sel)
        {
          case 0:
            App.Model.MySQL.DbBats.addProjectToDb(prj, false);
            DebugLog.log($"adding project: {prj.PrjDir}", enLogType.INFO);
            break;
          case 1:
            App.Model.MySQL.DbBats.updateTableProjects(prj);
            DebugLog.log($"updating project: {prj.PrjDir}", enLogType.INFO);
            break;
          case 2:
            prj.Location = loc;
            prj.CreatedBy = prjCreator;
            prj.writePrjFile();
            DebugLog.log($"write prj: {dir}", enLogType.INFO);
            _errors = 1;
            break;
        }
      }
    }
    public void updatePrjsInMySqlDb()
    {
      App.Model.MySQL.connect("localhost", "bat_calls", "root", "root");
      string startDir = "F:\\bat\\2024";
      crawlDir(startDir,0,"", "");
    }

    private void testMySql()
    {
      string prjPath = "F:\\bat\\2025\\D\\DA\\GehabornerHof1\\20250703_BAT";
      string analysisFile = Path.Combine(prjPath, "bd2", "report.csv");
      string deviceName = "BS40_E_0001";
      string fileId = "BS40_E_0001_20250703_215826";
      string callId = "BS40_E_0001_20250703_215826_001";
      DataBase db = new DataBase();
      int res =db.connect("localhost", "playground", "root", "root");
      assert("testMySql: connect", res == 0);
      Project prj = new Project(false, App.Model.DefaultModelParams[0], App.Model.DefaultModelParams.Length, AppParams.DIR_WAVS);
      prj.readPrjFile(prjPath);
      prj.Analysis.read(analysisFile, prj.AvailableModelParams, enMetaData.XML);
      res = db.DbBats.addPrjToTableProjects(prj, false);
      assert("testMySql: addPrj", res == 0);

      res = db.DbBats.addFile(deviceName, prj.PrjId, prj.Analysis.Files[0]);
      assert("testMySql: addFile", res == 0);

      List<sqlRow> q = db.execQuery($"SELECT * FROM files WHERE id='{fileId}';");
      assert("testMySql: query file", q[0].Fields[1].getString() == prj.PrjId);

      res = db.DbBats.updateFile(deviceName, prj.Analysis.Files[0]);
      assert("testMySql: updateFile", res == 0);

//      q = db.execQuery($"SELECT * FROM files WHERE id='{fileId}';");
//      assert("testMySql: query file", q[0].Fields[1].getString() == "AAA");

      res = db.DbBats.addCall(fileId, prj.Analysis.Files[0].Calls[0]);
      assert("testMySql: addCall", res == 0);

      res = db.DbBats.updateCall(callId, prj.Analysis.Files[0].Calls[0]);
      assert("testMySql: updateFile", res == 0);

      res = db.DbBats.deleteCall(callId);
      assert("testMySql: deletRow from calls", res == 0);

      res = db.DbBats.deleteFileFromTable(fileId);
      assert("testMySql: deletRow from files", res == 0);

      res = db.DbBats.deletePrjFromTable(prj.PrjId);
      assert("testMySql: deletRow from prj", res == 0);

//      res = db.addProjectToDb(prj);
//      assert("testMySql: addProjectToDb", res == 0);

      db.disconnect();
    }

   

    private void checkIfWavFilesExist()
    {
      string root = "F:\\bat\\trainingBd2";
      string[] files = Directory.GetFiles(Path.Combine(root, "ann"), "*.json");
      foreach (string fileName in files)
      {
        Bd2AnnFile? file = Bd2AnnFile.loadFrom(fileName);
        if (file != null)
        {
          string wavFile = Path.Combine(root, "wav", file.id);
          if (!File.Exists(wavFile))
          {
            _errors++;
            DebugLog.log($"file not existing: {wavFile} ", enLogType.ERROR);
          }
        }
        else
        {
          _errors++;
          DebugLog.log("erroneous annotation File: {fileName}", enLogType.ERROR);
        }
      }
    }




    void testGuano()
    {
      string wavFile = "F:\\prj\\BatInspector\\TestData\\wavTest\\wav\\Eptesicus_serotinus_Ski0113_S1_From2475052ms_To2501559ms.wav";
      string target = "F:\\prj\\BatInspector\\TestData\\out\\guanoTest.wav";
      if (File.Exists(target))
        File.Delete(target);
      WavFile wav = new WavFile();
      wav.readFile(wavFile);
      BatRecord rec = new BatRecord()
      {
        DateTime = "2025-11-19T12:23:18",
        Firmware = "BatSpy 25-11-11",
        Humidity = "33",
        Temparature = "18.2",
        SN = "BS40_F_002",
        Samplerate = "384000",
        Duration = "2.001",
        GPS = new BatRecordGPS() { Position = "49.5  8.3566" },
        Trigger = new BatRecordTrigger() { Filter = "LP", Level = "-11.0", Frequency = "16", EventLength = "1.5" }
      };
      wav.addGuanoMetaData(rec, 1);
      wav.saveFileAs(target);

      WavFile testWav = new WavFile();
      testWav.readFile(target);
      assert("guano present1", testWav.Guano != null);
      assert("guano present2", wav.Guano != null);
      if ((testWav.Guano != null) && (wav.Guano != null))
      {
        assert("guano, count", testWav.Guano.Fields.Count == 13);
        GuanoItem? it = wav.Guano.getField("Timestamp");
        assert("guano, item 'Timestamp' present", (it != null));
        if (it != null)
        {
          assert("guano, timestamp", (it != null) && (it.Value == rec.DateTime));
          it = wav.Guano.getField("Firmware Version");
          assert("guano, firmware", (it != null) && (it.Value == rec.Firmware));
          it = wav.Guano.getField("Humidity");
          assert("guano, humidity", (it != null) && (it.Value == rec.Humidity));
          it = wav.Guano.getField("Temperature Ext");
          assert("guano, temperature", (it != null) && (it.Value == rec.Temparature));
          it = wav.Guano.getField("Loc Position");
          assert("guano, position", (it != null) && (it.Value == rec.GPS.Position));
        }
      }  
    }

    void testFlacImport()
    {
      WavFile wav = new WavFile();
 //      string flacName = "F:/prj/BatInspector/TestData/flac/t30khz.flac";
         string flacName = "F:/prj/BatInspector/TestData/flac/ops-202527_Bbar.flac";
      wav.importFlac(flacName, true);
    }

    void testElekonBra()
    {
      string braName = "F:\\prj\\BatInspector\\TestData\\20930002_20210322201008.bra";
      //      BatRecordBra bra = ElekonBra.read(braName);
      string speciesName = "Myotis daubentionii";
      string eventName = "Eventlocation";
      Bd2AnnFile annFile = ElekonBra.convertToBd2Ann(braName, 0.004, -2000, speciesName, eventName);
      annFile.saveAs(braName.Replace(".bra", ".wav.json"));
    }

    private void assert(string a, string exp)
    {
      if( a != exp)
      {
        DebugLog.log("assertion error: " + exp + " != " + a, enLogType.ERROR);
        _errors++;
      }
    }

    private void assert(string a, bool exp)
    {
      if (!exp)
      {
        DebugLog.log("assertion error: " + a, enLogType.ERROR);
        _errors++;
      }
    }
  }
}
