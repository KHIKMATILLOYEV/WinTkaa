// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;
using Microsoft.Win32;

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

    private void SavePreset(object sender, RoutedEventArgs args)
    {
        if (DataContext is not StudioViewModel viewModel)
            return;

        var dialog = new SavePresetWindow { Owner = this, DataContext = viewModel };
        if (dialog.ShowDialog() == true)
            viewModel.AddPreset(dialog.PresetName, viewModel.EditableDesign);
    }

    private void ImportPreset(object sender, RoutedEventArgs args)
    {
        if (DataContext is not StudioViewModel viewModel)
            return;

        var dialog = new OpenFileDialog
        {
            Title = viewModel.Text["ImportPreset"],
            Filter = $"{viewModel.Text["FileType"]} (*.wintkaa.json)|*.wintkaa.json"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var imported = StudioPresetFile.Read(dialog.FileName);
            viewModel.AddPreset(imported.Name, imported.Design);
            viewModel.NavigateCommand.Execute(StudioPage.Editor);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, viewModel.Text["ImportError"], Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExportPreset(object sender, RoutedEventArgs args)
    {
        if (DataContext is not StudioViewModel viewModel)
            return;

        var dialog = new SaveFileDialog
        {
            Title = viewModel.Text["ExportPreset"],
            FileName = "WinTkaa-Preset.wintkaa.json",
            DefaultExt = ".wintkaa.json",
            Filter = $"{viewModel.Text["FileType"]} (*.wintkaa.json)|*.wintkaa.json"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try { StudioPresetFile.Write(dialog.FileName, viewModel.PresetName, viewModel.EditableDesign); }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, viewModel.Text["ExportError"], Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
