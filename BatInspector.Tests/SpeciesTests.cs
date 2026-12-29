using System.Text.RegularExpressions;
using System.Windows.Documents;
using BatInspector;
using BatInspector.Properties;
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

    /// <summary>
    /// check a call
    /// </summary>
    /// <param name="text">generated description</param>
    /// <returns>list of possible species</returns>
    static string[] check(CallData call, out string text)
    {
      string[] species = new string[0];
      string str = "";
      Exception? exception = null;
      // WPF documents need a STA thread
      Thread thread = new Thread(() =>
      {
        try
        {
          FlowDocument doc = BatInfo.checkBatSpecies(call, App.Model.SpeciesInfos, LAT, LON, true, true, false, null, out species);
          str = new TextRange(doc.ContentStart, doc.ContentEnd).Text;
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
      text = str;
      return species;
    }

    /// <summary>
    /// true if exactly this species (and not any other one in the list) is marked as unambiguous
    /// </summary>
    static bool isUnambiguous(string species, string text)
    {
      return Regex.IsMatch(text, species + @" \[\d+%\]:\s*(\([^)]*\))?\s*" + Regex.Escape(MyResources.Unambiguous));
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
      Assert.Contains(species, check(call, out string text));
      Assert.True(isUnambiguous(species, text), text);
    }

    [Fact]
    public void barbastelleWithCallTypeAandB()
    {
      CallData call = new CallData(35, 31, -1, 3.4, -1, -1, enCallChar.FM);
      call.HasCallTypeAandB = enYesNoProperty.YES;
      Assert.Contains("BBAR", check(call, out string text));
      Assert.True(isUnambiguous("BBAR", text), text);
    }

    [Fact]
    public void plecotus()
    {
      CallData call = new CallData(55, -1, -1, 5, -1, 22, enCallChar.FM);
      call.HasMyotisKink = enYesNoProperty.YES;
      call.IsUniformFormFreqInt = enYesNoProperty.YES;
      call.HasStrongHarmonic = enYesNoProperty.YES;
      Assert.Contains("PAUR", check(call, out string text));
      Assert.True(isUnambiguous("PAUR", text), text);
    }

    [Fact]
    public void possibleButNotUnambiguous()
    {
      // only call type B of BBAR
      Assert.Contains("BBAR", check(new CallData(44, 31, -1, 5, -1, -1, enCallChar.FM), out string text));
      Assert.False(isUnambiguous("BBAR", text), text);

      // overlapping frequency range
      string[] species = check(new CallData(-1, -1, 51, 10, -1, -1, enCallChar.FM_QCF), out text);
      Assert.Contains("PPIP", species);
      Assert.Contains("PPYG", species);
      Assert.False(isUnambiguous("PPIP", text), text);
      Assert.False(isUnambiguous("PPYG", text), text);

      CallData call = new CallData(102, 23.2, -1, 4.8, 120, 27, enCallChar.FM);
      call.HasMyotisKink = enYesNoProperty.YES;
      Assert.Contains("MMYO", check(call, out text));
      Assert.Contains("?", text);
      Assert.False(isUnambiguous("MMYO", text), text);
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
