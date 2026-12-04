// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;

namespace WinTkaa.Studio;

public partial class SavePresetWindow : Window
{
    public string PresetName => NameBox.Text.Trim();

    public SavePresetWindow()
    {
        InitializeComponent();
        NameBox.MaxLength = StudioPresetFile.NameLimit;
        Loaded += (_, _) => NameBox.Focus();
    }

    private void SavePreset(object sender, RoutedEventArgs args)
    {
        if (StudioPresetFile.IsValidName(PresetName))
            DialogResult = true;
        else
        {
            ValidationMessage.Visibility = Visibility.Visible;
            NameBox.Focus();
        }
    }
}
