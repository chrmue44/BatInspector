/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2026-12-30                                       
 *   Copyright (C) 2026: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/

using System.Collections.Concurrent;
using BatInspector.Properties;
using libParser;

namespace BatInspector
{
  /// <summary>
  /// all questions the program logic may ask. The names are used on the command line and in scripts
  /// </summary>
  public enum enQuestion
  {
    USE_FILE_DATE,         // no time in file name: use date of file instead?
    DELETE_WITHOUT_CALLS,  // all calls would be cut out of a recording: move it to the deleted files instead?
    REPLACE_INFO_FILES,    // replace existing info files (*.xml) when creating a project?
    SKIP_MISSING_REPORT,   // project without evaluation found: skip it and continue?
    UPDATE_BAT_INFO,       // newer BatInfo.json available: overwrite existing file?
    UPDATE_BAT_REGIONS     // newer BatSpeciesRegions.json available: overwrite existing file?
  }

  /// <summary>
  /// communication with the user, implemented by the GUI
  /// </summary>
  public interface IUserDialog
  {
    /// <returns>true: yes (or OK)</returns>
    bool ask(UserQuestion question);
    void showError(string text);
  }

  /// <summary>
  /// A question to the user. The answer is taken from the first of these sources that knows one:
  /// 1. the running script, see script function setAnswer()
  /// 2. the command line, option --answer
  /// 3. the user (GUI only)
  /// 4. the default answer of the question
  /// </summary>
  public class UserQuestion
  {
    // Default: answer if nobody can be asked (command line). It should be the choice that lets the
    // program continue without destroying data.
    static readonly UserQuestion[] _questions =
    {
      new UserQuestion(enQuestion.USE_FILE_DATE, true, () => MyResources.MsgDatTimeError) { OkCancel = true },
      new UserQuestion(enQuestion.DELETE_WITHOUT_CALLS, false, () => MyResources.msgNoCallsLeft) { IsWarning = true },
      new UserQuestion(enQuestion.REPLACE_INFO_FILES, false, () => MyResources.ProjectmsgReplaceInfo),
      new UserQuestion(enQuestion.SKIP_MISSING_REPORT, true, () => MyResources.QueryReportMissing) { IsWarning = true },
      new UserQuestion(enQuestion.UPDATE_BAT_INFO, false, () => MyResources.msgNewVerBatInfo),
      new UserQuestion(enQuestion.UPDATE_BAT_REGIONS, false, () => MyResources.msgNewVerBatRegions)
    };

    static readonly ConcurrentDictionary<enQuestion, bool> _cmdLineAnswers = new ConcurrentDictionary<enQuestion, bool>();

    // only visible in the thread executing the script (and threads started from there). Therefore
    // answers of a script never affect what the user does in the GUI in the meantime
    static readonly AsyncLocal<ConcurrentDictionary<enQuestion, bool>?> _scriptAnswers = new AsyncLocal<ConcurrentDictionary<enQuestion, bool>?>();

    readonly Func<string> _text;

    public enQuestion Id { get; }
    public bool Default { get; }
    public string Text { get { return _text(); } }

    /// <summary> show buttons OK/Cancel instead of Yes/No </summary>
    public bool OkCancel { get; private set; } = false;
    public bool IsWarning { get; private set; } = false;

    /// <summary> null: there is no GUI, nobody can be asked </summary>
    public static IUserDialog? Dialog { get; set; } = null;

    // function for the text, because the language may be changed after the program start
    private UserQuestion(enQuestion id, bool defaultAnswer, Func<string> text)
    {
      Id = id;
      Default = defaultAnswer;
      _text = text;
    }

    public static bool ask(enQuestion id)
    {
      UserQuestion question = _questions.First(q => q.Id == id);
      bool answer;
      string source;
      if (_scriptAnswers.Value?.TryGetValue(id, out answer) == true)
        source = "script";
      else if (_cmdLineAnswers.TryGetValue(id, out answer))
        source = "command line";
      else if (Dialog != null)
        return Dialog.ask(question);
      else
      {
        answer = question.Default;
        source = "default";
      }
      DebugLog.log($"{id}: {question.Text} => {(answer ? "yes" : "no")} ({source})", enLogType.INFO);
      return answer;
    }

    /// <summary>
    /// show an error message, without GUI it is written to the log
    /// </summary>
    public static void showError(string text)
    {
      if (Dialog != null)
        Dialog.showError(text);
      else
        DebugLog.log(text, enLogType.ERROR);
    }

    /// <summary>
    /// set the answer for the whole program run
    /// </summary>
    public static void setCmdLineAnswer(enQuestion id, bool answer)
    {
      _cmdLineAnswers[id] = answer;
    }

    public static void clearCmdLineAnswers()
    {
      _cmdLineAnswers.Clear();
    }

    /// <summary>
    /// set the answer for the running script
    /// </summary>
    /// <returns>false if called outside of a script</returns>
    public static bool setScriptAnswer(enQuestion id, bool answer)
    {
      if (_scriptAnswers.Value == null)
        return false;
      _scriptAnswers.Value[id] = answer;
      return true;
    }

    /// <summary>
    /// execute an action (and all threads started by it) with the answers of a script
    /// </summary>
    public static void runWithScriptAnswers(ConcurrentDictionary<enQuestion, bool> answers, Action action)
    {
      ConcurrentDictionary<enQuestion, bool>? old = _scriptAnswers.Value;
      _scriptAnswers.Value = answers;
      try
      {
        action();
      }
      finally
      {
        _scriptAnswers.Value = old;
      }
    }

    /// <summary>
    /// convert name of question and answer
    /// </summary>
    /// <param name="answer">yes/no, true/false or 1/0</param>
    /// <param name="errText">contains a list of the valid questions in case of an error</param>
    public static bool parse(string name, string answer, out enQuestion id, out bool value, out string errText)
    {
      value = false;
      errText = "";
      // no Enum.TryParse(), it would also accept any number
      UserQuestion? question = _questions.FirstOrDefault(q => q.Id.ToString().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
      id = question?.Id ?? enQuestion.USE_FILE_DATE;
      if (question == null)
      {
        errText = $"unknown question '{name}', valid: {getHelp()}";
        return false;
      }
      switch (answer.Trim().ToLower())
      {
        case "yes":
        case "true":
        case "1":
          value = true;
          return true;
        case "no":
        case "false":
        case "0":
          return true;
        default:
          errText = $"invalid answer '{answer}' for {name}, valid: yes, no";
          return false;
      }
    }

    /// <summary>
    /// list of all questions with their default answers
    /// </summary>
    public static string getHelp()
    {
      return string.Join(", ", _questions.Select(q => $"{q.Id} (default: {(q.Default ? "yes" : "no")})"));
    }
  }
}
