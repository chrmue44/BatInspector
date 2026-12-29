using System.Globalization;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  public class ReportTests
  {
    static DateTime date(string str)
    {
      return DateTime.ParseExact(str, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    [Theory]
    [InlineData("2022-09-15", "2022-09-30", enPeriod.DAILY, 1)]
    [InlineData("2022-09-15", "2022-09-30", enPeriod.WEEKLY, 7)]
    [InlineData("2022-09-15", "2022-09-20", enPeriod.WEEKLY, 5)]
    [InlineData("2022-09-15", "2022-10-01", enPeriod.MONTHLY, 16)]
    [InlineData("2022-10-01", "2022-11-05", enPeriod.MONTHLY, 31)]
    public void calcDays(string start, string end, enPeriod period, int expected)
    {
      Assert.Equal(expected, SumReport.calcDays(date(start), date(end), period));
    }

    [Theory]
    [InlineData("2022-07-15", enPeriod.DAILY, "2022-07-16")]
    [InlineData("2022-10-27", enPeriod.WEEKLY, "2022-11-03")]
    [InlineData("2022-11-05", enPeriod.MONTHLY, "2022-12-01")]
    public void incrementDate(string start, enPeriod period, string expected)
    {
      Assert.Equal(date(expected), SumReport.incrementDate(date(start), period));
    }

    [Fact]
    public void histogramStatistics()
    {
      Histogram h = new Histogram(10);
      h.init(0, 10);
      foreach (double val in new double[] { 5, 6, 7, 5, 6, 7 })
        h.add(val);
      Assert.Equal(6, h.Count);
      Assert.Equal(6.0, h.Mean, 9);
      Assert.Equal(0.894, h.StdDev, 3);
    }
  }
}
