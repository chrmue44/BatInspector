/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2026-12-30                                       
 *   Copyright (C) 2026: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/

using System.Windows;
using BatInspector.Properties;

namespace BatInspector.Forms
{
  /// <summary>
  /// shows questions and messages of the program logic as message box
  /// </summary>
  public class UserDialog : IUserDialog
  {
    public bool ask(UserQuestion question)
    {
      MessageBoxResult res = show(question.Text,
                                  question.IsWarning ? MyResources.Warning : MyResources.msgQuestion,
                                  question.OkCancel ? MessageBoxButton.OKCancel : MessageBoxButton.YesNo,
                                  question.IsWarning ? MessageBoxImage.Warning : MessageBoxImage.Question);
      return (res == MessageBoxResult.Yes) || (res == MessageBoxResult.OK);
    }

    public void showError(string text)
    {
      show(text, MyResources.Error, MessageBoxButton.OK, MessageBoxImage.Exclamation);
    }

    private static MessageBoxResult show(string text, string caption, MessageBoxButton buttons, MessageBoxImage image)
    {
      MainWindow? win = App.MainWin;
      // during program start there is no main window yet
      if (win == null)
        return System.Windows.MessageBox.Show(text, caption, buttons, image);

      // may be called from a background thread
      return win.Dispatcher.Invoke(() => win.IsVisible ?
                                         System.Windows.MessageBox.Show(win, text, caption, buttons, image) :
                                         System.Windows.MessageBox.Show(text, caption, buttons, image));
    }
  }
}
