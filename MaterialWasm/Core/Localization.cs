using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// A small set of locales for an ahead-of-time page. Each locale gives the
/// direction of its script and the separators of its numbers and short dates,
/// with no culture data from the runtime. The list stays small so the module
/// stays small too.
/// </summary>
public static class MaterialLocale
{
    /// <summary>The locale in use. It starts as en-US.</summary>
    public static string Current { get; private set; } = "en-US";

    /// <summary>The names this helper knows, in a short and stable order.</summary>
    public static readonly string[] Names =
    {
        "en-US", "en-GB", "de-DE", "fr-FR", "es-ES", "ja-JP", "ar-EG",
    };

    public static event Action? Changed;

    /// <summary>
    /// The text of a built-in control phrase in the locale in use. A key this
    /// helper does not know returns the key, so a page can use it for its own
    /// text or catch a missing key.
    /// </summary>
    public static string Text(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;

        var at = LocaleIndex(Current);
        return Lookup(key, at) ?? Lookup(key, 0) ?? key;
    }

    /// <summary>
    /// The text of a built-in control phrase in the locale in use, with each
    /// <c>{0}</c>, <c>{1}</c> and later place marked with an argument.
    /// </summary>
    public static string Text(string key, params string[] args)
    {
        var text = Text(key);
        if (args is null || args.Length == 0) return text;

        for (var i = 0; i < args.Length; i++)
        {
            text = text.Replace("{" + Numbers.Digits(i) + "}", args[i] ?? string.Empty);
        }

        return text;
    }

    /// <summary>
    /// The ASCII digits of a text in the digits of the locale in use. Letters,
    /// punctuation and spaces stay as they are.
    /// </summary>
    public static string Digits(string? text) => DigitsFor(text ?? string.Empty, Find(Current));

    /// <summary>
    /// Uses one of the known locales. A language with no region picks its
    /// first listed region: en picks en-US, de picks de-DE, ar picks ar-EG.
    /// A name outside the list leaves the locale as it was and returns false.
    /// </summary>
    public static bool Use(string? locale)
    {
        if (!TryFind(locale, out var name, out var info)) return false;

        Current = name;
        Dom.SetThemeOption("lang", name);
        MaterialTheme.SetDirection(info.Direction);
        Raise();
        return true;
    }

    /// <summary>The direction of the locale in use.</summary>
    public static TextDirection Direction => Find(Current).Direction;

    /// <summary>
    /// Formats a number with the separators of the locale in use. The number
    /// of decimals is fixed, from 0 to 6.
    /// </summary>
    public static string Number(double value, int decimals = 2)
    {
        var info = Find(Current);
        if (double.IsNaN(value) || double.IsInfinity(value)) value = 0;
        if (decimals < 0) decimals = 0;
        if (decimals > 6) decimals = 6;

        var negative = value < 0;
        if (negative) value = -value;

        long scale = 1;
        for (var i = 0; i < decimals; i++) scale *= 10;

        var scaled = (long)Math.Round(value * scale);
        var whole = scaled / scale;
        var fraction = scaled % scale;

        var integer = Group(Numbers.Digits(whole), info.Group);
        var text = integer;
        if (decimals > 0)
        {
            var part = Numbers.Digits(fraction);
            while (part.Length < decimals) part = "0" + part;
            text = integer + info.Decimal + part;
        }

        text = DigitsFor(text, info);
        return negative ? "-" + text : text;
    }

    /// <summary>
    /// Formats a short date in the order of the locale in use, such as
    /// 12/20/2026 for en-US and 20.12.2026 for de-DE.
    /// </summary>
    public static string Date(DateTime date)
    {
        var info = Find(Current);
        var day = Two(date.Day);
        var month = Two(date.Month);
        var year = Numbers.Digits(date.Year);

        string text;
        if (info.DateOrder == 0) text = month + info.DateSeparator + day + info.DateSeparator + year;
        else if (info.DateOrder == 1) text = day + info.DateSeparator + month + info.DateSeparator + year;
        else text = year + info.DateSeparator + month + info.DateSeparator + day;

        return DigitsFor(text, info);
    }

    private static string Two(int value) => value < 10 ? "0" + Numbers.Digits(value) : Numbers.Digits(value);

    [ThreadStatic]
    private static List<Action>? _listeners;

    /// <summary>Listens for a locale change on the UI thread, and stops when the node leaves the page.</summary>
    internal static IDisposable Listen(Action handler)
    {
        (_listeners ??= new List<Action>()).Add(handler);
        return new LocaleSubscription(handler);
    }

    private static void Raise()
    {
        Changed?.Invoke();

        if (_listeners is null || _listeners.Count == 0) return;
        foreach (var handler in _listeners.ToArray()) handler();
    }

    private sealed class LocaleSubscription : IDisposable
    {
        private Action? _handler;

        public LocaleSubscription(Action handler) => _handler = handler;

        public void Dispose()
        {
            if (_handler is null) return;
            _listeners?.Remove(_handler);

            _handler = null;
        }
    }

    private static int LocaleIndex(string name) => name switch
    {
        "en-GB" => 1,
        "de-DE" => 2,
        "fr-FR" => 3,
        "es-ES" => 4,
        "ja-JP" => 5,
        "ar-EG" => 6,
        _ => 0,
    };

    private static string Pick(int at, string enUs, string enGb, string de, string fr, string es, string ja, string ar) => at switch
    {
        1 => enGb,
        2 => de,
        3 => fr,
        4 => es,
        5 => ja,
        6 => ar,
        _ => enUs,
    };

    /// <summary>The built-in control phrases of one locale, by key.</summary>
    private static string? Lookup(string key, int at) => key switch
    {
        "datagrid.rows" => Pick(at, "Rows", "Rows", "Zeilen", "Lignes", "Filas", "行", "الصفوف"),
        "datagrid.rowsPerPage" => Pick(at, "Rows per page", "Rows per page", "Zeilen pro Seite", "Lignes par page", "Filas por página", "ページあたりの行数", "الصفوف في الصفحة"),
        "datagrid.all" => Pick(at, "All", "All", "Alle", "Tout", "Todo", "すべて", "الكل"),
        "datagrid.previous" => Pick(at, "Previous", "Previous", "Zurück", "Précédent", "Anterior", "前へ", "السابق"),
        "datagrid.next" => Pick(at, "Next", "Next", "Weiter", "Suivant", "Siguiente", "次へ", "التالي"),
        "datagrid.noRows" => Pick(at, "No rows", "No rows", "Keine Zeilen", "Aucune ligne", "Sin filas", "行なし", "لا توجد صفوف"),
        "datagrid.rowsRange" => Pick(at, "{0}–{1} of {2} rows", "{0}–{1} of {2} rows", "{0}–{1} von {2} Zeilen", "{0}–{1} sur {2} lignes", "{0}–{1} de {2} filas", "{2} 行中 {0}–{1} 行", "{0}–{1} من {2} صفوف"),
        "datagrid.filter" => Pick(at, "Filter the rows", "Filter the rows", "Zeilen filtern", "Filtrer les lignes", "Filtrar las filas", "行を絞り込む", "تصفية الصفوف"),
        "datagrid.export" => Pick(at, "Export CSV", "Export CSV", "CSV exportieren", "Exporter CSV", "Exportar CSV", "CSV をエクスポート", "تصدير CSV"),
        "datagrid.rowDetails" => Pick(at, "Row details", "Row details", "Zeilendetails", "Détails de la ligne", "Detalles de la fila", "行の詳細", "تفاصيل الصف"),
        "datagrid.showRowDetails" => Pick(at, "Show row details", "Show row details", "Zeilendetails anzeigen", "Afficher les détails de la ligne", "Mostrar detalles de la fila", "行の詳細を表示", "إظهار تفاصيل الصف"),
        "datagrid.hideRowDetails" => Pick(at, "Hide row details", "Hide row details", "Zeilendetails ausblenden", "Masquer les détails de la ligne", "Ocultar detalles de la fila", "行の詳細を隠す", "إخفاء تفاصيل الصف"),
        "datagrid.editCell" => Pick(at, "Edit the cell", "Edit the cell", "Zelle bearbeiten", "Modifier la cellule", "Editar la celda", "セルを編集", "تعديل الخلية"),
        "datagrid.emptyGroup" => Pick(at, "(empty)", "(empty)", "(leer)", "(vide)", "(vacío)", "(空)", "(فارغ)"),
        "datagrid.collapseGroup" => Pick(at, "Collapse group {0}", "Collapse group {0}", "Gruppe {0} einklappen", "Réduire le groupe {0}", "Contraer el grupo {0}", "グループ {0} を折りたたむ", "طي المجموعة {0}"),
        "datagrid.expandGroup" => Pick(at, "Expand group {0}", "Expand group {0}", "Gruppe {0} ausklappen", "Développer le groupe {0}", "Expandir el grupo {0}", "グループ {0} を展開", "توسيع المجموعة {0}"),
        "datagrid.summary.count" => Pick(at, "Count", "Count", "Anzahl", "Nombre", "Recuento", "件数", "العدد"),
        "datagrid.summary.sum" => Pick(at, "Sum", "Sum", "Summe", "Somme", "Suma", "合計", "المجموع"),
        "datagrid.summary.average" => Pick(at, "Avg", "Avg", "Durchschn.", "Moy.", "Prom.", "平均", "المتوسط"),
        "datagrid.summary.min" => Pick(at, "Min", "Min", "Min", "Min", "Mín.", "最小", "الأدنى"),
        "datagrid.summary.max" => Pick(at, "Max", "Max", "Max", "Max", "Máx.", "最大", "الأعلى"),
        "datagrid.summary" => Pick(at, "{0}: {1}", "{0}: {1}", "{0}: {1}", "{0} : {1}", "{0}: {1}", "{0}: {1}", "{0}: {1}"),

        "select.noMatches" => Pick(at, "No matches", "No matches", "Keine Treffer", "Aucun résultat", "Sin coincidencias", "一致なし", "لا توجد نتائج"),
        "select.remove" => Pick(at, "Remove {0}", "Remove {0}", "{0} entfernen", "Supprimer {0}", "Quitar {0}", "{0} を削除", "إزالة {0}"),
        "select.selected" => Pick(at, "{0} selected", "{0} selected", "{0} ausgewählt", "{0} sélectionné(s)", "{0} seleccionados", "{0} 件選択", "تم تحديد {0}"),
        "select.selectedValues" => Pick(at, "Selected values", "Selected values", "Ausgewählte Werte", "Valeurs sélectionnées", "Valores seleccionados", "選択した値", "القيم المحددة"),

        "datePicker.aria" => Pick(at, "Date picker", "Date picker", "Datumsauswahl", "Sélecteur de date", "Selector de fecha", "日付ピッカー", "منتقي التاريخ"),
        "datePicker.select" => Pick(at, "Select date", "Select date", "Datum auswählen", "Choisir une date", "Seleccionar fecha", "日付を選択", "اختر التاريخ"),
        "datePicker.empty" => Pick(at, "No date selected", "No date selected", "Kein Datum ausgewählt", "Aucune date sélectionnée", "Sin fecha seleccionada", "日付が選択されていません", "لم يتم اختيار تاريخ"),
        "datePicker.previousMonth" => Pick(at, "Previous month", "Previous month", "Vorheriger Monat", "Mois précédent", "Mes anterior", "前の月", "الشهر السابق"),
        "datePicker.nextMonth" => Pick(at, "Next month", "Next month", "Nächster Monat", "Mois suivant", "Mes siguiente", "次の月", "الشهر التالي"),
        "datePicker.today" => Pick(at, "Today", "Today", "Heute", "Aujourd'hui", "Hoy", "今日", "اليوم"),
        "datePicker.dateFormat" => Pick(at, "{0}, {1} {2}", "{0}, {2} {1}", "{0}, {2}. {1}", "{0} {2} {1}", "{0}, {2} {1}", "{0} {1}{2}日", "{0}، {2} {1}"),
        "datePicker.dayLabel" => Pick(at, "{0} {1} {2}", "{0} {1} {2}", "{0}. {1} {2}", "{0} {1} {2}", "{0} de {1} de {2}", "{2}年{1}{0}日", "{0} {1} {2}"),
        "calendar.monthTitle" => Pick(at, "{0} {1}", "{0} {1}", "{0} {1}", "{0} {1}", "{0} de {1}", "{1}年{0}", "{0} {1}"),

        "calendar.month.1" => Pick(at, "January", "January", "Januar", "janvier", "enero", "1月", "يناير"),
        "calendar.month.2" => Pick(at, "February", "February", "Februar", "février", "febrero", "2月", "فبراير"),
        "calendar.month.3" => Pick(at, "March", "March", "März", "mars", "marzo", "3月", "مارس"),
        "calendar.month.4" => Pick(at, "April", "April", "April", "avril", "abril", "4月", "أبريل"),
        "calendar.month.5" => Pick(at, "May", "May", "Mai", "mai", "mayo", "5月", "مايو"),
        "calendar.month.6" => Pick(at, "June", "June", "Juni", "juin", "junio", "6月", "يونيو"),
        "calendar.month.7" => Pick(at, "July", "July", "Juli", "juillet", "julio", "7月", "يوليو"),
        "calendar.month.8" => Pick(at, "August", "August", "August", "août", "agosto", "8月", "أغسطس"),
        "calendar.month.9" => Pick(at, "September", "September", "September", "septembre", "septiembre", "9月", "سبتمبر"),
        "calendar.month.10" => Pick(at, "October", "October", "Oktober", "octobre", "octubre", "10月", "أكتوبر"),
        "calendar.month.11" => Pick(at, "November", "November", "November", "novembre", "noviembre", "11月", "نوفمبر"),
        "calendar.month.12" => Pick(at, "December", "December", "Dezember", "décembre", "diciembre", "12月", "ديسمبر"),

        "calendar.monthShort.1" => Pick(at, "Jan", "Jan", "Jan.", "janv.", "ene", "1月", "يناير"),
        "calendar.monthShort.2" => Pick(at, "Feb", "Feb", "Feb.", "févr.", "feb", "2月", "فبراير"),
        "calendar.monthShort.3" => Pick(at, "Mar", "Mar", "Mär.", "mars", "mar", "3月", "مارس"),
        "calendar.monthShort.4" => Pick(at, "Apr", "Apr", "Apr.", "avr.", "abr", "4月", "أبريل"),
        "calendar.monthShort.5" => Pick(at, "May", "May", "Mai", "mai", "may", "5月", "مايو"),
        "calendar.monthShort.6" => Pick(at, "Jun", "Jun", "Jun.", "juin", "jun", "6月", "يونيو"),
        "calendar.monthShort.7" => Pick(at, "Jul", "Jul", "Jul.", "juil.", "jul", "7月", "يوليو"),
        "calendar.monthShort.8" => Pick(at, "Aug", "Aug", "Aug.", "août", "ago", "8月", "أغسطس"),
        "calendar.monthShort.9" => Pick(at, "Sep", "Sep", "Sep.", "sept.", "sept", "9月", "سبتمبر"),
        "calendar.monthShort.10" => Pick(at, "Oct", "Oct", "Okt.", "oct.", "oct", "10月", "أكتوبر"),
        "calendar.monthShort.11" => Pick(at, "Nov", "Nov", "Nov.", "nov.", "nov", "11月", "نوفمبر"),
        "calendar.monthShort.12" => Pick(at, "Dec", "Dec", "Dez.", "déc.", "dic", "12月", "ديسمبر"),

        "calendar.weekday.1" => Pick(at, "M", "M", "M", "L", "L", "月", "ن"),
        "calendar.weekday.2" => Pick(at, "T", "T", "D", "M", "M", "火", "ث"),
        "calendar.weekday.3" => Pick(at, "W", "W", "M", "M", "X", "水", "ر"),
        "calendar.weekday.4" => Pick(at, "T", "T", "D", "J", "J", "木", "خ"),
        "calendar.weekday.5" => Pick(at, "F", "F", "F", "V", "V", "金", "ج"),
        "calendar.weekday.6" => Pick(at, "S", "S", "S", "S", "S", "土", "س"),
        "calendar.weekday.7" => Pick(at, "S", "S", "S", "D", "D", "日", "ح"),

        "calendar.weekdayShort.1" => Pick(at, "Mon", "Mon", "Mo", "lun.", "lun", "月", "الاثنين"),
        "calendar.weekdayShort.2" => Pick(at, "Tue", "Tue", "Di", "mar.", "mar", "火", "الثلاثاء"),
        "calendar.weekdayShort.3" => Pick(at, "Wed", "Wed", "Mi", "mer.", "mié", "水", "الأربعاء"),
        "calendar.weekdayShort.4" => Pick(at, "Thu", "Thu", "Do", "jeu.", "jue", "木", "الخميس"),
        "calendar.weekdayShort.5" => Pick(at, "Fri", "Fri", "Fr", "ven.", "vie", "金", "الجمعة"),
        "calendar.weekdayShort.6" => Pick(at, "Sat", "Sat", "Sa", "sam.", "sáb", "土", "السبت"),
        "calendar.weekdayShort.7" => Pick(at, "Sun", "Sun", "So", "dim.", "dom", "日", "الأحد"),

        "calendar.weekdayLong.1" => Pick(at, "Monday", "Monday", "Montag", "lundi", "lunes", "月曜日", "الاثنين"),
        "calendar.weekdayLong.2" => Pick(at, "Tuesday", "Tuesday", "Dienstag", "mardi", "martes", "火曜日", "الثلاثاء"),
        "calendar.weekdayLong.3" => Pick(at, "Wednesday", "Wednesday", "Mittwoch", "mercredi", "miércoles", "水曜日", "الأربعاء"),
        "calendar.weekdayLong.4" => Pick(at, "Thursday", "Thursday", "Donnerstag", "jeudi", "jueves", "木曜日", "الخميس"),
        "calendar.weekdayLong.5" => Pick(at, "Friday", "Friday", "Freitag", "vendredi", "viernes", "金曜日", "الجمعة"),
        "calendar.weekdayLong.6" => Pick(at, "Saturday", "Saturday", "Samstag", "samedi", "sábado", "土曜日", "السبت"),
        "calendar.weekdayLong.7" => Pick(at, "Sunday", "Sunday", "Sonntag", "dimanche", "domingo", "日曜日", "الأحد"),

        "timePicker.aria" => Pick(at, "Time picker", "Time picker", "Uhrzeitauswahl", "Sélecteur d'heure", "Selector de hora", "時刻ピッカー", "منتقي الوقت"),
        "timePicker.select" => Pick(at, "Select time", "Select time", "Uhrzeit auswählen", "Choisir une heure", "Seleccionar hora", "時刻を選択", "اختر الوقت"),
        "timePicker.setHour" => Pick(at, "Set the hour", "Set the hour", "Stunde einstellen", "Régler l'heure", "Ajustar la hora", "時を設定", "ضبط الساعة"),
        "timePicker.setMinute" => Pick(at, "Set the minute", "Set the minute", "Minute einstellen", "Régler les minutes", "Ajustar los minutos", "分を設定", "ضبط الدقيقة"),
        "timePicker.am" => Pick(at, "AM", "AM", "vorm.", "AM", "a. m.", "午前", "ص"),
        "timePicker.pm" => Pick(at, "PM", "PM", "nachm.", "PM", "p. m.", "午後", "م"),

        "dateRange.from" => Pick(at, "From", "From", "Von", "De", "Desde", "開始", "من"),
        "dateRange.to" => Pick(at, "To", "To", "Bis", "À", "Hasta", "終了", "إلى"),
        "dateRange.aria" => Pick(at, "{0} to {1}", "{0} to {1}", "{0} bis {1}", "{0} à {1}", "{0} a {1}", "{0}～{1}", "{0} إلى {1}"),
        "scheduler.longDate" => Pick(at, "{0}, {1} {2} {3}", "{0}, {1} {2} {3}", "{0}, {1}. {2} {3}", "{0} {1} {2} {3}", "{0}, {1} de {2} de {3}", "{3}年{2}{1}日{0}", "{0}، {1} {2} {3}"),
        "scheduler.newEvent" => Pick(at, "New event", "New event", "Neuer Termin", "Nouvel événement", "Nuevo evento", "新しい予定", "حدث جديد"),
        "scheduler.editEvent" => Pick(at, "Edit event", "Edit event", "Termin bearbeiten", "Modifier l'événement", "Editar evento", "予定を編集", "تعديل الحدث"),
        "scheduler.noEvents" => Pick(at, "No events on this day.", "No events on this day.", "Keine Termine an diesem Tag.", "Aucun événement ce jour.", "No hay eventos en este día.", "この日の予定はありません。", "لا توجد أحداث في هذا اليوم."),
        "scheduler.title" => Pick(at, "Title", "Title", "Titel", "Titre", "Título", "タイトル", "العنوان"),
        "scheduler.eventTitle" => Pick(at, "Event title", "Event title", "Termintitel", "Titre de l'événement", "Título del evento", "予定のタイトル", "عنوان الحدث"),
        "scheduler.date" => Pick(at, "Date", "Date", "Datum", "Date", "Fecha", "日付", "التاريخ"),
        "scheduler.startTime" => Pick(at, "Start time", "Start time", "Startzeit", "Heure de début", "Hora de inicio", "開始時刻", "وقت البدء"),
        "scheduler.endTime" => Pick(at, "End time", "End time", "Endzeit", "Heure de fin", "Hora de fin", "終了時刻", "وقت الانتهاء"),
        "scheduler.details" => Pick(at, "Details", "Details", "Details", "Détails", "Detalles", "詳細", "التفاصيل"),
        "scheduler.notes" => Pick(at, "Notes", "Notes", "Notizen", "Notes", "Notas", "メモ", "ملاحظات"),
        "scheduler.delete" => Pick(at, "Delete", "Delete", "Löschen", "Supprimer", "Eliminar", "削除", "حذف"),
        "scheduler.cancel" => Pick(at, "Cancel", "Cancel", "Abbrechen", "Annuler", "Cancelar", "キャンセル", "إلغاء"),
        "scheduler.save" => Pick(at, "Save", "Save", "Speichern", "Enregistrer", "Guardar", "保存", "حفظ"),
        "scheduler.addEvent" => Pick(at, "Add event", "Add event", "Termin hinzufügen", "Ajouter l'événement", "Añadir evento", "予定を追加", "إضافة حدث"),
        "scheduler.errorTitle" => Pick(at, "Add a title.", "Add a title.", "Geben Sie einen Titel ein.", "Ajoutez un titre.", "Añade un título.", "タイトルを入力してください。", "أضف عنوانًا."),
        "scheduler.errorDate" => Pick(at, "Choose a valid date.", "Choose a valid date.", "Wählen Sie ein gültiges Datum.", "Choisissez une date valide.", "Elige una fecha válida.", "有効な日付を選択してください。", "اختر تاريخًا صالحًا."),
        "scheduler.errorTime" => Pick(at, "Choose a valid start and end time.", "Choose a valid start and end time.", "Wählen Sie eine gültige Start- und Endzeit.", "Choisissez une heure de début et de fin valides.", "Elige una hora de inicio y de fin válidas.", "有効な開始時刻と終了時刻を選択してください。", "اختر وقت بدء وانتهاء صالحين."),
        "scheduler.errorEndAfterStart" => Pick(at, "The end time must be after the start time.", "The end time must be after the start time.", "Die Endzeit muss nach der Startzeit liegen.", "L'heure de fin doit être après l'heure de début.", "La hora de fin debe ser posterior a la hora de inicio.", "終了時刻は開始時刻より後にしてください。", "يجب أن يكون وقت الانتهاء بعد وقت البدء."),

        _ => null,
    };

    private static string Group(string digits, string separator)
    {
        if (digits.Length <= 3) return digits;

        var first = digits.Length % 3;
        if (first == 0) first = 3;

        var text = digits.Substring(0, first);
        for (var i = first; i < digits.Length; i += 3)
        {
            text += separator + digits.Substring(i, 3);
        }
        return text;
    }

    private static string DigitsFor(string text, LocaleInfo info)
    {
        if (!info.ArabicDigits) return text;

        var digits = "٠١٢٣٤٥٦٧٨٩";
        var result = text.ToCharArray();
        for (var i = 0; i < result.Length; i++)
        {
            var c = result[i];
            if (c >= '0' && c <= '9') result[i] = digits[c - '0'];
        }
        return new string(result);
    }

    private static bool TryFind(string? locale, out string name, out LocaleInfo info)
    {
        name = string.Empty;
        info = default;

        if (string.IsNullOrWhiteSpace(locale))
        {
            name = "en-US";
            info = Find(name);
            return true;
        }

        var text = locale!.Trim().Replace('_', '-');
        for (var i = 0; i < Names.Length; i++)
        {
            if (string.Equals(Names[i], text, StringComparison.OrdinalIgnoreCase))
            {
                name = Names[i];
                info = Find(name);
                return true;
            }
        }

        // A language without a region picks the first listed locale of it.
        var dash = text.IndexOf('-');
        var language = dash > 0 ? text.Substring(0, dash) : text;
        for (var i = 0; i < Names.Length; i++)
        {
            var known = Names[i];
            var knownLanguage = known.Substring(0, known.IndexOf('-'));
            if (!string.Equals(knownLanguage, language, StringComparison.OrdinalIgnoreCase)) continue;

            name = known;
            info = Find(name);
            return true;
        }

        return false;
    }

    private static LocaleInfo Find(string name)
    {
        return name switch
        {
            "en-GB" => new LocaleInfo(",", ".", 1, "/", TextDirection.Ltr, false),
            "de-DE" => new LocaleInfo(".", ",", 1, ".", TextDirection.Ltr, false),
            "fr-FR" => new LocaleInfo("\u202f", ",", 1, "/", TextDirection.Ltr, false),
            "es-ES" => new LocaleInfo(".", ",", 1, "/", TextDirection.Ltr, false),
            "ja-JP" => new LocaleInfo(",", ".", 2, "/", TextDirection.Ltr, false),
            "ar-EG" => new LocaleInfo("٬", "٫", 1, "/", TextDirection.Rtl, true),
            _ => new LocaleInfo(",", ".", 0, "/", TextDirection.Ltr, false),
        };
    }

    /// <summary>The layout facts of one locale.</summary>
    private readonly struct LocaleInfo
    {
        public LocaleInfo(string group, string dec, int order, string dateSeparator,
                          TextDirection direction, bool arabicDigits)
        {
            Group = group;
            Decimal = dec;
            DateOrder = order;
            DateSeparator = dateSeparator;
            Direction = direction;
            ArabicDigits = arabicDigits;
        }

        public string Group { get; }
        public string Decimal { get; }
        public int DateOrder { get; }
        public string DateSeparator { get; }
        public TextDirection Direction { get; }
        public bool ArabicDigits { get; }
    }
}
