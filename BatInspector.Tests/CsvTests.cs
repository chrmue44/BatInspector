using libScripter;
using Xunit;

namespace BatInspectorTests
{
  public class CsvTests
  {
    [Fact]
    public void insertRowsInSortedList()
    {
      Csv csv = new Csv();
      csv.read(TestFiles.get("test_csv.csv"), ";", true);
      Assert.Equal(27, csv.RowCnt);

      Assert.Equal(5, csv.findFollowingRowInSortedList("cccc", 1));
      csv.insertRow(5);
      csv.setCell(5, 1, "cccc");
      Assert.Equal(28, csv.RowCnt);

      Assert.Equal(2, csv.findFollowingRowInSortedList("aaaa", 1));
      csv.insertRow(2);
      csv.setCell(2, 1, "aaaa");
      Assert.Equal(29, csv.RowCnt);

      Assert.Equal(3, csv.findFollowingRowInSortedList("aaab", 1));
      Assert.Equal(4, csv.findFollowingRowInSortedList("aaad", 1));
      Assert.Equal(18, csv.findFollowingRowInSortedList("oooa", 1));

      Assert.Equal(30, csv.findFollowingRowInSortedList("zzzz", 1));
      csv.insertRow(30);
      csv.setCell(30, 1, "zzzz");
      Assert.Equal(30, csv.RowCnt);
    }
  }
}
