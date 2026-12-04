// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Windows;
using System.Windows.Automation;

namespace WinTkaa.Studio;

public partial class SavePresetWindow : Window
{
    private string? existingName;
    private string deletePromptKey = "DeletePresetPrompt";

    public string PresetName => NameBox.Text.Trim();
    public bool DeleteRequested { get; private set; }

    public SavePresetWindow()
    {
        InitializeComponent();
        NameBox.MaxLength = StudioPresetFile.NameLimit;
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    internal void UseProfileLabels(StudioText text)
    {
        NameLabel.Text = text["ProfileName"];
        AutomationProperties.SetName(NameBox, text["ProfileName"]);
        DeletePresetButton.Content = text["DeleteProfile"];
        deletePromptKey = "DeleteProfilePrompt";
    }

    internal void EnableManagement(string name)
    {
        existingName = name;
        NameBox.Text = name;
        DeletePresetButton.Visibility = Visibility.Visible;
    }

    private void DeletePreset(object sender, RoutedEventArgs args)
    {
        if (existingName is null || DataContext is not StudioViewModel viewModel)
            return;

        string question = string.Format(CultureInfo.CurrentCulture, viewModel.Text[deletePromptKey], existingName);
        if (MessageBox.Show(this, question, Title, MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) == MessageBoxResult.Yes)
        {
            DeleteRequested = true;
            DialogResult = true;
        }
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
