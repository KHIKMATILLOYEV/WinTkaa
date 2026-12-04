// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;

namespace WinTkaa.Studio;

internal static class StudioPalette
{
    private static readonly string[] Keys =
    [
        "Canvas", "Sidebar", "Surface", "Raised", "Hover", "Outline", "Text",
        "Muted", "Accent", "AccentSurface", "Stage", "Success", "OnAccent"
    ];

    public static void Apply(StudioTheme theme)
    {
        var resources = Application.Current.Resources.MergedDictionaries;
        int existing = -1;
        for (int i = 0; i < resources.Count; i++)
        {
            if (resources[i]["StudioPalette"] is StudioTheme previous)
            {
                if (previous == theme)
                    return;
                existing = i;
                break;
            }
        }

        int[] values = theme switch
        {
            StudioTheme.Light =>
                [0xF2F3F8, 0xE8EBF3, 0xFFFFFF, 0xF5F5FA, 0xE5E5F4, 0xCFD3E2, 0x242741,
                 0x535C75, 0x4B3992, 0xE6DFF8, 0xDFE3EF, 0x226247, 0xFFFFFF],
            StudioTheme.Contrast =>
                [0x090A0B, 0x0F1012, 0x070809, 0x141517, 0x232532, 0xB5BACD, 0xFFFFFF,
                 0xE0E3EE, 0xF6DC90, 0x362F21, 0x16181D, 0x8FECCA, 0x131211],
            _ => [0x13151D, 0x171922, 0x1B1E28, 0x222532, 0x2B2D40, 0x35394C, 0xF1F2FA,
                  0xADB3C8, 0xCEBDFF, 0x342B4E, 0x161923, 0x8EDDCA, 0x201836]
        };

        // Replace the whole palette so that DynamicResource consumers update in one pass.
        var updated = new ResourceDictionary { ["StudioPalette"] = theme };
        for (int i = 0; i < Keys.Length; i++)
        {
            var brush = DesktopArt.Brush(values[i]);
            brush.Freeze();
            updated.Add(Keys[i] + "Brush", brush);
        }

        if (existing < 0)
            resources.Add(updated);
        else
            resources[existing] = updated;
    }
}
