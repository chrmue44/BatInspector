using System.Globalization;
using System.IO;
using libScripter;
using Xunit;

namespace BatInspectorTests
{
  public class CsvTests : IDisposable
  {
    readonly string _dir = Directory.CreateTempSubdirectory().FullName;

    public void Dispose()
    {
      Directory.Delete(_dir, true);
    }

    string createFile(params string[] lines)
    {
      string name = Path.Combine(_dir, Path.GetRandomFileName() + ".csv");
      File.WriteAllLines(name, lines);
      return name;
    }

    Csv readLines(bool withHdr, params string[] lines)
    {
      Csv csv = new Csv();
      Assert.Equal(0, csv.read(createFile(lines), ";", withHdr));
      return csv;
    }

    /// <summary> small table used by most of the tests </summary>
    Csv createTable()
    {
      return readLines(true, "name;count;value", "a;1;1.5", "b;2;-2.5", "c;3;1e3");
    }

    static string[] content(Csv csv)
    {
      return Enumerable.Range(1, csv.RowCnt).Select(r => csv.getRowAsString(r)).ToArray();
    }

    // ---------- read ----------

    [Fact]
    public void readWithHeader()
    {
      Csv csv = createTable();
      Assert.Equal(4, csv.RowCnt);      // including header
      Assert.Equal(3, csv.ColCnt);
      Assert.Equal(2, csv.getColNr("count"));
      Assert.Equal("b", csv.getCell(3, "name"));
      Assert.Equal("b", csv.getCell(3, 1));
      Assert.False(csv.Changed);
    }

    [Fact]
    public void readWithoutHeader()
    {
      Csv csv = readLines(false, "a;1", "b;2");
      Assert.Equal(2, csv.RowCnt);
      Assert.Empty(csv.Cols);
      Assert.Equal("2", csv.getCell(2, 2));
      Assert.Equal("2", csv.getCell(2, "2"));   // column number as string
    }

    [Theory]
    [InlineData(",")]
    [InlineData("\t")]
    public void readWithOtherSeparator(string separator)
    {
      Csv csv = new Csv();
      Assert.Equal(0, csv.read(createFile($"x{separator}y", $"1;2{separator}3"), separator, true));
      Assert.Equal("1;2", csv.getCell(2, "x"));
      Assert.Equal("3", csv.getCell(2, "y"));
    }

    [Fact]
    public void emptyLinesAreIgnored()
    {
      Assert.Equal(new string[] { "x;y", "1;2", "3;4" }, content(readLines(true, "x;y", "", "1;2", "", "3;4", "")));
    }

    [Fact]
    public void shortRowsAreFilled()
    {
      Csv csv = readLines(true, "x;y;z", "1", "1;2;3");
      Assert.Equal("", csv.getCell(2, "z"));
      Assert.Equal("3", csv.getCell(3, "z"));
    }

    // nothing of the previous file may be left
    [Fact]
    public void readSecondFile()
    {
      Csv csv = createTable();
      csv.setCell(2, "name", "changed");
      Assert.Equal(0, csv.read(createFile("x;name", "1;2"), ";", true));
      Assert.Equal(new string[] { "x;name", "1;2" }, content(csv));
      Assert.Equal(2, csv.ColCnt);
      Assert.Equal(2, csv.getColNr("name"));
      Assert.True(csv.getColNr("count") < 1);
      Assert.False(csv.Changed);
    }

    [Fact]
    public void fileNameInQuotes()
    {
      string name = createFile("x;y");
      Csv csv = new Csv();
      Assert.Equal(0, csv.read("\"" + name + "\""));
      Assert.Equal(name, csv.FileName);
    }

    [Fact]
    public void missingFile()
    {
      Csv csv = new Csv();
      Assert.Equal(1, csv.read(Path.Combine(_dir, "missing.csv")));
      Assert.Equal(0, csv.RowCnt);
    }

    [Fact]
    public void headerWithMissingAndDuplicateNames()
    {
      Csv csv = readLines(true, "x;;x;y", "1;2;3;4");
      Assert.Equal(1, csv.getColNr("x"));             // the first one is used
      Assert.Equal(2, csv.getColNr("_colHeader1"));
      Assert.Equal(4, csv.getColNr("y"));
    }

    // ---------- read values ----------

    [Fact]
    public void readNumbers()
    {
      Csv csv = createTable();
      Assert.Equal(2, csv.getCellAsInt(3, "count"));
      Assert.Equal(-2.5, csv.getCellAsDouble(3, "value"));
      Assert.Equal(1000, csv.getCellAsDouble(4, "value"));
      Assert.Equal(1, csv.getCellAsDouble(2, 2));
    }

    [Fact]
    public void invalidNumbersAreZero()
    {
      Csv csv = readLines(true, "x;y", "abc;", "1.5;2");
      Assert.Equal(0, csv.getCellAsInt(2, "x"));
      Assert.Equal(0, csv.getCellAsDouble(2, "x"));
      Assert.Equal(0, csv.getCellAsInt(2, "y"));      // empty cell
      Assert.Equal(0, csv.getCellAsDouble(2, "y"));
      Assert.Equal(0, csv.getCellAsInt(3, "x"));      // not an integer
    }

    [Fact]
    public void readDate()
    {
      Csv csv = readLines(true, "date", "2025-05-10T22:59:57");
      Assert.Equal(new DateTime(2025, 5, 10, 22, 59, 57), csv.getCellAsDate(2, "date"));
      Assert.Equal(new DateTime(2025, 5, 10, 22, 59, 57), csv.getCellAsDate(2, 1));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 4)]
    public void cellOutsideOfTableIsEmpty(int row, int col)
    {
      Csv csv = createTable();
      Assert.Equal("", csv.getCell(row, col));
      Assert.Equal(0, csv.getCellAsInt(row, col));
      Assert.Equal(4, csv.RowCnt);     // table is not extended by reading
    }

    [Fact]
    public void unknownColumnName()
    {
      Csv csv = createTable();
      Assert.True(csv.getColNr("unknown") < 1);
      Assert.Equal("", csv.getCell(2, "unknown"));
    }

    [Fact]
    public void readRow()
    {
      Csv csv = createTable();
      Assert.Equal(new string[] { "a", "1", "1.5" }, csv.getRow(2));
      Assert.Equal("a|1|1.5", csv.getRowAsString(2, "|"));
      Assert.Empty(csv.getRow(0));
      Assert.Empty(csv.getRow(5));
    }

    // ---------- change values ----------

    // the decimal separator must not depend on the language of the computer
    [Theory]
    [InlineData("de-DE")]
    [InlineData("en-US")]
    public void writeNumbers(string culture)
    {
      CultureInfo old = CultureInfo.CurrentCulture;
      try
      {
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        Csv csv = createTable();
        csv.setCell(2, "count", -1234);
        csv.setCell(2, "value", 1234.5);
        Assert.Equal("a;-1234;1234.5", csv.getRowAsString(2));
        csv.setCell(3, 2, 7);
        csv.setCell(3, 3, 0.25);
        Assert.Equal("b;7;0.25", csv.getRowAsString(3));
        Assert.Equal(1234.5, csv.getCellAsDouble(2, "value"));
      }
      finally
      {
        CultureInfo.CurrentCulture = old;
      }
    }

    [Theory]
    [InlineData(1.23456, 2, "1.23")]
    [InlineData(1.5, 3, "1.500")]
    [InlineData(-0.126, 2, "-0.13")]
    [InlineData(7.4, 0, "7")]
    public void writeWithDecimals(double value, int decimals, string expected)
    {
      Csv csv = createTable();
      csv.setCell(2, "value", value, decimals);
      Assert.Equal(expected, csv.getCell(2, "value"));
    }

    [Fact]
    public void setCellAddsRows()
    {
      Csv csv = createTable();
      csv.setCell(7, "count", "x");
      Assert.Equal(7, csv.RowCnt);
      Assert.Equal("x", csv.getCell(7, "count"));
      Assert.Equal("", csv.getCell(6, "count"));
      Assert.True(csv.Changed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void setCellAddsColumns(bool withHdr)
    {
      Csv csv = new Csv(withHdr);
      csv.setCell(2, 3, "x");
      Assert.Equal(2, csv.RowCnt);
      Assert.Equal(3, csv.ColCnt);
      Assert.Equal("x", csv.getCell(2, 3));
      Assert.Equal("", csv.getCell(1, 3));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, -1)]
    public void setCellWithInvalidPosition(int row, int col)
    {
      Csv csv = createTable();
      string[] expected = content(csv);
      csv.setCell(row, col, "x");
      Assert.Equal(expected, content(csv));
    }

    // ---------- search ----------

    [Fact]
    public void findInColumn()
    {
      Csv csv = readLines(true, "x;y", "abc;1", "abcd;2", "abc;3");
      Assert.Equal(2, csv.findInCol("abc", "x"));
      Assert.Equal(3, csv.findInCol("abcd", 1));
      Assert.Equal(0, csv.findInCol("ab", "x"));      // complete cell is compared
      Assert.Equal(0, csv.findInCol("1", "x"));       // other column
    }

    [Fact]
    public void findInColumnFromStartRow()
    {
      Csv csv = readLines(true, "x;y", "abc;1", "abcd;2", "abc;3");
      Assert.Equal(2, csv.findInCol("abc", "x", 2));
      Assert.Equal(4, csv.findInCol("abc", "x", 3));
      Assert.Equal(0, csv.findInCol("abcd", "x", 4));
      Assert.Equal(0, csv.findInCol("abc", "x", 5));
      Assert.Equal(2, csv.findInCol("abc", "x", 0));
    }

    [Fact]
    public void findInUnknownColumn()
    {
      Csv csv = createTable();
      Assert.Equal(0, csv.findInCol("a", "unknown"));
      Assert.Equal(0, csv.findInCol("a", "name", "1", "unknown"));
      Assert.Equal(0, csv.findInCol("a", "unknown", "1", "count"));
      Assert.Equal(-1, csv.findFollowingRowInSortedList("a", "unknown"));
    }

    [Fact]
    public void findSubStringInColumn()
    {
      Csv csv = readLines(true, "x;y", "abc;1", "abcd;2", "abc;3");
      Assert.Equal(2, csv.findInCol("bc", "x", 1, true));
      Assert.Equal(3, csv.findInCol("bc", "x", 3, true));
      Assert.Equal(4, csv.findInCol("bc", "x", 4, true));
      Assert.Equal(0, csv.findInCol("cb", "x", 1, true));
    }

    [Fact]
    public void findTwoValues()
    {
      Csv csv = readLines(true, "x;y", "a;1", "a;2", "b;2", "a;2");
      Assert.Equal(3, csv.findInCol("a", "x", "2", "y"));
      Assert.Equal(4, csv.findInCol("b", 1, "2", 2));
      Assert.Equal(0, csv.findInCol("b", "x", "1", "y"));
    }

    [Fact]
    public void findInRow()
    {
      Csv csv = createTable();
      Assert.Equal(3, csv.findInRow(1, "value"));
      Assert.Equal(0, csv.findInRow(1, "a"));
      Assert.Equal(0, csv.findInRow(0, "a"));
      Assert.Equal(0, csv.findInRow(5, "a"));
    }

    // ---------- rows ----------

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

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void findRowInEmptyList(bool withHdr, int expected)
    {
      Csv csv = withHdr ? readLines(true, "x") : new Csv(false);
      Assert.Equal(expected, csv.findFollowingRowInSortedList("a", 1));
    }

    [Fact]
    public void findRowBehindSameValues()
    {
      Csv csv = readLines(true, "x", "a", "b", "b", "c");
      Assert.Equal(5, csv.findFollowingRowInSortedList("b", "x"));
    }

    [Fact]
    public void insertAndRemoveRows()
    {
      Csv csv = readLines(true, "x;y", "a;1", "a;1", "b;2");
      csv.insertRow(3);
      Assert.Equal(new string[] { "x;y", "a;1", ";", "a;1", "b;2" }, content(csv));
      csv.setCell(3, "y", "new");
      csv.removeRow(4);                // the content of row 2 is the same
      Assert.Equal(new string[] { "x;y", "a;1", ";new", "b;2" }, content(csv));
      Assert.True(csv.Changed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void removeInvalidRow(int row)
    {
      Csv csv = createTable();
      csv.removeRow(row);
      Assert.Equal(4, csv.RowCnt);
      Assert.False(csv.Changed);
    }

    [Fact]
    public void addRows()
    {
      Csv csv = createTable();
      csv.addRow();
      csv.addRow(new List<string> { "d", "4", "0" });
      Assert.Equal(6, csv.RowCnt);
      Assert.Equal("", csv.getCell(5, "value"));
      Assert.Equal("4", csv.getCell(6, "count"));
      Assert.True(csv.Changed);
    }

    // ---------- columns ----------

    [Fact]
    public void insertColumnWithHeader()
    {
      Csv csv = readLines(true, "x;y", "a;1", "b;2");
      csv.insertCol(2, "0", "new");
      Assert.Equal(new string[] { "x;new;y", "a;0;1", "b;0;2" }, content(csv));
      Assert.Equal(3, csv.ColCnt);
      Assert.Equal(2, csv.getColNr("new"));
      Assert.Equal(3, csv.getColNr("y"));
      Assert.Equal("1", csv.getCell(2, "y"));
      Assert.True(csv.Changed);
    }

    [Fact]
    public void appendColumn()
    {
      Csv csv = readLines(true, "x;y", "a;1", "b");      // last row is shorter
      csv.insertCol(3, "0", "new");
      Assert.Equal(new string[] { "x;y;new", "a;1;0", "b;;0" }, content(csv));
    }

    [Theory]
    [InlineData(1, "0;1;2", 2, 3)]
    [InlineData(2, "1;0;2", 1, 3)]
    [InlineData(3, "1;2;0", 1, 2)]
    public void insertColumnWithoutHeader(int col, string expected, int colX, int colY)
    {
      Csv csv = readLines(true, "x;y", "1;2");
      csv.insertCol(col, "0");
      Assert.Equal(expected, csv.getRowAsString(2));
      Assert.Equal(colX, csv.getColNr("x"));
      Assert.Equal(colY, csv.getColNr("y"));
      Assert.Equal("1", csv.getCell(2, "x"));
      Assert.Equal("2", csv.getCell(2, "y"));
    }

    [Fact]
    public void insertInvalidColumn()
    {
      Csv csv = createTable();
      csv.insertCol(0, "0", "new");
      Assert.Equal(3, csv.ColCnt);
    }

    [Fact]
    public void removeColumn()
    {
      Csv csv = createTable();
      csv.removeCol("name");
      Assert.Equal(new string[] { "count;value", "1;1.5", "2;-2.5", "3;1e3" }, content(csv));
      Assert.Equal(2, csv.ColCnt);
      Assert.Equal(1, csv.getColNr("count"));
      Assert.Equal("1e3", csv.getCell(4, "value"));
    }

    [Fact]
    public void removeColumnWithDuplicateNames()
    {
      Csv csv = readLines(true, "x;x;;y;z", "1;2;3;4;5");
      csv.removeCol("y");
      Assert.Equal(new string[] { "x;x;;z", "1;2;3;5" }, content(csv));
      Assert.Equal(1, csv.getColNr("x"));
      Assert.Equal(4, csv.getColNr("z"));
    }

    [Fact]
    public void removeLastColumn()
    {
      string name = createFile("x;y;z", "1;2;3", "4;5");     // last row is shorter
      Csv csv = new Csv();
      csv.read(name, ";", true);
      csv.removeCol("z");
      Assert.Equal(new string[] { "x;y", "1;2", "4;5" }, content(csv));
      Assert.Equal(2, csv.ColCnt);
      Assert.True(csv.getColNr("z") < 1);
      Assert.True(csv.Changed);
      Assert.Equal(0, csv.save());
      Assert.Equal(new string[] { "x;y", "1;2", "4;5" }, File.ReadAllLines(name));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void removeInvalidColumn(int col)
    {
      Csv csv = createTable();
      csv.removeCol(col);
      Assert.Equal(3, csv.ColCnt);
    }

    // ---------- create and save ----------

    [Fact]
    public void createFromHeader()
    {
      Csv csv = new Csv("x;y");
      csv.addRow();
      csv.setCell(2, "y", 5);
      Assert.Equal(new string[] { "x;y", ";5" }, content(csv));
      Assert.Equal(2, csv.ColCnt);

      string name = Path.Combine(_dir, "new.csv");
      Assert.Equal(0, csv.saveAs(name));
      Assert.Equal(name, csv.FileName);
      Assert.False(csv.Changed);
      Assert.Equal(new string[] { "x;y", ";5" }, File.ReadAllLines(name));
    }

    [Fact]
    public void createFromHeaderWithOtherSeparator()
    {
      Csv csv = new Csv("x,y", ',');
      Assert.Equal(2, csv.getColNr("y"));
      csv.addRow();
      csv.setCell(2, "x", "a");
      csv.setCell(2, "y", "b");
      string name = Path.Combine(_dir, "new.csv");
      csv.saveAs(name);
      Assert.Equal(new string[] { "x,y", "a,b" }, File.ReadAllLines(name));
    }

    [Fact]
    public void saveUnchangedFileWithNewName()
    {
      Csv csv = createTable();
      string name = Path.Combine(_dir, "copy.csv");
      Assert.Equal(0, csv.saveAs(name));
      Assert.Equal(content(csv), File.ReadAllLines(name));

      // same name: nothing to do
      File.WriteAllText(name, "changed by another program");
      Assert.Equal(0, csv.saveAs(name));
      Assert.Equal("changed by another program", File.ReadAllText(name));
    }

    // e.g. project without evaluation
    [Fact]
    public void emptyTableIsNotSaved()
    {
      string name = Path.Combine(_dir, "empty.csv");
      Assert.Equal(0, new Csv().saveAs(name));
      Assert.False(File.Exists(name));
    }

    [Fact]
    public void createColumnsFromHeader()
    {
      Csv csv = new Csv();
      csv.initColNames("x;y;z", true);
      Assert.Equal(new string[] { "x;y;z" }, content(csv));
      Assert.Equal(3, csv.getColNr("z"));
    }

    [Theory]
    [InlineData(";")]
    [InlineData(",")]
    public void saveKeepsSeparator(string separator)
    {
      string name = createFile($"x{separator}y", $"1{separator}2");
      Csv csv = new Csv();
      csv.read(name, separator, true);
      csv.setCell(2, "x", "ä");
      csv.save();
      Assert.Equal(new string[] { $"x{separator}y", $"ä{separator}2" }, File.ReadAllLines(name));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void saveWithBackup(bool withBackup)
    {
      string name = createFile("x", "1");
      File.WriteAllText(name + ".bak", "old backup");
      Csv csv = new Csv();
      csv.read(name, ";", true);
      csv.setCell(2, "x", "2");
      csv.save(withBackup);
      Assert.Equal(new string[] { "x", "2" }, File.ReadAllLines(name));
      Assert.Equal(withBackup ? new string[] { "x", "1" } : new string[] { "old backup" }, File.ReadAllLines(name + ".bak"));
    }

    // e.g. the file is opened in Excel
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void changesAreKeptIfFileIsLocked(bool withBackup)
    {
      string name = createFile("x", "1");
      Csv csv = new Csv();
      csv.read(name, ";", true);
      csv.setCell(2, "x", "2");
      using (new FileStream(name, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
      {
        Assert.NotEqual(0, csv.save(withBackup));
        Assert.True(csv.Changed);
      }
      Assert.Equal(new string[] { "x", "1" }, File.ReadAllLines(name));

      Assert.Equal(0, csv.save(withBackup));
      Assert.False(csv.Changed);
      Assert.Equal(new string[] { "x", "2" }, File.ReadAllLines(name));
    }

    [Fact]
    public void saveInMissingDirectory()
    {
      Csv csv = createTable();
      csv.setCell(2, "name", "new");
      Assert.NotEqual(0, csv.saveAs(Path.Combine(_dir, "missing", "a.csv")));
      Assert.True(csv.Changed);
    }

    [Fact]
    public void unchangedFileIsNotWritten()
    {
      string name = createFile("x", "1");
      Csv csv = new Csv();
      csv.read(name, ";", true);
      File.WriteAllText(name, "changed by another program");
      csv.save();
      Assert.Equal("changed by another program", File.ReadAllText(name));
      Assert.False(File.Exists(name + ".bak"));
    }

    [Fact]
    public void clearTable()
    {
      Csv csv = createTable();
      csv.clear();
      Assert.Equal(0, csv.RowCnt);
      Assert.Equal(0, csv.ColCnt);
      Assert.Empty(csv.Cols);
    }
  }
}
