/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2026-12-30                                       
 *   Copyright (C) 2026: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/

using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;
using BatInspector.Properties;

namespace BatInspector.Forms
{
  /// <summary>
  /// creates the formatted text for the results of the species check, see BatInfo.
  /// Has to be called in the GUI thread
  /// </summary>
  public static class SpeciesResultDoc
  {
    /// <summary>
    /// list of possible species, see BatInfo.checkBatSpecies()
    /// </summary>
    public static FlowDocument create(List<BatInfo.CheckResult> results, bool localNames, RequestNavigateEventHandler? evHandler)
    {
      DocHelperRtf doc = new DocHelperRtf();
      foreach (BatInfo.CheckResult r in results)
      {
        string reg = r.OccursAtLocation ? "" : $"({MyResources.NotRegional})";
        doc.addText("\n");
        doc.addText($"{r.getSpeciesName(localNames)} [{r.Confidence}%]", true, false, new SolidColorBrush(Colors.Black));
        if (r.Unambiguous)
          doc.addText($": {reg} {MyResources.Unambiguous} {r.AdditionalInfo} -- {MyResources.BatInfo_buildResults_See}: ");
        else
          doc.addText($": {reg} , {r.AdditionalInfo} -- {MyResources.BatInfo_buildResults_See}: ");
        addPdfLink(doc, r, evHandler);
      }

      doc.addText("\n");
      if (results.Count == 0)
        doc.addText(MyResources.msgNoMatchingCriteria);
      else if (results.Count > 1)
      {
        string summary = BatInfo.summarizeResults(results, localNames);
        doc.addText("===>\n");
        doc.addText(summary, summary != BatInfo.UNKNOWN);
      }
      return doc.Doc;
    }

    /// <summary>
    /// comparison with a single species, see BatInfo.checkAgainstOneSpecies()
    /// </summary>
    public static FlowDocument create(BatInfo.CheckResult result, bool localNames, RequestNavigateEventHandler? evHandler)
    {
      DocHelperRtf doc = new DocHelperRtf();
      doc.addText($"{MyResources.BatInfoTestFor} {result.getSpeciesName(localNames)}   ");
      if (result.PdfName != "")     // empty if the species is not in the list
        addPdfLink(doc, result, evHandler);
      doc.addText("\n\n");
      doc.addText($"{MyResources.Confidence}: {result.Confidence}% \n\n");
      if (result.Unambiguous)
        doc.addText($"{MyResources.Unambiguous}: {result.UniqueCriteria}\n\n");
      doc.addText(result.AdditionalInfo);
      return doc.Doc;
    }

    private static void addPdfLink(DocHelperRtf doc, BatInfo.CheckResult result, RequestNavigateEventHandler? evHandler)
    {
      doc.addHyperlink("PDF", AppDomain.CurrentDomain.BaseDirectory + result.PdfName + $"#page={result.PageNr}", evHandler);
    }
  }
}
