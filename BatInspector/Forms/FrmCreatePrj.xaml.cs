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
using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;

namespace BatInspector.Forms
{
  /// <summary>
  /// Interaction logic for FrmCreateXmlInfos.xaml
  /// </summary>
  public partial class FrmCreatePrj : Window
  {
    private PrjInfo _info;
    private bool _inspect;
    private bool _isProjectFolder = false;
    private int _widthLbl;
    private string _proposedLocFile = "";    // location file found in the source directory


    public FrmCreatePrj()
    {
      InitializeComponent();
      _info = new PrjInfo();
      _widthLbl = 260;
      _dtStart._lbl.Text = MyResources.CtlSumReportStartDate;
      _dtEnd._lbl.Text = MyResources.CtlSumReportEndDate;

      _ctlPrjName.setup(MyResources.frmCreatePrjName, Controls.enDataType.STRING, 0, _widthLbl, true);
      _ctlLat.setup(MyResources.Latitude, Controls.enDataType.STRING, 0, _widthLbl, true, initDlgAfterLatChanged);
      _ctlLat.setValue("49° 46.002 N");
      _ctlLon.setup(MyResources.Longitude, Controls.enDataType.STRING, 0, _widthLbl, true, initDlgAfterLonChanged);
      _ctlLon.setValue("8° 38.032 E");
      _ctlSrcFolder.setup(MyResources.frmCreatePrjSrcFolder, _widthLbl, true, "", initDailogAfterSelectingSrc);
      _ctlDstFolder.setup(MyResources.frmCreatePrjDstFolder, _widthLbl, true);
      _ctlMaxFiles.setup(MyResources.frmCreatePrjMaxFiles, Controls.enDataType.INT, 0, _widthLbl, true);
      _ctlMaxFiles.setValue(10000);
      _ctlMaxFileLen.setup(MyResources.frmCreatePrjMaxFileLen, Controls.enDataType.DOUBLE, 1, _widthLbl, true);
      _ctlMaxFileLen.setValue(5.0);
      _ctlPrjNotes.setup(MyResources.ctlPrjInfoNotes, Controls.enDataType.STRING, 0, _widthLbl, true);
      _ctlPrjNotes.setValue("");
      _ctlRecorderId.setup(MyResources.FrmCreatePrjUniqueRecorderID, enDataType.STRING, 0, _widthLbl, true);
      _ctlRecorderId.setValue("");
      _ctlCreator.setup(MyResources.frmCreatePrjCreator, enDataType.STRING, 0, _widthLbl, true);
      _ctlCreator.setValue("");
      _ctlLocation.setup(MyResources.frmCreatePrjLocation, enDataType.STRING, 0, _widthLbl, true);
      _ctlLocation.setValue("");
      _ctlGpxFile.setup(MyResources.frmCreatePrjSelectGpxFile, _widthLbl, false, "gpx Files (*.gpx)|*.gpx|All files(*.*)|*.*");
      _ctlGpxFile.IsEnabled = false;
      _rbGpxFile.IsChecked = false;
      _rbFixedPos.IsChecked = true;
      _cbOverwriteLoc.Visibility = Visibility.Hidden;
      _ctlModel.setup(BatInspector.Properties.MyResources.SetCatModel, 0, 70, 150, modelHasChanged);
      int modelIndex = App.Model.getModelIndex(AppParams.Inst.DefaultModel);
      ctlPrjInfo.initModelComboBox(_ctlModel._cb, App.Model.DefaultModelParams, modelIndex);
      _ctlDataSet.setup(BatInspector.Properties.MyResources.ctlModParDataSet, 0, 100, 200);
      string[] dataSetItems = App.Model.DefaultModelParams[modelIndex].AvailableDataSets;
      _ctlDataSet.setItems(dataSetItems);
      _ctlDataSet.setValue(App.Model.DefaultModelParams[modelIndex].DataSet);
      _ctlMetaData.setup("MetaData", 0, _widthLbl, 100);
      string[] metaItems = {"XML","Guano"};
      _ctlMetaData.setItems(metaItems);
      _ctlMetaData.SelectIndex = 0;
      setVisibilityTimeFilter();
      _cbRecursive.Click += _cbTimeFilter_Click;

      Screen? screen = System.Windows.Forms.Screen.PrimaryScreen;
      if (screen != null)
      {
        double maxHeight = screen.WorkingArea.Height;
        if (this.Height > (maxHeight - 100))
          this.Height = maxHeight - 100;
      }
      else
      {
        this.Height = 600;
      }
    }

    private void modelHasChanged(int index, string val)
    {
      int modelIndex = App.Model.getModelIndex(val);
      string[] dataSetItems = App.Model.DefaultModelParams[modelIndex].AvailableDataSets;
      _ctlDataSet.setItems(dataSetItems);
      _ctlDataSet.setValue(App.Model.DefaultModelParams[modelIndex].DataSet);
    }

    public void init()
    {
      _ctlLat.setValue("");
      _ctlLon.setValue("");
      _cbEvalPrj.IsChecked = true;
    }



    private void setVisibilityTimeFilter()
    {
      Visibility vis = _cbTimeFilter.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
      _dtStart.Visibility = vis;
      _dtEnd.Visibility = vis;
    }

    private static void showError(string text)
    {
      System.Windows.MessageBox.Show(text, MyResources.Error, MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private enLocSource getLocSource()
    {
      if (_rbGpxFile.IsChecked == true)
        return enLocSource.GPX;
      if (_rbKmlFile.IsChecked == true)
        return enLocSource.KML;
      if (_rbTxtFile.IsChecked == true)
        return enLocSource.TXT;
      return enLocSource.FIXED;
    }

    private void setLocSource(enLocSource source, string fileName)
    {
      _rbFixedPos.IsChecked = source == enLocSource.FIXED;
      _rbGpxFile.IsChecked = source == enLocSource.GPX;
      _rbKmlFile.IsChecked = source == enLocSource.KML;
      _rbTxtFile.IsChecked = source == enLocSource.TXT;
      _ctlGpxFile.setValue(fileName);
      btnRadioClick(null, null);
    }

    private bool isFixedPosNeeded()
    {
      return (getLocSource() == enLocSource.FIXED) && (!_isProjectFolder || (_cbOverwriteLoc.IsChecked == true));
    }

    private void initDlgAfterLatChanged(enDataType type, object? val)
    {
      if (!isFixedPosNeeded())
        return;
      if (!Project.parseLatitude(_ctlLat.getValue(), out _))
        showError(MyResources.LatitudeFormatError + _ctlLat.getValue());
      initDataSetFromPosition();
    }

    private void initDlgAfterLonChanged(enDataType type, object? val)
    {
      if (!isFixedPosNeeded())
        return;
      if (!Project.parseLongitude(_ctlLon.getValue(), out _))
        showError(MyResources.LongitudeFormatError + _ctlLon.getValue());
      initDataSetFromPosition();
    }

    private void initDataSetFromPosition()
    {
      if (Project.parseLatitude(_ctlLat.getValue(), out double lat) && Project.parseLongitude(_ctlLon.getValue(), out double lon))
        _ctlDataSet.setValue(BaseModel.getDefaultModel(App.Model.DefaultModelParams[_ctlModel.SelectIndex].Type, lat, lon));
    }

    private void initDailogAfterSelectingSrc()
    {
      if (!Directory.Exists(_ctlSrcFolder.getValue()))
        return;

      PrjSource src = new PrjSource(_ctlSrcFolder.getValue());
      _isProjectFolder = src.Project != null;
      _ctlPrjName.setValue(src.PrjName);
      _cbCorrectMic.IsEnabled = src.CanCorrectMic;
      if (!src.CanCorrectMic)
        _cbCorrectMic.IsChecked = false;
      _cbTimeFilter.IsChecked = false;
      _cbTimeFilter.IsEnabled = !_isProjectFolder;
      _ctlRecorderId.Visibility = _isProjectFolder ? Visibility.Collapsed : Visibility.Visible;
      _ctlRecorderId.setValue(_isProjectFolder ? "." : src.RecorderId);
      if (src.Project != null)
      {
        _ctlModel.SelectIndex = src.Project.SelectedModelIndex;
        _ctlDataSet.setItems(App.Model.DefaultModelParams[src.Project.SelectedModelIndex].AvailableDataSets);
        _ctlDataSet.setValue(src.Project.SelectedModelParams.DataSet);
        _ctlMetaData.SelectIndex = (int)src.Project.MetaData;
      }
      // a file selected by the user is kept, but not the one found in the previous source directory
      if ((src.LocFile != "") || ((_proposedLocFile != "") && (_ctlGpxFile.getValue() == _proposedLocFile)))
      {
        setLocSource(src.LocSource, src.LocFile);
        _proposedLocFile = src.LocFile;
      }
      enableGuiElements();
    }

    /// <summary>
    /// propose a time range including all recordings, the user can reduce it
    /// </summary>
    private void initTimeFilter()
    {
      if (!PrjSource.getTimeRange(_ctlSrcFolder.getValue(), _cbRecursive.IsChecked == true, out DateTime start, out DateTime end))
      {
        start = new DateTime(1950, 1, 1);
        end = new DateTime(2099, 12, 31);
      }
      _dtStart.init(start);
      _dtEnd.init(end);
    }

    private void enableGuiElements()
    {
      _ctlPrjName.IsEnabled = !_isProjectFolder;
      _ctlMetaData.IsEnabled = !_isProjectFolder;    // always taken from the source project
      _ctlPrjNotes.Visibility = Visibility.Visible;
      setVisibilityTimeFilter();
      _cbOverwriteLoc.Visibility = _isProjectFolder ? Visibility.Visible : Visibility.Hidden;
      _cbOverwriteLoc.IsChecked = !_isProjectFolder;
      enableLocationItems(!_isProjectFolder || (_cbOverwriteLoc.IsChecked == true));
    }

   
    private void _btnOk_Click(object sender, RoutedEventArgs e)
    {
      try
      {
        _info.Name = _ctlPrjName.getValue();
        _info.SrcDir = _ctlSrcFolder.getValue();
        _info.DstDir = _ctlDstFolder.getValue();
        _info.MaxFileCnt = _ctlMaxFiles.getIntValue();
        _info.MaxFileLenSec = _ctlMaxFileLen.getDoubleValue();
        _info.OverwriteLocation = _cbOverwriteLoc.IsChecked == true;
        _info.RemoveSource = _cbDelSrc.IsChecked == true;
        _info.CorrectMic = _cbCorrectMic.IsChecked == true;
        enLocSource locSource = getLocSource();
        _info.GpxFile = locSource != enLocSource.FIXED ? _ctlGpxFile.getValue() : "";
        _info.LocSourceGpx = locSource == enLocSource.GPX;
        _info.LocSourceKml = locSource == enLocSource.KML;
        _info.LocSourceTxt = locSource == enLocSource.TXT;
        _info.Location = _ctlLocation.getValue();
        _info.Creator = _ctlCreator.getValue();
        _info.Notes = _ctlPrjNotes.getValue();
        _inspect = _cbEvalPrj.IsChecked == true;
        _info.IsProjectFolder = _isProjectFolder;
        _info.ModelParams = App.Model.DefaultModelParams[_ctlModel.SelectIndex];
        _info.ModelParams.DataSet = _ctlDataSet.getValue();
        _info.MetaData = (enMetaData)_ctlMetaData.SelectIndex;
        _info.RecorderId = _ctlRecorderId.getValue();
        _info.IncludeSubDirs = _cbRecursive.IsChecked == true;
        bool filterTime = !_isProjectFolder && (_cbTimeFilter.IsChecked == true);
        _info.StartTime = filterTime ? _dtStart.DateTime : DateTime.MinValue;
        _info.EndTime = filterTime ? _dtEnd.DateTime : DateTime.MaxValue;

        if (!PrjSource.check(_info, _ctlLat.getValue(), _ctlLon.getValue(), out string errText))
        {
          showError(errText);
          return;
        }
        // the message 'Importing project...' is set in class Project, because there may be questions first
        App.Model.Status.State = enAppState.IMPORT_PRJ;
        Thread thr = new Thread(createProject);
        thr.Start();
        this.Visibility = Visibility.Hidden;
      }
      catch (Exception ex)
      {
        DebugLog.log("invalid project data, creation of project failed!: " + ex.ToString(), enLogType.ERROR);
      }
    }


    private void createProject()
    {
      try
      {
        App.Model.createProject(_info, _inspect, false);
      }
      catch(Exception ex)
      {
        DebugLog.log("error creating project: " + ex.ToString(), enLogType.ERROR);
        DebugLog.save();
        App.Model.Status.State = enAppState.IDLE;
      }
    }


    private void _btnCancel_Click(object sender, RoutedEventArgs e)
    {
      this.Visibility = Visibility.Hidden;
    }


    private void btnRadioClick(object? sender, RoutedEventArgs? e)
    {
      string oldVal = _ctlGpxFile.getValue();
      if(_rbGpxFile.IsChecked == true)
        _ctlGpxFile.setup(MyResources.frmCreatePrjSelectGpxFile, _widthLbl, false, "GPX Files (*.gpx)|*.gpx|All files(*.*)|*.*");
      if (_rbKmlFile.IsChecked == true)
        _ctlGpxFile.setup(MyResources.frmCreatePrjSelectKmlFile, _widthLbl, false, "KML Files (*.kml)|*.kml|All files(*.*)|*.*");
      if (_rbTxtFile.IsChecked == true)
        _ctlGpxFile.setup(MyResources.frmCreatePrjSelectTxtFile, _widthLbl, false, "TXT Files (*.txt)|*.txt|All files(*.*)|*.*");
      _ctlGpxFile.setValue(oldVal);
      _ctlGpxFile.IsEnabled = _rbFixedPos.IsChecked == false;
      _ctlLat.IsEnabled = _rbFixedPos.IsChecked == true;
      _ctlLon.IsEnabled = _rbFixedPos.IsChecked == true;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
      winUtils.hideCloseButton(new WindowInteropHelper(this).Handle);
    }

    private void _cbOverwriteLoc_Click(object sender, RoutedEventArgs e)
    {
      enableLocationItems(_cbOverwriteLoc.IsChecked == true);
    }

    private void enableLocationItems(bool en)
    {
      _ctlGpxFile.IsEnabled = en & (getLocSource() != enLocSource.FIXED);
      _ctlLat.IsEnabled = en & (_rbFixedPos.IsChecked == true);
      _ctlLon.IsEnabled = en & (_rbFixedPos.IsChecked == true);
      _rbGpxFile.IsEnabled = en;
      _rbKmlFile.IsEnabled = en;
      _rbTxtFile.IsEnabled = en;
      _rbFixedPos.IsEnabled = en;
    }

    // also called if the check box 'recursive' is clicked
    private void _cbTimeFilter_Click(object sender, RoutedEventArgs e)
    {
      if (_cbTimeFilter.IsChecked == true)
        initTimeFilter();
      setVisibilityTimeFilter();
    }
  }
}
