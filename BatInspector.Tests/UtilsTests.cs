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
  }
}
