// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace WinTkaa.Studio;

internal sealed record TintChoice(string Hex, Brush Swatch);

internal sealed class ZoneEditor : ObservableObject
{
    private static readonly TintChoice[] Tints =
    [
        Choice(0x202638), Choice(0x37405C), Choice(0x59658A), Choice(0xBEC9DD),
        Choice(0xECEAF1), Choice(0x3A315C), Choice(0x705DA8), Choice(0xC1ADEF),
        Choice(0x214556), Choice(0x4D849B), Choice(0x85BECC), Choice(0x467768),
        Choice(0x77AA94), Choice(0x795062), Choice(0xAC7273), Choice(0xD2A078)
    ];

    private readonly Action<string> changed;
    private ZoneAppearance appearance;
    private string label;

    public ZoneEditor(string key, ZoneAppearance appearance, Action<string> changed)
    {
        Key = key;
        label = key;
        this.appearance = appearance;
        this.changed = changed;
        SelectTintCommand = new RelayCommand<TintChoice>(choice =>
        {
            if (choice is not null)
            {
                Tint = choice.Hex;
                IsTintPickerOpen = false;
            }
        });
    }

    private bool isTintPickerOpen;
    private bool isSelected;

    public string Key { get; }
    public bool IsSelected { get => isSelected; set => SetProperty(ref isSelected, value); }
    public TintChoice[] TintChoices => Tints;
    public IRelayCommand<TintChoice> SelectTintCommand { get; }
    public bool IsTintPickerOpen { get => isTintPickerOpen; set => SetProperty(ref isTintPickerOpen, value); }
    public string Label { get => label; set => SetProperty(ref label, value); }
    public ZoneAppearance Appearance
    {
        get => appearance;
        set
        {
            if (SetProperty(ref appearance, value))
            {
                OnPropertyChanged(nameof(Opacity));
                OnPropertyChanged(nameof(ShowIcons));
                OnPropertyChanged(nameof(Tint));
                OnPropertyChanged(nameof(Swatch));
            }
        }
    }

    public double Opacity
    {
        get => appearance.Opacity;
        set
        {
            var updated = appearance with { Opacity = Math.Clamp(value, 0, 100) };
            if (updated != appearance)
            {
                Appearance = updated;
                changed(Key + nameof(Opacity));
            }
        }
    }

    public bool ShowIcons
    {
        get => appearance.ShowIcons;
        set
        {
            if (value == appearance.ShowIcons)
                return;
            Appearance = appearance with { ShowIcons = value };
            changed(Key + nameof(ShowIcons));
        }
    }

    public string Tint
    {
        get => $"#{appearance.Color.R:X2}{appearance.Color.G:X2}{appearance.Color.B:X2}";
        set
        {
            string digits = value.Trim().TrimStart('#');
            if (digits.Length != 6 || !int.TryParse(digits, NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out int rgb))
                throw new FormatException("#RRGGBB");
            var updated = appearance with { Color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb) };
            if (updated != appearance)
            {
                Appearance = updated;
                changed(Key + nameof(Tint));
            }
        }
    }

    public Brush Swatch => new SolidColorBrush(appearance.Color);

    private static TintChoice Choice(int rgb)
    {
        var swatch = DesktopArt.Brush(rgb);
        swatch.Freeze();
        return new TintChoice($"#{rgb:X6}", swatch);
    }
}
