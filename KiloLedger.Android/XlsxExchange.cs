using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

using KiloLedger.Localization;

namespace KiloLedger.Android;

internal static class XlsxExchange
{
    public static void Import(string destinationDirectory, string xlsxPath)
    {
        using (FileStream stream = File.OpenRead(xlsxPath))
        using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            Dictionary<string, string> sheetMap = ReadSheetMap(zip);
            List<string> names = new List<string>(sheetMap.Keys);
            if (DengiFormat.LooksLikeDengiSheetNames(names))
            {
                ImportDengi(destinationDirectory, zip, sheetMap, names);
                return;
            }

            List<string[]> cars = ReadNamedSheet(zip, sheetMap, new string[] { "Автомобили", "cars", "Sheet1" }, 1);
            List<string[]> fuel = ReadNamedSheet(zip, sheetMap, new string[] { "Заправки", "fuel", "Sheet2" }, 9);
            List<string[]> repairs = ReadNamedSheet(zip, sheetMap, new string[] { "Ремонт", "repairs", "Sheet3" }, 9);
            List<string[]> utilities = ReadNamedSheet(zip, sheetMap, new string[] { "Коммуналка", "utilities", "Sheet4" }, 8);
            List<string[]> categories = ReadNamedSheetOptional(zip, sheetMap,
                new string[] { "Категории", "repair-categories", "Sheet5" }, 1);
            List<string[]> expenses = ReadNamedSheetOptional(zip, sheetMap,
                new string[] { "Прочие", "expenses", "Sheet6" }, 6);
            List<string[]> expenseCategories = ReadNamedSheetOptional(zip, sheetMap,
                new string[] { "Кат. прочих", "expense-categories", "Sheet7" }, 1);

            if (cars.Count == 0)
                throw new InvalidDataException(L10n.Get("error.excel_no_cars_sheet"));
            if (DengiFormat.LooksLikeMonthList(cars))
                throw new InvalidDataException(L10n.Get("error.dengi_sheets_expected"));

            SaveAll(destinationDirectory, cars, fuel, repairs, utilities, categories, expenses, expenseCategories);
        }
    }

    private static void ImportDengi(string destinationDirectory, ZipArchive zip, Dictionary<string, string> sheetMap, List<string> names)
    {
        List<string[]> cars = DengiFormat.BuildCars(names);
        string defaultCar = cars.Count > 0 ? cars[0][0] : L10n.Get("label.default_car_name");

        string fuelName = FindSheet(names, "Заправки");
        string repairName = FindSheet(names, "Ремонт");
        string utilitiesName = FindSheet(names, "Коммунальные", "Коммуналка");
        string categoriesName = FindSheet(names, "Справочник", "Категории");

        List<string[]> fuelRaw = fuelName == null ? new List<string[]>() :
            ReadNamedSheetOptional(zip, sheetMap, new string[] { fuelName }, 8);
        List<string[]> repairRaw = repairName == null ? new List<string[]>() :
            ReadNamedSheetOptional(zip, sheetMap, new string[] { repairName }, 10);
        List<string[]> utilitiesRaw = utilitiesName == null ? new List<string[]>() :
            ReadNamedSheetOptional(zip, sheetMap, new string[] { utilitiesName }, 10);
        List<string[]> categoriesRaw = categoriesName == null ? new List<string[]>() :
            ReadNamedSheetOptional(zip, sheetMap, new string[] { categoriesName }, 3);

        List<string[]> fuel = DengiFormat.MapFuel(PrependIfNeeded(fuelRaw, false), DengiFormat.CarFromSheetName(fuelName, defaultCar));
        List<string[]> repairs = DengiFormat.MapRepairs(PrependIfNeeded(repairRaw, false), DengiFormat.CarFromSheetName(repairName, defaultCar));
        List<string[]> utilities = DengiFormat.MapUtilities(PrependIfNeeded(utilitiesRaw, false));
        List<string[]> categories = DengiFormat.MapCategories(PrependIfNeeded(categoriesRaw, false));

        SaveAll(destinationDirectory, cars, fuel, repairs, utilities, categories, new List<string[]>(), new List<string[]>());
    }

    private static void SaveAll(string dir, List<string[]> cars, List<string[]> fuel, List<string[]> repairs, List<string[]> utilities, List<string[]> categories, List<string[]> expenses, List<string[]> expenseCategories)
    {
        Directory.CreateDirectory(dir);
        RecordIds.EnsureIds(cars, "cars.dat");
        RecordIds.EnsureIds(fuel, "fuel.dat");
        RecordIds.EnsureIds(repairs, "repairs.dat");
        RecordIds.EnsureIds(utilities, "utilities.dat");
        RecordIds.EnsureIds(categories, ExpenseDataCodec.RepairCategoriesFile);
        RecordIds.EnsureIds(expenses, ExpenseDataCodec.ExpensesFile);
        RecordIds.EnsureIds(expenseCategories, ExpenseDataCodec.ExpenseCategoriesFile);

        ExpenseDataCodec.SaveRows(Path.Combine(dir, "cars.dat"), cars);
        ExpenseDataCodec.SaveRows(Path.Combine(dir, "fuel.dat"), fuel);
        ExpenseDataCodec.SaveRows(Path.Combine(dir, "repairs.dat"), repairs);
        ExpenseDataCodec.SaveRows(Path.Combine(dir, "utilities.dat"), utilities);
        ExpenseDataCodec.SaveRows(Path.Combine(dir, ExpenseDataCodec.RepairCategoriesFile), categories);
        ExpenseDataCodec.SaveRows(Path.Combine(dir, ExpenseDataCodec.ExpensesFile), expenses);
        ExpenseDataCodec.SaveRows(Path.Combine(dir, ExpenseDataCodec.ExpenseCategoriesFile), expenseCategories);

        ToSettings.EnsureFile(dir);
        CarsMeta.EnsureFile(dir);
        RecordTemplates.EnsureFile(dir);
        DateReminders.EnsureFile(dir);
        CarNotes.EnsureFile(dir);
        RecordIds.EnsureDeletedFile(dir);
    }

    private static string FindSheet(List<string> names, params string[] candidates)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            for (int j = 0; j < names.Count; j++)
            {
                if (String.Equals(names[j], candidates[i], StringComparison.OrdinalIgnoreCase))
                    return names[j];
                if (candidates[i].StartsWith("Заправки", StringComparison.OrdinalIgnoreCase) &&
                    names[j].StartsWith("Заправки", StringComparison.OrdinalIgnoreCase))
                    return names[j];
                if (candidates[i].StartsWith("Ремонт", StringComparison.OrdinalIgnoreCase) &&
                    names[j].StartsWith("Ремонт", StringComparison.OrdinalIgnoreCase) &&
                    !names[j].StartsWith("Ремонтн", StringComparison.OrdinalIgnoreCase))
                    return names[j];
            }
        }
        return null;
    }

    private static List<string[]> PrependIfNeeded(List<string[]> rows, bool unused)
    {
        return rows ?? new List<string[]>();
    }

    private static Dictionary<string, string> ReadSheetMap(ZipArchive zip)
    {
        Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        ZipArchiveEntry workbook = zip.GetEntry("xl/workbook.xml");
        ZipArchiveEntry rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
        if (workbook == null || rels == null)
            throw new InvalidDataException(L10n.Get("error.invalid_xlsx_no_workbook"));

        Dictionary<string, string> relTargets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using (Stream stream = rels.Open())
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(stream);
            XmlNodeList nodes = doc.GetElementsByTagName("Relationship");
            for (int i = 0; i < nodes.Count; i++)
            {
                XmlAttribute id = nodes[i].Attributes["Id"];
                XmlAttribute target = nodes[i].Attributes["Target"];
                if (id != null && target != null)
                    relTargets[id.Value] = target.Value.Replace('\\', '/');
            }
        }

        using (Stream stream = workbook.Open())
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(stream);
            XmlNodeList sheets = doc.GetElementsByTagName("sheet");
            for (int i = 0; i < sheets.Count; i++)
            {
                XmlAttribute name = sheets[i].Attributes["name"];
                XmlAttribute rid = sheets[i].Attributes["r:id"];
                if (rid == null)
                    rid = sheets[i].Attributes["id"];
                if (name == null || rid == null || !relTargets.ContainsKey(rid.Value))
                    continue;
                string target = relTargets[rid.Value];
                if (!target.StartsWith("xl/", StringComparison.OrdinalIgnoreCase) &&
                    !target.StartsWith("/xl/", StringComparison.OrdinalIgnoreCase))
                    target = "xl/" + target.TrimStart('/');
                target = target.TrimStart('/');
                map[name.Value] = target;
            }
        }
        return map;
    }

    private static List<string[]> ReadNamedSheet(ZipArchive zip, Dictionary<string, string> map, string[] names, int columns)
    {
        return ReadNamedSheetOptional(zip, map, names, columns);
    }

    private static List<string[]> ReadNamedSheetOptional(ZipArchive zip, Dictionary<string, string> map, string[] names, int columns)
    {
        for (int i = 0; i < names.Length; i++)
        {
            string entryName;
            if (!map.TryGetValue(names[i], out entryName))
                continue;
            ZipArchiveEntry entry = zip.GetEntry(entryName) ?? zip.GetEntry(entryName.Replace("xl/", ""));
            if (entry == null)
            {
                foreach (ZipArchiveEntry candidate in zip.Entries)
                {
                    if (String.Equals(candidate.FullName.Replace('\\', '/'), entryName, StringComparison.OrdinalIgnoreCase))
                    {
                        entry = candidate;
                        break;
                    }
                }
            }
            if (entry == null)
                continue;
            return ReadSheetRows(entry, columns);
        }
        return new List<string[]>();
    }

    private static List<string[]> ReadSheetRows(ZipArchiveEntry entry, int columns)
    {
        List<string[]> shared = null;
        ZipArchive archive = entry.Archive;
        ZipArchiveEntry sharedEntry = archive.GetEntry("xl/sharedStrings.xml");
        if (sharedEntry != null)
            shared = ReadSharedStrings(sharedEntry);

        Dictionary<string, string> cells = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int maxRow = 0;
        int maxCol = 0;
        using (Stream stream = entry.Open())
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(stream);
            XmlNodeList cellNodes = doc.GetElementsByTagName("c");
            for (int i = 0; i < cellNodes.Count; i++)
            {
                XmlElement cell = (XmlElement)cellNodes[i];
                string reference = cell.GetAttribute("r");
                if (String.IsNullOrEmpty(reference))
                    continue;
                int row;
                int col;
                ParseCellRef(reference, out col, out row);
                if (row > maxRow) maxRow = row;
                if (col > maxCol) maxCol = col;
                string type = cell.GetAttribute("t");
                string value = ExtractCellValue(cell, type, shared);
                cells[reference] = value;
            }
        }

        List<string[]> rows = new List<string[]>();
        if (maxRow < 2)
            return rows;

        for (int r = 2; r <= maxRow; r++)
        {
            string[] row = new string[columns];
            bool empty = true;
            for (int c = 1; c <= columns; c++)
            {
                string key = ColumnName(c) + r.ToString(CultureInfo.InvariantCulture);
                string value;
                if (!cells.TryGetValue(key, out value))
                    value = "";
                row[c - 1] = value;
                if (!String.IsNullOrEmpty(value.Trim()))
                    empty = false;
            }
            if (!empty)
                rows.Add(row);
        }
        return rows;
    }

    private static List<string[]> ReadSharedStrings(ZipArchiveEntry entry)
    {
        List<string[]> list = new List<string[]>();
        using (Stream stream = entry.Open())
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(stream);
            XmlNodeList items = doc.GetElementsByTagName("si");
            for (int i = 0; i < items.Count; i++)
            {
                StringBuilder text = new StringBuilder();
                XmlNodeList texts = ((XmlElement)items[i]).GetElementsByTagName("t");
                for (int t = 0; t < texts.Count; t++)
                    text.Append(texts[t].InnerText);
                list.Add(new string[] { text.ToString() });
            }
        }
        return list;
    }

    private static string ExtractCellValue(XmlElement cell, string type, List<string[]> shared)
    {
        if (String.Equals(type, "inlineStr", StringComparison.OrdinalIgnoreCase))
        {
            XmlNodeList texts = cell.GetElementsByTagName("t");
            if (texts.Count > 0)
                return texts[0].InnerText ?? "";
            return "";
        }

        XmlNodeList values = cell.GetElementsByTagName("v");
        string raw = values.Count > 0 ? (values[0].InnerText ?? "") : "";
        if (String.Equals(type, "s", StringComparison.OrdinalIgnoreCase))
        {
            int index;
            if (Int32.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out index) &&
                shared != null && index >= 0 && index < shared.Count)
                return shared[index][0];
        }
        return raw;
    }

    private static void ParseCellRef(string reference, out int col, out int row)
    {
        int i = 0;
        col = 0;
        while (i < reference.Length && Char.IsLetter(reference[i]))
        {
            col = col * 26 + (Char.ToUpperInvariant(reference[i]) - 'A' + 1);
            i++;
        }
        row = 0;
        Int32.TryParse(reference.Substring(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out row);
    }

    private static string ColumnName(int index)
    {
        string name = "";
        while (index > 0)
        {
            int rem = (index - 1) % 26;
            name = (char)('A' + rem) + name;
            index = (index - 1) / 26;
        }
        return name;
    }
}
