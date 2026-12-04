// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;

namespace WinTkaa.Studio;

public partial class MainWindow : Window
{
    public static RoutedCommand ManagePresetCommand { get; } = new();
    public static RoutedCommand ManageProfileCommand { get; } = new();
    public static RoutedCommand ExportProfileCommand { get; } = new();

    private static readonly DependencyPropertyKey CompactNavigationPropertyKey =
        DependencyProperty.RegisterReadOnly(nameof(CompactNavigation), typeof(bool), typeof(MainWindow),
            new PropertyMetadata(false));

    public static readonly DependencyProperty CompactNavigationProperty =
        CompactNavigationPropertyKey.DependencyProperty;

    private static readonly DependencyPropertyKey CompactHeightPropertyKey =
        DependencyProperty.RegisterReadOnly(nameof(CompactHeight), typeof(bool), typeof(MainWindow),
            new PropertyMetadata(false));

    public static readonly DependencyProperty CompactHeightProperty =
        CompactHeightPropertyKey.DependencyProperty;

    public MainWindow()
    {
        InitializeComponent();
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized)
            {
                foreach (var scene in StudioPreviewImage.Descendants(this).OfType<MonitorScene3D>())
                    scene.StopMotion();
            }
        };
        SizeChanged += (_, change) =>
        {
            SetValue(CompactNavigationPropertyKey, change.NewSize.Width < 1010);
            SetValue(CompactHeightPropertyKey, change.NewSize.Height < 600);
        };
    }

    public bool CompactNavigation => (bool)GetValue(CompactNavigationProperty);
    public bool CompactHeight => (bool)GetValue(CompactHeightProperty);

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

    private void ManagePreset(object sender, ExecutedRoutedEventArgs args)
    {
        if (DataContext is not StudioViewModel viewModel || args.Parameter is not PresetCard { IsCustom: true } card)
            return;

        var dialog = new SavePresetWindow { Owner = this, DataContext = viewModel, Title = viewModel.Text["ManagePreset"] };
        dialog.EnableManagement(card.Name);
        if (dialog.ShowDialog() != true)
            return;

        if (dialog.DeleteRequested)
            viewModel.DeletePreset(card.Preset.Id);
        else
            viewModel.RenamePreset(card.Preset.Id, dialog.PresetName);
    }

    private void SaveProfile(object sender, RoutedEventArgs args)
    {
        if (DataContext is not StudioViewModel viewModel)
            return;

        var dialog = new SavePresetWindow { Owner = this, DataContext = viewModel, Title = viewModel.Text["SaveProfile"] };
        dialog.UseProfileLabels(viewModel.Text);
        if (dialog.ShowDialog() == true)
            viewModel.AddProfile(dialog.PresetName);
    }

    private void ManageProfile(object sender, ExecutedRoutedEventArgs args)
    {
        if (DataContext is not StudioViewModel viewModel || args.Parameter is not WorkspaceProfileCard card)
            return;

        var dialog = new SavePresetWindow { Owner = this, DataContext = viewModel, Title = viewModel.Text["ManageProfile"] };
        dialog.UseProfileLabels(viewModel.Text);
        dialog.EnableManagement(card.Name);
        if (dialog.ShowDialog() != true)
            return;

        if (dialog.DeleteRequested)
            viewModel.DeleteProfile(card.Profile.Id);
        else
            viewModel.RenameProfile(card.Profile.Id, dialog.PresetName);
    }

    private void ImportProfile(object sender, RoutedEventArgs args)
    {
        if (DataContext is not StudioViewModel viewModel)
            return;

        var dialog = new OpenFileDialog
        {
            Title = viewModel.Text["ImportProfile"],
            Filter = $"{viewModel.Text["ProfileFileType"]} (*.wintkaa-profile.json)|*.wintkaa-profile.json"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try { viewModel.ImportProfile(StudioWorkspaceProfileFile.Read(dialog.FileName)); }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, viewModel.Text["ProfileImportError"], Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExportProfile(object sender, ExecutedRoutedEventArgs args)
    {
        if (DataContext is not StudioViewModel viewModel || args.Parameter is not WorkspaceProfileCard card)
            return;

        var dialog = new SaveFileDialog
        {
            Title = viewModel.Text["ExportProfile"],
            FileName = "WinTkaa-Profile.wintkaa-profile.json",
            DefaultExt = ".wintkaa-profile.json",
            Filter = $"{viewModel.Text["ProfileFileType"]} (*.wintkaa-profile.json)|*.wintkaa-profile.json"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try { StudioWorkspaceProfileFile.Write(dialog.FileName, card.Profile); }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, viewModel.Text["ProfileExportError"], Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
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

    private void SaveSnapshot(object sender, RoutedEventArgs args)
    {
        if (DataContext is not StudioViewModel viewModel)
            return;

        var dialog = new SaveFileDialog
        {
            Title = viewModel.Text["SnapshotTitle"],
            FileName = "WinTkaa-Preview.png",
            DefaultExt = ".png",
            Filter = "PNG (*.png)|*.png"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var monitor = viewModel.Use3D
                ? StudioPreviewImage.Descendants(this).OfType<MonitorScene3D>().FirstOrDefault(view => view.IsVisible)
                : null;
            if (monitor is not null)
                StudioPreviewImage.WriteView(dialog.FileName, monitor, scale: 2);
            else
                StudioPreviewImage.WriteDesktop(dialog.FileName, viewModel.SceneDesign, viewModel.Backdrop, viewModel.RenderAspect);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show(this, viewModel.Text["SnapshotError"], Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
