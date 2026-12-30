using BatInspector.Controls;
using BatInspector.Properties;
using libParser;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Navigation;

namespace BatInspector.Forms
{
  enum enVerifyState
  {
    SET_FSTART = 0,
    SET_FCHAR = 1,
    SET_FEND = 2,
    SET_FMK = 3,
    CLEAR = 4
  }

  /// <summary>
  /// Interaktionslogik für frmVerifySpecies.xaml
  /// </summary>
  public partial class frmVerifySpecies : Window
  {
    Sonogram? _sonogram;
    double _tMin, _tMax;
    double _fMin, _fMax;
    enVerifyState _state = enVerifyState.SET_FSTART;
    double _tStart;
    double _tChar;
    double _lat, _lon;
    double _tEnd;
    double _tMk;
    string[] _species = new string[0];
    double _range;

    public frmVerifySpecies()
    {
      InitializeComponent();
      _range = AppParams.Inst.GradientRange;
    }

    private void updateImage()
    {
      _sonogram?.createZoomViewFt(_tMin,_tMax, _fMin, _fMax, _range);
      if (_sonogram?.ImageFt != null)
        _img.Source = _sonogram.ImageFt;
    }

    public void setup(AnalysisCall? analysisCall, Sonogram? sono, double tMin, double tMax, double fMin, double fMax)
    {
      int lw = 260;

      _sonogram = sono;
      _tMin  = tMin;
      _tMax = tMax;
      _fMin = fMin;
      _fMax = fMax;
      _ctlCallType.setup(MyResources.frmVerifySpecies_CallCharcteristic, 0, lw, 120);
      _ctlFstart.setup(MyResources.frmVerify_Fstart, Controls.enDataType.DOUBLE, 1, lw, true);
      _ctlFend.setup(MyResources.frmVerfy_fEnd, Controls.enDataType.DOUBLE, 1, lw, true);
      _ctlFMk.setup(MyResources.frmVerify_fMk, Controls.enDataType.DOUBLE, 1, lw, true);
      _ctlFChar.setup(MyResources.frmVerify_fChar, Controls.enDataType.DOUBLE, 1, lw, true);
      _ctlCallInterval.setup(MyResources.ctlStatCallInterval, enDataType.DOUBLE, 1, lw, true);
      _ctlDuration.setup($"{MyResources.ctlStatDuration} [ms]", enDataType.DOUBLE, 1, lw, true);

      int qw = 90;
      int qlw = 230;
    
      string[] qItems = new string[] { MyResources.frmVerifySpecies_setup_Yes, MyResources.frmVerifySpecies_setup_No, MyResources.DonTCare };
      _ctlHasMyotisKink.setup(MyResources.frmVerifySpecies_CallHasMyotisKink, 0, qlw, qw);
      _ctlHasMyotisKink.setItems(qItems, new string[]{"Myotis"});
      _ctlHasStrongHarmonics.setup(MyResources.frmVerify_CallHarmonics, 1, qlw, qw);
      _ctlHasStrongHarmonics.setItems(qItems, new string[]{"Plecotus"});
      _ctlHasCallTypeAB.setup(MyResources.frmVerify_CallAB, 2, qlw, qw);
      _ctlHasCallTypeAB.setItems(qItems,   new string[]{"BBAR"});
      _ctlHasKneeClearly.setup(MyResources.frmVerifyCallHasKnee,3 , qlw, qw);
      _ctlHasKneeClearly.setItems(qItems, new string[]{"Myotis"});
      _ctlIsUniForm.setup(MyResources.frmVerify_CallsAreUniform, 4, qlw, qw);
      _ctlIsUniForm.setItems(qItems, new string[]{"ESER", "Plecotus, ENIL"});
      _ctlHasUpwardHookAtEnd.setup(MyResources.frmVerifySpecies_HookAtEnd, 5, qlw, qw);
      _ctlHasUpwardHookAtEnd.setItems(qItems, new string[] { "ESER"});
      _ctlIsConvex.setup(MyResources.frmVerifySpecies_Convex, 7, qlw, qw);
      _ctlIsConvex.setItems(qItems, new string[] {"MMYO"});

      _lblClick.Content = MyResources.frmVerifySpecies_MsgClickFstart;
      string[] items = new string[] { "CF", "FM", "FM-QCF", "FM-QCF-FM", "QCF", "QCF-FM" };
      _ctlCallType.setItems(items);

      _cbVerbose.IsChecked = true;
      _cbNotDeterminable.IsChecked = false;
      _cbLocalNames.IsChecked = true;

      if (analysisCall != null)
      {
        _tStart = analysisCall.getDouble(Cols.START_TIME);
        _lat = analysisCall.getDouble(Cols.LAT);
        _lon = analysisCall.getDouble(Cols.LON);

        _ctlFstart.setValue(analysisCall.getDouble(Cols.F_MAX) / 1000);
        _ctlFend.setValue(analysisCall.getDouble(Cols.F_MIN) / 1000);
        _ctlFChar.setValue(analysisCall.getDouble(Cols.F_MAX_AMP) / 1000);
        if (_ctlFChar.getDoubleValue() < 0.01)
          _ctlFChar.setValue(_ctlFend.getDoubleValue());
        _ctlDuration.setValue(analysisCall.getDouble(Cols.DURATION));
        _ctlCallInterval.setValue(analysisCall.getDouble(Cols.CALL_INTERVALL));

        double fStart = _ctlFstart.getDoubleValue();
        double fEnd = _ctlFend.getDoubleValue();
        double dur = _ctlDuration.getDoubleValue();
        if ((fStart - fEnd) / dur  < 0.1)
          _ctlCallType.SelectIndex = 0;
        else if ((fStart - fEnd) / dur < 1.0)
          _ctlCallType.SelectIndex = 4;
        else
          _ctlCallType.SelectIndex = 1;
      }

      initSpeciesComboBox();
      App.Model.ZoomView.Waterfall.generateFtDiagram(tMin, tMax, AppParams.Inst.WaterfallWidth);
      updateImage();
    }

    private void initSpeciesComboBox()
    {
      _cbSpecies.Items.Clear();
      string[] spItems = new string[App.Model.SpeciesInfos.Count];
      for (int i = 0; i < App.Model.SpeciesInfos.Count; i++)
      {
        if (_cbLocalNames.IsChecked == true)
          spItems[i] = App.Model.SpeciesInfos[i].Local;
        else
          spItems[i] = App.Model.SpeciesInfos[i].Abbreviation;
      }
      Array.Sort(spItems);
      foreach (string s in spItems) 
        _cbSpecies.Items.Add(s);
      _cbSpecies.SelectedIndex = 0;
    }

    private enCallChar setCalltype()
    {
      enCallChar retVal = enCallChar.QCF;
      if ((_tStart < _tChar) && (_tChar < _tEnd))
      {
        double fStart = _ctlFstart.getDoubleValue();
        double fChar = _ctlFChar.getDoubleValue();
        double fEnd = _ctlFend.getDoubleValue();
        double slope = Math.Abs(fStart - fChar) / (_tChar - _tStart) / 1000;
        if (slope <= 0.1)
          retVal = enCallChar.CF;
        else if (slope <= 1)
          retVal = enCallChar.QCF;
        else retVal = enCallChar.FM;

        slope = Math.Abs(fChar - fEnd) / (_tEnd - _tChar) / 1000;
        if (retVal == enCallChar.FM)
        {
          if (slope <= 1)
            retVal = enCallChar.FM_QCF;
        }
        else if ((retVal == enCallChar.QCF) || (retVal == enCallChar.CF))
        {
          if (slope > 1)
            retVal = enCallChar.QCF_FM;
        }
        else if (slope <= 1)
          retVal = enCallChar.QCF;
      }
      else if (_tStart < _tEnd)
      {
        double fStart = _ctlFstart.getDoubleValue();
        double fEnd = _ctlFend.getDoubleValue();
        double slope = Math.Abs(fStart - fEnd) / (_tEnd - _tStart) / 1000;
        if (slope <= 0.1)
          retVal = enCallChar.CF;
        else if (slope <= 1)
          retVal = enCallChar.QCF;
        else retVal = enCallChar.FM;
      }
      return retVal;
    }


    private void _btnCheck_Click(object sender, RoutedEventArgs e)
    {
      CallData cd = new CallData();
      if (_ctlFstart.getDoubleValue() > 0)
        cd.FreqStart = _ctlFstart.getDoubleValue();
      if(_ctlFend.getDoubleValue() > 0)
       cd.FreqEnd = _ctlFend.getDoubleValue();
      if(_ctlFChar.getDoubleValue() > 0)
        cd.FreqChar = _ctlFChar.getDoubleValue();
      if(_ctlFMk.getDoubleValue() > 0)
        cd.FreqMk = _ctlFMk.getDoubleValue();
      if (_ctlCallInterval.getDoubleValue() > 0)
        cd.CallInterval = _ctlCallInterval.getDoubleValue();
      if(_ctlDuration.getDoubleValue() > 0)
        cd.Duration = _ctlDuration.getDoubleValue();

      cd.CallCharacteristic = (enCallChar)_ctlCallType.SelectIndex;
      cd.HasCallTypeAandB = (enYesNoProperty)_ctlHasCallTypeAB.SelectIndex;
      cd.HasKneeClearly = (enYesNoProperty)_ctlHasKneeClearly.SelectIndex;
      cd.HasMyotisKink = (enYesNoProperty)_ctlHasMyotisKink.SelectIndex;
      cd.HasUpwardHookAtEnd = (enYesNoProperty)_ctlHasUpwardHookAtEnd.SelectIndex;
      cd.HasStrongHarmonic = (enYesNoProperty)_ctlHasStrongHarmonics.SelectIndex;
      cd.IsConvex = (enYesNoProperty) _ctlIsConvex.SelectIndex;
      cd.IsUniformFormFreqInt = (enYesNoProperty)_ctlIsUniForm.SelectIndex;
      if (_rballSpecies.IsChecked == true)
      {
        List<BatInfo.CheckResult> results = BatInfo.checkBatSpecies(cd, App.Model.SpeciesInfos, _lat, _lon,
                                             _cbVerbose.IsChecked == true,
                                             _cbNotDeterminable.IsChecked == true);
        _tbResult.Document = SpeciesResultDoc.create(results, _cbLocalNames.IsChecked == true, HandleRequestNavigate);
        _species = results.Select(r => r.Species.Abbreviation).ToArray();
        _ctlHasCallTypeAB.setVisibility(_species);
        _ctlHasKneeClearly.setVisibility(_species);
        _ctlHasMyotisKink.setVisibility(_species);
        _ctlHasStrongHarmonics.setVisibility(_species);
        _ctlHasUpwardHookAtEnd.setVisibility(_species);
        _ctlIsConvex.setVisibility(_species);
        _ctlIsUniForm.setVisibility(_species);
      }
      if(_rbSelectedSpecies.IsChecked == true)
      {
        BatInfo.CheckResult result = BatInfo.checkAgainstOneSpecies(cd, _cbSpecies.SelectedItem?.ToString() ?? "", App.Model.SpeciesInfos, _lat, _lon, _cbNotDeterminable.IsChecked == true, _cbLocalNames.IsChecked == true);
        _tbResult.Document = SpeciesResultDoc.create(result, _cbLocalNames.IsChecked == true, HandleRequestNavigate);
        _species = new string[1];
        SpeciesInfos? si;
        if (_cbLocalNames.IsChecked == true)
          si = SpeciesInfos.findLocal(_cbSpecies.SelectedItem?.ToString() ?? "", App.Model.SpeciesInfos);
        else
          si = SpeciesInfos.findAbbreviation(_cbSpecies.SelectedItem?.ToString() ?? "", App.Model.SpeciesInfos);

        _species[0] = si?.Abbreviation ?? "";
        _ctlHasCallTypeAB.setVisibility(_species);
        _ctlHasKneeClearly.setVisibility(_species);
        _ctlHasMyotisKink.setVisibility(_species);
        _ctlHasStrongHarmonics.setVisibility(_species);
        _ctlHasUpwardHookAtEnd.setVisibility(_species);
        _ctlIsConvex.setVisibility(_species);
        _ctlIsUniForm.setVisibility(_species);

      }
    }

    private void HandleRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
      e.Handled = true;
      // e.g. C:\path\file.pdf#page=12
      string link = e.Uri.LocalPath;
      int pos = link.LastIndexOf('#');
      string filePath = Path.GetFullPath(pos >= 0 ? link.Substring(0, pos) : link);
      string page = pos >= 0 ? link.Substring(pos + 1) : "page=1";
      string arguments = $"/A \"{page}\" \"{filePath}\"";
      DebugLog.log($"open PDF: {arguments}", enLogType.INFO);

      try
      {
        Process.Start(AppParams.Inst.ExeAcrobat, arguments);
      }
      catch (Exception ex)
      {
        DebugLog.log($"could not start PDF reader '{AppParams.Inst.ExeAcrobat}' ({ex.Message}), using standard application, see {page}", enLogType.WARNING);
        try
        {
          // UseShellExecute is needed to open a document with the assigned application
          Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
        }
        catch (Exception ex2)
        {
          DebugLog.log($"could not open PDF file {filePath}: {ex2.Message}", enLogType.ERROR);
        }
      }
    }

    private void _img_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
      _ftToolTip.IsOpen = false;
    }

    private void _img_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
      try
      {
        System.Windows.Point p = e.GetPosition(_img);
        double f = _fMin + (_img.ActualHeight - p.Y) / _img.ActualHeight * (_fMax - _fMin);
        double t = _tMin + p.X / _img.ActualWidth * (_tMax - _tMin);

        if (!_ftToolTip.IsOpen)
          _ftToolTip.IsOpen = true;

        _tbf.Text = f.ToString("#.#", CultureInfo.InvariantCulture) + "[kHz]/" +
        t.ToString("#.###" + "[s]", CultureInfo.InvariantCulture);
        _ftToolTip.HorizontalOffset = p.X + 20;
        _ftToolTip.VerticalOffset = p.Y + 20;
        DebugLog.log("ZoomBtn: image Ft mouse move", enLogType.DEBUG);
      }
      catch (Exception ex)
      {
        DebugLog.log("frmVerifySpecies: image Ft mouse move failed: " + ex.ToString(), enLogType.ERROR);
      }
    }

    private static void setCrossPosition(System.Windows.Shapes.Line lx, System.Windows.Shapes.Line ly, System.Windows.Point p)
    {
      int w = 14;
      lx.X1 = p.X;
      lx.Y1 = p.Y;
      lx.X2 = p.X + w;
      lx.Y2 = p.Y;
      ly.X1 = p.X + w / 2;
      ly.Y1 = p.Y - w / 2;
      ly.X2 = p.X + w / 2;
      ly.Y2 = p.Y + w / 2;
    }

    private void setCross(System.Windows.Point p)
    {
      switch (_state)
      {
        case enVerifyState.SET_FSTART:
          setCrossPosition(_cross1X, _cross1Y, p);
          _cross1X.Visibility = Visibility.Visible;
          _cross1Y.Visibility = Visibility.Visible;
          break;
        case enVerifyState.SET_FCHAR:
          setCrossPosition(_cross4X, _cross4Y, p);
          _cross4X.Visibility = Visibility.Visible;
          _cross4Y.Visibility = Visibility.Visible;
          break;
        case enVerifyState.SET_FEND:
          setCrossPosition(_cross2X, _cross2Y, p);
          _cross2X.Visibility = Visibility.Visible;
          _cross2Y.Visibility = Visibility.Visible;
          break;
        case enVerifyState.SET_FMK:
          setCrossPosition(_cross3X, _cross3Y, p);
          _cross3X.Visibility = Visibility.Visible;
          _cross3Y.Visibility = Visibility.Visible;
          break;
        case enVerifyState.CLEAR:
          _cross1X.Visibility = Visibility.Hidden;
          _cross1Y.Visibility = Visibility.Hidden;
          _cross2X.Visibility = Visibility.Hidden;
          _cross2Y.Visibility = Visibility.Hidden;
          _cross3X.Visibility = Visibility.Hidden;
          _cross3Y.Visibility = Visibility.Hidden;
          _cross4X.Visibility = Visibility.Hidden;
          _cross4Y.Visibility = Visibility.Hidden;
          _ctlFMk.setValue(0.0);
          break;
      }
    }

    double getXFromt(double t)
    {
      return (t - _tMin) / (_tMax - _tMin) * _img.ActualWidth;
    }

    double getYFromF(double f)
    {
      return _img.ActualHeight - (f - _fMin) / (_fMax - _fMin) * _img.ActualHeight;
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
      System.Windows.Point p = new System.Windows.Point(getXFromt(_tStart), getYFromF(_ctlFstart.getDoubleValue()));
      setCrossPosition(_cross1X, _cross1Y, p);
      p = new System.Windows.Point(getXFromt(_tEnd), getYFromF(_ctlFend.getDoubleValue()));
      setCrossPosition(_cross2X, _cross2Y, p);
      p = new System.Windows.Point(getXFromt(_tMk), getYFromF(_ctlFMk.getDoubleValue()));
      setCrossPosition(_cross3X, _cross3Y, p);
    }

    private void _tbResult_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
      Hyperlink hyperlink = (Hyperlink)sender;
      Process.Start(hyperlink.NavigateUri.ToString());
    }

    private void _cbLocalNames_Click(object sender, RoutedEventArgs e)
    {
      initSpeciesComboBox();
    }

    private void _img_MouseDown(object sender, MouseButtonEventArgs e)
    {
      try
      {
        System.Windows.Point p = e.GetPosition(_img);
        double f = _fMin + (_img.ActualHeight - p.Y) / _img.ActualHeight * (_fMax - _fMin);
        double t = _tMin + p.X / _img.ActualWidth * (_tMax - _tMin);
        bool doSetCross = e.ChangedButton == MouseButton.Left;
        if(doSetCross || (_state == enVerifyState.CLEAR)) 
          setCross(p);
        switch (_state)
        {
          case enVerifyState.SET_FSTART:
            if (doSetCross)
            {
              _tStart = t;
              _ctlFstart.setValue(f);
            }
            else
              _ctlFstart.setValue(0.0);
            _state = enVerifyState.SET_FCHAR;
            _lblClick.Content = MyResources.frmVerifySpecies_MsgClickFchar;
            break;

          case enVerifyState.SET_FCHAR:
            if (doSetCross)
            {
              _tChar = t;
              _ctlFChar.setValue(f);
            }
            else
              _ctlFChar.setValue(0.0);
            _state = enVerifyState.SET_FEND;
            _lblClick.Content = MyResources.frmVerifySpecies_MsgClickFend;
            break;

          case enVerifyState.SET_FEND:
            if (doSetCross)
            {
              _ctlFend.setValue(f);
              _tEnd = t;
              double duration = (t - _tStart) * 1000.0;
              _ctlDuration.setValue(duration);
            }
            else
              _ctlDuration.setValue(0.0);
            _state = enVerifyState.SET_FMK;
            _lblClick.Content = MyResources.frmVerifySpecies_MsgClickFmk;
            enCallChar callChar = setCalltype();
            _ctlCallType.SelectIndex = (int)callChar;
            break;

          case enVerifyState.SET_FMK:
            if (doSetCross)
            {
              _ctlFMk.setValue(f);
              _tMk = t;
            }
            else
              _ctlFMk.setValue(0.0);
            _state = enVerifyState.CLEAR;
            _lblClick.Content = MyResources.frmVerifySpecies_MsgClickClear;
            break;

          case enVerifyState.CLEAR:
            _state = enVerifyState.SET_FSTART;
            _lblClick.Content = MyResources.frmVerifySpecies_MsgClickFstart;
            _ctlHasCallTypeAB.init();
            _ctlHasKneeClearly.init();
            _ctlHasMyotisKink.init();
            _ctlHasStrongHarmonics.init();
            _ctlHasUpwardHookAtEnd.init();
            _ctlIsConvex.init();
            _ctlIsUniForm.init();
            break;
        }
      }
      catch (Exception ex)
      {
        DebugLog.log("frmVerifySpecies: image Ft mouse move failed: " + ex.ToString(), enLogType.ERROR);
      }
    }

    private void _btnIncRange_Click(object sender, RoutedEventArgs e)
    {
      _range += 3.0;
      updateImage();
    }

    private void _btnDecRange_Click(object sender, RoutedEventArgs e)
    {
      if (_range > 3)
        _range -= 3.0;
      updateImage();

    }
  }
}
 