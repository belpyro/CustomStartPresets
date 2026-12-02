using System;
using KSP.Localization;

namespace CustomStartPresets
{
    internal static class Text
    {
        private static bool Russian => (Localizer.CurrentLanguage ?? "").StartsWith("ru", StringComparison.OrdinalIgnoreCase);
        public static string Pick(string english, string russian) => Russian ? russian : english;
        public static string MyPreset => Pick("My preset", "Мой пресет");
        public static string Choose => Pick("— Choose a saved preset —", "— Выбрать сохранённый пресет —");
        public static string SaveAs => Pick("Save as…", "Сохранить как…");
        public static string Overwrite => Pick("Overwrite", "Перезаписать");
        public static string Delete => Pick("Delete", "Удалить");
        public static string Cancel => Pick("Cancel", "Отмена");
        public static string Save => Pick("Save", "Сохранить");
        public static string SaveTitle => Pick("Save Custom preset", "Сохранить пресет Custom");
        public static string OverwriteTitle => Pick("Overwrite preset?", "Перезаписать пресет?");
        public static string DeleteTitle => Pick("Delete preset?", "Удалить пресет?");
        public static string NewName => Pick("My Custom", "Мой Custom");
        public static string AllTabs => Pick("All difficulty tabs, including mod tabs.", "Все вкладки сложности, включая вкладки модов.");
        public static string Empty => Pick("Choose a preset to restore it, or save the current settings.", "Выбери пресет для восстановления или сохрани текущие настройки.");
        public static string Dirty => Pick("Unsaved changes. Use Overwrite to update the preset.", "Есть изменения. Нажми «Перезаписать», чтобы обновить пресет.");
        public static string Loaded => Pick("Loaded", "Загружен");
        public static string Saved => Pick("Saved", "Сохранён");
        public static string Error => Pick("Preset error. See KSP.log.", "Ошибка пресета. Подробности в KSP.log.");
        public static string InvalidName => Pick("Enter a name of 1–64 characters without line breaks.", "Введи название: 1–64 символа, без переноса строк.");
        public static string NameExists => Pick("This name already exists. Confirm overwrite.", "Название уже занято. Подтверди перезапись.");
    }
}
