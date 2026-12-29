using BatInspector;
using BatInspector.Controls;
using libParser;
using Xunit;

namespace BatInspectorTests
{
  public class UtilsTests
  {
    [Theory]
    [InlineData("hello(1,2,3,(4+5),6)", 19)]
    [InlineData("hello(\")1\",2,3,(4+5),6)", 22)]
    public void findMatchingClosingBrace(string str, int expected)
    {
      Assert.Equal(expected, Utils.findMatchingClosingBrace(str, 6));
    }

    [Fact]
    public void geoBoundingBoxHasExpectedDiagonal()
    {
      double[] box = Utils.getGeoBoundingBox(52.3, 8.2, 100);
      double diagonal = Utils.calcDist(box[0], box[1], box[2], box[3]);
      Assert.InRange(diagonal, 282.5, 283.5);
    }

    [Theory]
    [InlineData(150, true)]
    [InlineData(30, false)]
    public void isNear(double dist, bool expected)
    {
      Assert.Equal(expected, Utils.isNear(52.3, 8.2, 52.301, 8.201, dist));
    }

    [Theory]
    [InlineData(67, 50)]
    [InlineData(17, 10)]
    [InlineData(47, 20)]
    [InlineData(6700, 5000)]
    [InlineData(0.006, 0.005)]
    [InlineData(6, 5)]
    [InlineData(0.3, 0.2)]
    public void nextStepDown(double step, double expected)
    {
      Assert.Equal(expected, GraphHelper.nextStepDown(step), 9);
    }

    [Theory]
    [InlineData(49.753933, 8.632084, true)]
    [InlineData(50.1, 8.632084, false)]
    [InlineData(49.8, 9.1, false)]
    [InlineData(49.8, 8.4, false)]
    public void locationInsidePolygon(double lat, double lon, bool expected)
    {
      List<ParLocation> polygon = new List<ParLocation>
      {
        new ParLocation(49.963175, 8.563220),
        new ParLocation(49.727209, 8.539645),
        new ParLocation(49.728493, 8.788927),
        new ParLocation(49.839054, 9.030958),
        new ParLocation(49.995876, 9.010885)
      };
      Assert.Equal(expected, BatSpeciesRegions.inside(new ParLocation(lat, lon), polygon));
    }

    [Theory]
    [InlineData(0, 191, 20, 180, 20)]
    [InlineData(20, 170, 40, 160, 20)]
    [InlineData(47, 67, 48, 64, 2)]
    [InlineData(67, 126, 70, 110, 5)]
    public void rulerTicks(double min, double max, double first, double last, double step)
    {
      double[] ticks = GraphHelper.createTicks(9, min, max);
      Assert.Equal(first, ticks[0], 9);
      Assert.Equal(last, ticks[ticks.Length - 1], 9);
      for (int i = 1; i < ticks.Length; i++)
        Assert.Equal(step, ticks[i] - ticks[i - 1], 9);
    }

    // ---------- braces and formulas ----------

    // a Fact, because unbalanced braces in the test name may confuse the test explorer
    [Fact]
    public void findMatchingClosingBraceSpecialCases()
    {
      Assert.Equal(-1, Utils.findMatchingClosingBrace("f(1,2", 2));          // closing brace missing
      Assert.Equal(-1, Utils.findMatchingClosingBrace("f(\")\"", 2));        // only within a string
      Assert.Equal(6, Utils.findMatchingClosingBrace("a[b[1]]", 2, '[', ']')); // other type of braces
      Assert.Equal(2, Utils.findMatchingClosingBrace("f()", 2));
    }

    [Theory]
    [InlineData("no formula", "no formula", 0)]
    [InlineData("sum: =(1+2)", "sum: 3", 0)]
    [InlineData("=(1+2) and =(2*(3+4)) end", "3 and 14 end", 0)]
    [InlineData("sum: =(1+2", "sum: =(1+2", 2)]            // closing brace missing
    [InlineData("=(unknownFct(1))", "=(unknownFct(1))", 3)]  // error in formula
    public void replaceCalculations(string cell, string expected, int expectedResult)
    {
      Assert.Equal(expectedResult, Utils.replaceCalculations(ref cell, out string err));
      Assert.Equal(expected, cell);
      Assert.Equal(expectedResult == 0, err == "");
    }

    // ---------- characters and strings ----------

    [Theory]
    [InlineData("123", false, true)]
    [InlineData("-12", false, true)]
    [InlineData("+7", false, true)]
    [InlineData("1.5", false, false)]
    [InlineData("1.5", true, true)]
    [InlineData("-1.5e-3", true, true)]
    [InlineData("12a", true, false)]
    [InlineData("-", false, false)]     // at least one digit is needed
    [InlineData("", false, false)]
    public void isNum(string str, bool withDecimalPoint, bool expected)
    {
      Assert.Equal(expected, Utils.isNum(str, withDecimalPoint));
    }

    [Theory]
    [InlineData("09afAF", true)]
    [InlineData("gG-. ", false)]
    public void ishex(string chars, bool expected)
    {
      foreach (char c in chars)
        Assert.True(expected == Utils.ishex(c), $"'{c}'");
    }

    [Theory]
    [InlineData("azAZ09&/%\\-*._", true)]
    [InlineData(" (){}+=\"ä", false)]
    public void isAlphaNum(string chars, bool expected)
    {
      foreach (char c in chars)
        Assert.True(expected == Utils.isAlphaNum(c), $"'{c}'");
    }

    [Fact]
    public void characterClasses()
    {
      foreach (char c in "azAZäÖß")
        Assert.True(Utils.isalpha(c) && Utils.isalnum(c) && !Utils.isdigit(c), $"'{c}'");
      foreach (char c in "0189")
        Assert.True(!Utils.isalpha(c) && Utils.isalnum(c) && Utils.isdigit(c), $"'{c}'");
      foreach (char c in " \t")
        Assert.True(Utils.isspace(c) && Utils.isWhiteSpace(c) && !Utils.isalnum(c), $"'{c}'");
      foreach (char c in "\na_")
        Assert.True(!Utils.isspace(c) && !Utils.isWhiteSpace(c), $"'{c}'");
    }

    [Theory]
    [InlineData("20.5 °C", true, false, "20.5")]
    [InlineData("-2.5 °C", true, true, "-2.5")]
    [InlineData("a1b2.c3", false, false, "123")]
    [InlineData("abc", false, false, "")]
    public void removeNonNumerics(string str, bool withDecimalPoint, bool withSigns, string expected)
    {
      Assert.Equal(expected, Utils.removeNonNumerics(str, withDecimalPoint, withSigns));
    }

    [Theory]
    [InlineData("20240613.wav", "########.wav")]
    [InlineData("abc", "abc")]
    [InlineData("", "")]
    public void replaceNumerics(string str, string expected)
    {
      Assert.Equal(expected, Utils.replaceNumerics(str, '#'));
    }

    [Theory]
    [InlineData(" \t abc ", "abc ")]
    [InlineData("abc", "abc")]
    [InlineData("  ", "")]
    [InlineData("", "")]
    public void LTrim(string str, string expected)
    {
      Assert.Equal(expected, Utils.LTrim(str));
    }

    [Theory]
    [InlineData("abcdef", 3, "abc")]
    [InlineData("abc", 3, "abc")]
    [InlineData("ab", 3, "ab")]
    [InlineData("", 3, "")]
    public void left(string str, int len, string expected)
    {
      Assert.Equal(expected, Utils.left(str, len));
    }

    [Theory]
    [InlineData("1.5", 1.5)]
    [InlineData("-2e3", -2000)]
    [InlineData("abc", 0)]
    [InlineData("", 0)]
    public void toDouble(string str, double expected)
    {
      Assert.Equal(expected, Utils.toDouble(str, "test"), 9);
    }

    [Theory]
    [InlineData("*.wav", "test.wav", true)]
    [InlineData("*.wav", "test.xml", false)]
    [InlineData("a*c", "abbbc", true)]
    [InlineData("a?c", "abc", true)]
    [InlineData("a?c", "abbc", false)]
    [InlineData("*", "abc", true)]
    [InlineData("abc", "abc", true)]
    [InlineData("abc", "abcd", false)]
    [InlineData("a?", "ab", true)]       // wildcard at the end
    [InlineData("a?", "a", false)]
    [InlineData("a?c", "a", false)]      // name shorter than pattern
    [InlineData("a*", "a", true)]
    [InlineData("**", "", true)]
    [InlineData("*b*", "abc", true)]
    [InlineData("", "", true)]
    [InlineData("", "a", false)]
    public void matchPattern(string pattern, string name, bool expected)
    {
      Assert.Equal(expected, Utils.matchPattern(pattern, name));
    }

    [Fact]
    public void replaceExtension()
    {
      Assert.Equal("c:/data/rec.xml", Utils.replaceExtension("c:/data/rec.wav", ".wav", ".xml"));
    }

    // ---------- time spans ----------

    [Theory]
    [InlineData(1, 3, 2, 4, true)]     // partly
    [InlineData(2, 4, 1, 3, true)]
    [InlineData(1, 5, 2, 3, true)]     // one contains the other
    [InlineData(2, 3, 1, 5, true)]
    [InlineData(1, 3, 1, 5, true)]     // same start
    [InlineData(3, 5, 1, 5, true)]     // same end
    [InlineData(1, 3, 1, 3, true)]     // identical
    [InlineData(2, 2, 1, 3, true)]     // point in time within the time span
    [InlineData(1, 2, 3, 4, false)]
    [InlineData(3, 4, 1, 2, false)]
    [InlineData(1, 2, 2, 3, false)]    // only touching
    public void overLap(double t1Min, double t1Max, double t2Min, double t2Max, bool expected)
    {
      Assert.Equal(expected, Utils.overLap(t1Min, t1Max, t2Min, t2Max));
    }

    // ---------- geo functions ----------

    [Theory]
    [InlineData(49.5, 8.5, 49.5, 8.5, 0)]
    [InlineData(0, 0, 1, 0, 111195)]           // 1 degree on a meridian
    [InlineData(0, 179.5, 0, -179.5, 111195)]  // across the date line
    [InlineData(60, 8, 60, 9, 55597)]          // half the distance at 60 degrees north
    public void calcDist(double lat1, double lon1, double lat2, double lon2, double expected)
    {
      Assert.InRange(Utils.calcDist(lat1, lon1, lat2, lon2), expected - 2, expected + 2);
    }

    [Fact]
    public void geoBoundingBoxFromStrings()
    {
      double[] expected = Utils.getGeoBoundingBox(49.123, -8.5, 250);
      double[] box = Utils.getGeoBoundingBox("49.123", "-8.5", "250");
      for (int i = 0; i < 4; i++)
        Assert.Equal(expected[i], box[i], 9);
    }

    [Fact]
    public void geoBoundingBoxAtPoleContainsAllLongitudes()
    {
      double[] box = Utils.getGeoBoundingBox(89, 10, 1000);
      Assert.Equal(-180.0, box[1], 9);
      Assert.Equal(180.0, box[3], 9);
    }

    // the point is in the corner of the bounding box: distance about 131 m, 111 m to north, 68 m to east
    [Theory]
    [InlineData(120, false, true)]
    [InlineData(120, true, false)]
    [InlineData(135, true, true)]
    public void isNearExact(double dist, bool exact, bool expected)
    {
      Assert.Equal(expected, Utils.isNear(52.3, 8.2, 52.301, 8.201, dist, exact));
    }

    [Theory]
    [InlineData(49.5, "49° 30 N")]
    [InlineData(-33.25, "33° 15 S")]
    [InlineData(-0.5, "0° 30 S")]
    [InlineData(49.7670333, "49° 46.022 N")]
    [InlineData(49.9999999999, "50° 0 N")]     // not 49° 60
    [InlineData(-49.9999999999, "50° 0 S")]
    public void latitudeToString(double lat, string expected)
    {
      Assert.Equal(expected, Utils.LatitudeToString(lat));
    }

    [Theory]
    [InlineData(8.5, "8° 30 E")]
    [InlineData(-3.25, "3° 15 W")]
    [InlineData(8.6335333, "8° 38.012 E")]
    [InlineData(-8.9999999999, "9° 0 W")]
    public void longitudeToString(double lon, string expected)
    {
      Assert.Equal(expected, Utils.LongitudeToString(lon));
    }

    [Fact]
    public void mapUrls()
    {
      Assert.Equal("https://www.openstreetmap.org/?mlat=49.5&mlon=8.6&zoom=15", Utils.OsmMapUrl("49.5", "8.6", "Test", 15));
      Assert.Equal("https://bing.com/maps/default.aspx?cp=49.5~8.6&lvl=15&style=h&sp=point.49.5_8.6_my-place",
                   Utils.BingMapUrl("49.5 8.6", "my_place", 15));
    }
  }
}
