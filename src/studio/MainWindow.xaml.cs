// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;

namespace WinTkaa.Studio;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void MinimizeWindow(object sender, RoutedEventArgs args) => SystemCommands.MinimizeWindow(this);

    private void ToggleMaximizeWindow(object sender, RoutedEventArgs args)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void CloseWindow(object sender, RoutedEventArgs args) => SystemCommands.CloseWindow(this);
}
