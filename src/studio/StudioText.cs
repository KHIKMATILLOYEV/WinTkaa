// SPDX-License-Identifier: GPL-3.0-only
namespace WinTkaa.Studio;

internal enum StudioLanguage { Russian, English, Uzbek }

internal sealed class StudioText(StudioLanguage language)
{
    private static readonly Dictionary<string, (string Russian, string English, string Uzbek)> Labels = new()
    {
        ["Workspace"] = ("Рабочая область", "Workspace", "Ish maydoni"),
        ["Minimize"] = ("Свернуть", "Minimize", "Yig‘ish"),
        ["Maximize"] = ("Размер окна", "Window size", "Oyna o‘lchami"),
        ["Close"] = ("Закрыть", "Close", "Yopish"),
        ["Editor"] = ("Редактор", "Editor", "Muharrir"),
        ["Gallery"] = ("Пресеты", "Presets", "Uslublar"),
        ["Settings"] = ("Настройки", "Settings", "Sozlamalar"),
        ["EditorTitle"] = ("Редактор панели задач", "Taskbar editor", "Vazifalar paneli muharriri"),
        ["GalleryTitle"] = ("Галерея пресетов", "Preset gallery", "Uslublar galereyasi"),
        ["SettingsTitle"] = ("Настройки Studio", "Studio settings", "Studio sozlamalari"),
        ["Detail"] = ("Детали панели", "Taskbar detail", "Panel tafsilotlari"),
        ["ShapeTab"] = ("Форма", "Shape", "Shakl"),
        ["ZonesTab"] = ("Зоны", "Zones", "Qismlar"),
        ["Preview"] = ("Предпросмотр", "Preview", "Oldindan ko‘rish"),
        ["Monitor"] = ("Дисплей", "Display", "Displey"),
        ["OfflineMonitor"] = ("Локальный дисплей", "Local display", "Mahalliy displey"),
        ["Ready"] = ("Core · симуляция", "Core · simulation", "Core · simulyatsiya"),
        ["Connecting"] = ("Подключение…", "Connecting…", "Ulanmoqda…"),
        ["Offline"] = ("Локальный режим", "Offline preview", "Mahalliy rejim"),
        ["Retry"] = ("Обновить дисплеи", "Refresh displays", "Displeylarni yangilash"),
        ["Before"] = ("Эталонный вид", "Reference view", "Namunaviy ko‘rinish"),
        ["Compare"] = ("Сравнить", "Compare", "Solishtirish"),
        ["Rotate"] = ("Поворот", "Rotation", "Burilish"),
        ["Inspector"] = ("Параметры панели", "Taskbar properties", "Panel parametrlari"),
        ["Current"] = ("Текущий пресет", "Current preset", "Joriy uslub"),
        ["Geometry"] = ("Геометрия", "Geometry", "Geometriya"),
        ["PanelHeight"] = ("Высота", "Height", "Balandlik"),
        ["Material"] = ("Материал", "Material", "Material"),
        ["Matte"] = ("Матовый", "Matte", "Xira"),
        ["Gradient"] = ("Градиент", "Gradient", "Gradiyent"),
        ["Solid"] = ("Плотный", "Solid", "Bir xil rang"),
        ["Backdrop"] = ("Фон предпросмотра", "Preview background", "Ko‘rish foni"),
        ["DuskBackdrop"] = ("Сумерки", "Dusk", "Oqshom"),
        ["DaylightBackdrop"] = ("Дневной", "Daylight", "Kunduz"),
        ["SlateBackdrop"] = ("Шалфей", "Sage", "Marmarak"),
        ["Width"] = ("Ширина", "Width", "Kenglik"),
        ["Radius"] = ("Скругление", "Corner radius", "Burchak radiusi"),
        ["Gap"] = ("Зазор между зонами", "Zone spacing", "Qismlar oralig‘i"),
        ["Zones"] = ("Зоны панели", "Taskbar zones", "Panel qismlari"),
        ["Left"] = ("Слева", "Left", "Chap"),
        ["Center"] = ("Центр", "Center", "Markaz"),
        ["Right"] = ("Справа", "Right", "O‘ng"),
        ["Opacity"] = ("Непрозрачность", "Opacity", "Shaffofmaslik"),
        ["Tint"] = ("Оттенок", "Tint", "Rang"),
        ["Reset"] = ("Вернуть пресет", "Reset to preset", "Uslubni tiklash"),
        ["GalleryCount"] = ("В подборке · {0}", "Presets shown · {0}", "Ko‘rsatilgan uslublar · {0}"),
        ["Search"] = ("Поиск пресета", "Find a preset", "Uslubni qidirish"),
        ["Family"] = ("Категория", "Category", "Toifa"),
        ["All"] = ("Все категории", "All categories", "Barcha toifalar"),
        ["Favorites"] = ("Избранное", "Favorites", "Saralanganlar"),
        ["FavoritePreset"] = ("В избранное", "Toggle preset favorite", "Saralanganlarga qo‘shish"),
        ["Empty"] = ("Подходящих пресетов нет", "No matching presets", "Mos uslublar yo‘q"),
        ["OpenPreset"] = ("Открыть в редакторе", "Open in editor", "Muharrirda ochish"),
        ["Theme"] = ("Оформление", "Appearance", "Ko‘rinish"),
        ["Language"] = ("Язык интерфейса", "Interface language", "Interfeys tili"),
        ["Dark"] = ("Тёмное", "Dark", "Qorong‘i"),
        ["Light"] = ("Светлое", "Light", "Yorug‘"),
        ["Contrast"] = ("Высокий контраст", "High contrast", "Yuqori kontrast"),
        ["Mode"] = ("Режим предпросмотра", "Preview mode", "Ko‘rish rejimi"),
        ["Glass"] = ("Стекло", "Glass", "Shisha"),
        ["Minimal"] = ("Минимализм", "Minimal", "Minimalizm"),
        ["Dock"] = ("Док", "Dock", "Dok"),
        ["Aurora"] = ("Аврора", "Aurora", "Aurora"),
        ["Professional"] = ("Рабочие", "Professional", "Ish uslublari"),
        ["Gaming"] = ("Игровые", "Gaming", "O‘yin uslublari"),
        ["Metallic"] = ("Металл", "Metallic", "Metall"),
        ["Segmented"] = ("Сегменты", "Segmented", "Segmentlar"),
        ["Adaptive"] = ("Адаптивные", "Adaptive", "Moslashuvchan"),
        ["Accessibility"] = ("Доступность", "Accessibility", "Qulaylik")
    };

    public string this[string key] => Labels.TryGetValue(key, out var label)
        ? language switch
        {
            StudioLanguage.Russian => label.Russian,
            StudioLanguage.Uzbek => label.Uzbek,
            _ => label.English
        }
        : key;
}
