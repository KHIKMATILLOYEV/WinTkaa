// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;

namespace WinTkaa.Studio;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        var window = new MainWindow();
        MainWindow = window;

        if (args.Args is ["--smoke-test"])
        {
            bool initialized = Environment.Is64BitProcess
                && window.IsInitialized
                && window.Content is FrameworkElement
                && window.Title == "WinTkaa Studio";
            Shutdown(initialized ? 0 : 1);
            return;
        }

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
    }
}
