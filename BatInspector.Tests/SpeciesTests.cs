using System.Windows.Documents;
using BatInspector;
using BatInspector.Forms;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// identification of species by call parameters
  /// </summary>
  public class SpeciesTests : IClassFixture<AppFixture>
  {
    const double LAT = 49.5;
    const double LON = 8.3;

    public SpeciesTests(AppFixture app)
    {
    }

    static List<BatInfo.CheckResult> check(CallData call, double lat = LAT, double lon = LON)
    {
      return BatInfo.checkBatSpecies(call, App.Model.SpeciesInfos, lat, lon, true, true);
    }

    static BatInfo.CheckResult find(string species, List<BatInfo.CheckResult> results)
    {
      return Assert.Single(results, r => r.Species.Abbreviation == species);
    }

    /// <summary>
    /// create results without checking a call
    /// </summary>
    /// <param name="species">abbreviations, a leading '-' means: does not occur at location</param>
    static List<BatInfo.CheckResult> createResults(string species)
    {
      return species.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => new BatInfo.CheckResult
      {
        Species = SpeciesInfos.findAbbreviation(s.TrimStart('-'), App.Model.SpeciesInfos),
        OccursAtLocation = !s.StartsWith('-')
      }).ToList();
    }

    // frequencies in kHz, times in ms, -1: unknown
    [Theory]
    [InlineData("MDAU", 83, 27, -1, 3, -1, 42, enCallChar.FM, enYesNoProperty.YES)]
    [InlineData("MALC", 122, 42, -1, 3.5, -1, 47, enCallChar.FM, enYesNoProperty.YES)]
    [InlineData("MEMA", 152, 40, -1, 2.5, 120, -1, enCallChar.FM, enYesNoProperty.NO)]
    [InlineData("MMYO", 115, 24, -1, 3, 120, -1, enCallChar.FM, enYesNoProperty.DONT_CARE)]
    [InlineData("NNOC", 25, 20, 20, 15, -1, -1, enCallChar.QCF, enYesNoProperty.DONT_CARE)]
    [InlineData("NLEI", 27, 24, 24, 15, -1, -1, enCallChar.QCF, enYesNoProperty.DONT_CARE)]
    [InlineData("PPIP", -1, -1, 48, 10, -1, -1, enCallChar.FM_QCF, enYesNoProperty.DONT_CARE)]
    [InlineData("PPYG", -1, -1, 53.5, 10, -1, -1, enCallChar.FM_QCF, enYesNoProperty.DONT_CARE)]
    public void unambiguousSpecies(string species, double fStart, double fEnd, double fChar, double duration,
                                   double interval, double fMk, enCallChar callChar, enYesNoProperty myotisKink)
    {
      CallData call = new CallData(fStart, fEnd, fChar, duration, interval, fMk, callChar);
      call.HasMyotisKink = myotisKink;
      BatInfo.CheckResult result = find(species, check(call));
      Assert.True(result.Unambiguous, result.AdditionalInfo);
      Assert.Equal(100, result.Confidence);
    }

    [Fact]
    public void barbastelleWithCallTypeAandB()
    {
      CallData call = new CallData(35, 31, -1, 3.4, -1, -1, enCallChar.FM);
      call.HasCallTypeAandB = enYesNoProperty.YES;
      Assert.True(find("BBAR", check(call)).Unambiguous);
    }

    [Fact]
    public void plecotus()
    {
      CallData call = new CallData(55, -1, -1, 5, -1, 22, enCallChar.FM);
      call.HasMyotisKink = enYesNoProperty.YES;
      call.IsUniformFormFreqInt = enYesNoProperty.YES;
      call.HasStrongHarmonic = enYesNoProperty.YES;
      Assert.True(find("PAUR", check(call)).Unambiguous);
    }

    [Fact]
    public void possibleButNotUnambiguous()
    {
      // only call type B of BBAR
      Assert.False(find("BBAR", check(new CallData(44, 31, -1, 5, -1, -1, enCallChar.FM))).Unambiguous);

      // overlapping frequency range
      List<BatInfo.CheckResult> results = check(new CallData(-1, -1, 51, 10, -1, -1, enCallChar.FM_QCF));
      Assert.False(find("PPIP", results).Unambiguous);
      Assert.False(find("PPYG", results).Unambiguous);

      CallData call = new CallData(102, 23.2, -1, 4.8, 120, 27, enCallChar.FM);
      call.HasMyotisKink = enYesNoProperty.YES;
      results = check(call);
      Assert.False(find("MMYO", results).Unambiguous);
      Assert.Equal(BatInfo.UNKNOWN, BatInfo.summarizeResults(results, false));
    }

    [Fact]
    public void bestMatchIsFirst()
    {
      List<BatInfo.CheckResult> results = check(new CallData(-1, -1, 51, 10, -1, -1, enCallChar.FM_QCF));
      Assert.True(results.Count > 1);
      Assert.Equal(results.OrderByDescending(r => r.Score).Select(r => r.Score), results.Select(r => r.Score));
    }

    [Fact]
    public void speciesOutsideOfRegionIsMarked()
    {
      const double latDarmstadt = 49.85;
      const double lonDarmstadt = 8.7;
      CallData call = new CallData(-1, -1, 38, 7, -1, -1, enCallChar.FM_QCF);
      List<BatInfo.CheckResult> results = check(call, latDarmstadt, lonDarmstadt);
      Assert.False(find("PKUH", results).OccursAtLocation);
      Assert.True(find("PNAT", results).OccursAtLocation);
      // no region is defined for this location, therefore all species are possible
      Assert.True(find("PKUH", check(call, 0, 0)).OccursAtLocation);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("PPIP", "")]                     // nothing to summarize
    [InlineData("PPIP PPYG", "Pipistrellus")]
    [InlineData("MDAU MNAT MMYO", "Myotis")]
    [InlineData("PPIP -PPYG", "PPIP")]           // only one species occurs at the location
    [InlineData("PPIP -NNOC PPYG", "Pipistrellus")]
    [InlineData("NNOC ESER", "Nyctaloid")]
    [InlineData("NNOC ESER VMUR", "?")]
    [InlineData("NNOC MDAU", "?")]
    [InlineData("PPIP MDAU", "?")]
    [InlineData("-PPIP -MDAU", "?")]
    public void summary(string species, string expected)
    {
      Assert.Equal(expected, BatInfo.summarizeResults(createResults(species), false));
    }

    [Fact]
    public void summaryOfSimilarSpecies()
    {
      List<SpeciesInfos> all = App.Model.SpeciesInfos;
      SpeciesInfos second = all.First(s => all.Any(o => (o != s) && (o.Abbreviation == s.NotDistinguishableFrom)));
      SpeciesInfos first = all.First(s => s.Abbreviation == second.NotDistinguishableFrom);
      List<BatInfo.CheckResult> results = createResults($"{first.Abbreviation} {second.Abbreviation}");
      Assert.Equal($"{first.Abbreviation}/{second.Abbreviation}", BatInfo.summarizeResults(results, false));
      Assert.Equal($"{first.Local}/{second.Local}", BatInfo.summarizeResults(results, true));
    }

    [Theory]
    [InlineData("PPIP", 48, 100)]
    [InlineData("PPIP", 20, 0)]
    [InlineData("NNOC", 48, 0)]
    public void singleSpecies(string species, double fChar, int expected)
    {
      CallData call = new CallData(-1, -1, fChar, 10, -1, -1, enCallChar.FM_QCF);
      BatInfo.CheckResult result = BatInfo.checkAgainstOneSpecies(call, species, App.Model.SpeciesInfos, LAT, LON, true, false);
      Assert.Equal(species, result.Species.Abbreviation);
      Assert.Equal(expected, result.Confidence);
      Assert.Equal(expected > 0, result.Ok);
    }

    static BatInfo.CheckResult checkOne(string species, CallData call)
    {
      return BatInfo.checkAgainstOneSpecies(call, species, App.Model.SpeciesInfos, LAT, LON, true, false);
    }

    // one value is out of range, but the values checked after it are ok
    [Theory]
    [InlineData("NLEI", -1, -1, 24, 30, enCallChar.QCF)]        // duration
    [InlineData("PPIP", 60, 45, 20, 7, enCallChar.FM_QCF)]      // Fchar
    [InlineData("PPIP", -1, -1, 48, 30, enCallChar.FM_QCF)]     // duration
    public void noConfidenceIfOneValueIsOutOfRange(string species, double fStart, double fEnd, double fChar, double duration, enCallChar callChar)
    {
      BatInfo.CheckResult result = checkOne(species, new CallData(fStart, fEnd, fChar, duration, -1, -1, callChar));
      Assert.False(result.Ok);
      Assert.Equal(0, result.Confidence);
      Assert.False(result.Unambiguous);
      Assert.Equal("", result.UniqueCriteria);
      Assert.Contains(BatInspector.Properties.MyResources.BatInfoOutsideRange, result.AdditionalInfo);
    }

    // the link to the description must not depend on the result of the check
    [Fact]
    public void pdfLinkIsAlwaysAvailable()
    {
      foreach (SpeciesInfos species in App.Model.SpeciesInfos)
      {
        string pdf = species.getGenus() == "Myotis" ? AppParams.BAT_INFO2_PDF : AppParams.BAT_INFO1_PDF;
        foreach (enCallChar callChar in Enum.GetValues<enCallChar>())
        {
          BatInfo.CheckResult result = checkOne(species.Abbreviation, new CallData(-1, -1, 1, 1, -1, -1, callChar));
          Assert.Equal(pdf, result.PdfName);
          Assert.Equal(species.PageNr, result.PageNr);
        }
      }
      Assert.Equal("", checkOne("unknown", new CallData(-1, -1, 48, 10, -1, -1, enCallChar.FM_QCF)).PdfName);
    }

    // the displayed criteria have to fit to the rule. Order of the values as above
    [Theory]
    [InlineData("ENIL", -1, 28, -1, 15, -1, -1, enCallChar.QCF, enYesNoProperty.DONT_CARE, "Fend > 27 kHz")]
    [InlineData("MEMA", 152, 40, -1, 2.5, -1, -1, enCallChar.FM, enYesNoProperty.NO, "{no mk")]
    [InlineData("MNAT", 130, 15, -1, 3, -1, -1, enCallChar.FM, enYesNoProperty.NO, "{no mk")]
    [InlineData("MMYO", 115, 24, -1, 3, -1, -1, enCallChar.FM, enYesNoProperty.NO, "no mk")]
    [InlineData("MMYO", 100, 15, -1, 7, -1, -1, enCallChar.FM, enYesNoProperty.DONT_CARE, "or Fend < 17 kHz")]
    [InlineData("MDAU", 83, 27, -1, 3, -1, 42, enCallChar.FM, enYesNoProperty.YES, "{has mk")]
    public void criteriaFitToRule(string species, double fStart, double fEnd, double fChar, double duration,
                                  double interval, double fMk, enCallChar callChar, enYesNoProperty myotisKink, string expected)
    {
      CallData call = new CallData(fStart, fEnd, fChar, duration, interval, fMk, callChar);
      call.HasMyotisKink = myotisKink;
      string criteria = "";
      Assert.True(BatInfo.checkUniqueness(species, call, ref criteria));
      Assert.Contains(expected, criteria);
    }

    // both ways to check a call have to come to the same result
    [Fact]
    public void singleSpeciesFitsToListOfSpecies()
    {
      Random rnd = new Random(1);
      double value(double min, double max) { return rnd.Next(5) == 0 ? -1 : min + rnd.NextDouble() * (max - min); }
      int matches = 0;
      for (int i = 0; i < 1000; i++)
      {
        CallData call = new CallData(value(15, 160), value(10, 60), value(12, 60), value(1, 25), -1, value(20, 50), (enCallChar)rnd.Next(6));
        List<BatInfo.CheckResult> all = check(call);
        foreach (SpeciesInfos species in App.Model.SpeciesInfos)
        {
          BatInfo.CheckResult one = checkOne(species.Abbreviation, call);
          BatInfo.CheckResult? inList = all.Find(r => r.Species.Abbreviation == species.Abbreviation);
          string message = $"{species.Abbreviation}: Fs={call.FreqStart}, Fe={call.FreqEnd}, Fc={call.FreqChar}, D={call.Duration}, Fmk={call.FreqMk}, {call.CallCharacteristic}";
          Assert.True((inList != null) == one.Ok, message);
          Assert.True((inList?.Unambiguous ?? false) == one.Unambiguous, message);
          Assert.True(one.Ok || (one.Confidence == 0), message);
          matches += one.Ok ? 1 : 0;
        }
      }
      Assert.True(matches > 100);
    }

    [Fact]
    public void criteriaOfUnambiguousSpecies()
    {
      BatInfo.CheckResult result = checkOne("NLEI", new CallData(-1, -1, 24, 15, -1, -1, enCallChar.QCF));
      Assert.True(result.Unambiguous);
      Assert.Equal("{QCF & Fc > 23 kHz}", result.UniqueCriteria);
      Assert.Equal(100, result.Confidence);

      result = checkOne("PPIP", new CallData(-1, -1, 51, 10, -1, -1, enCallChar.FM_QCF));
      Assert.True(result.Ok);
      Assert.False(result.Unambiguous);
      Assert.Equal("", result.UniqueCriteria);
    }

    // the only test for the GUI: creates the text displayed in the window
    [Fact]
    public void resultsAreDisplayed()
    {
      List<BatInfo.CheckResult> results = check(new CallData(-1, -1, 51, 10, -1, -1, enCallChar.FM_QCF));
      string text = "";
      Exception? exception = null;
      // WPF documents need a STA thread
      Thread thread = new Thread(() =>
      {
        try
        {
          FlowDocument doc = SpeciesResultDoc.create(results, false, null);
          text = new TextRange(doc.ContentStart, doc.ContentEnd).Text;
        }
        catch (Exception ex)
        {
          exception = ex;
        }
      });
      thread.SetApartmentState(ApartmentState.STA);
      thread.Start();
      thread.Join();
      Assert.True(exception == null, exception?.ToString());
      foreach (BatInfo.CheckResult result in results)
        Assert.Contains($"{result.Species.Abbreviation} [{result.Confidence}%]", text);
    }

    // One value which is needed for the decision is unknown (-1). Order of the values as above.
    [Theory]
    [InlineData("NNOC", 44, 31, -1, 5, -1, -1, enCallChar.FM, enYesNoProperty.DONT_CARE)]    // Fchar
    [InlineData("HSAV", -1, -1, -1, 10, -1, -1, enCallChar.QCF, enYesNoProperty.DONT_CARE)]  // Fchar
    [InlineData("MALC", -1, 42, -1, 3, -1, 47, enCallChar.FM, enYesNoProperty.YES)]          // Fstart
    [InlineData("MBEC", 145, -1, -1, 3, -1, -1, enCallChar.FM, enYesNoProperty.NO)]          // Fend
    [InlineData("MBRA", 95, -1, -1, 3, -1, 40, enCallChar.FM, enYesNoProperty.YES)]          // Fend
    [InlineData("MMYS", 95, -1, -1, 3, -1, 40, enCallChar.FM, enYesNoProperty.YES)]          // Fend
    [InlineData("MDAS", 80, 30, -1, -1, -1, 34, enCallChar.FM, enYesNoProperty.YES)]         // duration
    [InlineData("MDAS", -1, 30, -1, 3, -1, 34, enCallChar.FM, enYesNoProperty.YES)]          // Fstart
    [InlineData("MDAS", -1, 30, -1, 5, -1, 30, enCallChar.FM, enYesNoProperty.YES)]          // Fstart
    [InlineData("MDAU", -1, 27, -1, 3, -1, 42, enCallChar.FM, enYesNoProperty.YES)]          // Fstart
    [InlineData("MEMA", 155, 40, -1, -1, -1, -1, enCallChar.FM, enYesNoProperty.NO)]         // duration
    [InlineData("MMYO", 100, -1, -1, 7, -1, -1, enCallChar.FM, enYesNoProperty.DONT_CARE)]   // Fend
    [InlineData("MNAT", 130, -1, -1, 3, -1, -1, enCallChar.FM, enYesNoProperty.NO)]          // Fend
    public void unknownValueIsNotUnambiguous(string species, double fStart, double fEnd, double fChar, double duration,
                                             double interval, double fMk, enCallChar callChar, enYesNoProperty myotisKink)
    {
      CallData call = new CallData(fStart, fEnd, fChar, duration, interval, fMk, callChar);
      call.HasMyotisKink = myotisKink;
      call.HasKneeClearly = enYesNoProperty.YES;
      string info = "";
      Assert.False(BatInfo.checkUniqueness(species, call, ref info), info);
    }

    // Values for the systematic check. They have to lie on both sides of the limits used in
    // BatInfo.checkUniqueness(), add values if new limits are introduced there.
    static readonly string[] PAR_NAMES = { "FreqStart", "FreqEnd", "FreqChar", "Duration", "CallInterval", "FreqMk" };
    static readonly double[][] PAR_VALUES =
    {
      new double[] { -1, 30, 60, 80, 95, 110, 130, 160 },
      new double[] { -1, 12, 18, 22, 25, 30, 42 },
      new double[] { -1, 18, 22, 25, 32, 38, 45, 52, 58 },
      new double[] { -1, 2, 3, 3.8, 5, 7, 9, 12 },
      new double[] { -1, 150, 250, 450 },
      new double[] { -1, 20, 30, 33, 34, 40, 50 }
    };

    static void setParameter(CallData call, int idx, double val)
    {
      switch (idx)
      {
        case 0: call.FreqStart = val; break;
        case 1: call.FreqEnd = val; break;
        case 2: call.FreqChar = val; break;
        case 3: call.Duration = val; break;
        case 4: call.CallInterval = val; break;
        case 5: call.FreqMk = val; break;
      }
    }

    static bool isUnique(string species, CallData call)
    {
      string info = "";
      return BatInfo.checkUniqueness(species, call, ref info);
    }

    /// <summary>
    /// search a combination that is unambiguous although parameter 'idx' is unknown, but not
    /// unambiguous for at least one real value of this parameter
    /// </summary>
    /// <param name="call">is reused for all combinations, because creating millions of objects is slow</param>
    /// <returns>description of the combination, empty string if there is none</returns>
    static string findDependencyOnUnknown(string species, int idx, CallData call, int pos = 0)
    {
      if (pos == idx)
        return findDependencyOnUnknown(species, idx, call, pos + 1);
      if (pos < PAR_VALUES.Length)
      {
        foreach (double val in PAR_VALUES[pos])
        {
          setParameter(call, pos, val);
          string res = findDependencyOnUnknown(species, idx, call, pos + 1);
          if (res != "")
            return res;
        }
        return "";
      }

      setParameter(call, idx, -1);
      if (!isUnique(species, call))
        return "";
      foreach (double val in PAR_VALUES[idx])
      {
        setParameter(call, idx, val);
        if (!isUnique(species, call))
        {
          setParameter(call, idx, -1);
          double[] pars = { call.FreqStart, call.FreqEnd, call.FreqChar, call.Duration, call.CallInterval, call.FreqMk };
          string values = string.Join(", ", PAR_NAMES.Select((name, i) => name + "=" + pars[i]));
          return $"{species}: unambiguous although {PAR_NAMES[idx]} is unknown and needed: {call.CallCharacteristic}, Myotis kink: {call.HasMyotisKink}, {values}\n";
        }
      }
      return "";
    }

    /// <summary>
    /// check all parameters of one species
    /// </summary>
    /// <returns>one example per parameter, empty string if everything is ok</returns>
    static string findDependenciesOnUnknown(string species)
    {
      string errors = "";
      for (int idx = 0; idx < PAR_NAMES.Length; idx++)
      {
        string res = "";
        foreach (enCallChar callChar in Enum.GetValues<enCallChar>())
        {
          foreach (enYesNoProperty kink in Enum.GetValues<enYesNoProperty>())
          {
            if (res == "")
            {
              CallData call = new CallData(-1, -1, -1, -1, -1, -1, callChar);
              call.HasMyotisKink = kink;
              call.HasKneeClearly = enYesNoProperty.YES;
              call.HasUpwardHookAtEnd = enYesNoProperty.YES;
              call.IsUniformFormFreqInt = enYesNoProperty.YES;
              res = findDependencyOnUnknown(species, idx, call);
            }
          }
        }
        errors += res;
      }
      return errors;
    }

    // checks all species in batinfo.json, therefore also new ones
    [Fact]
    public void noRuleDependsOnUnknownValues()
    {
      string[] species = App.Model.SpeciesInfos.Select(s => s.Abbreviation).ToArray();
      Assert.NotEmpty(species);
      // the rules do not use any global state, therefore the species can be checked in parallel
      string errors = string.Concat(species.AsParallel().AsOrdered().Select(findDependenciesOnUnknown));
      Assert.True(errors == "", errors);
    }
  }
}
