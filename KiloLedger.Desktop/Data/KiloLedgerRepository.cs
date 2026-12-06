using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

using KiloLedger.Localization;
namespace KiloLedger.Desktop.Data
{
    internal sealed class KiloLedgerRepository
    {
        private const string AppVersion = "1.39.4";
        public string DirectoryPath { get; private set; }
        public List<string[]> Cars { get; private set; }
        public List<string[]> Fuel { get; private set; }
        public List<string[]> Repairs { get; private set; }
        public List<string[]> Utilities { get; private set; }
        public List<string[]> Categories { get; private set; }
        public List<string[]> Expenses { get; private set; }
        public List<string[]> ExpenseCategories { get; private set; }
        public List<string[]> Settings { get; set; }
        public List<string[]> CarsMetaRows { get; set; }
        public List<string[]> TemplatesRows { get; set; }
        public List<string[]> RemindersRows { get; set; }
        public List<string[]> NotesRows { get; set; }
        public List<string[]> TripsRows { get; set; }
        public List<Tombstone> Deleted { get; set; }
        internal List<string> ImportWarnings = new List<string>();

        public KiloLedgerRepository()
        {
            Cars = new List<string[]>();
            Fuel = new List<string[]>();
            Repairs = new List<string[]>();
            Utilities = new List<string[]>();
            Categories = new List<string[]>();
            Expenses = new List<string[]>();
            ExpenseCategories = new List<string[]>();
            Settings = ToSettings.ToRows(new ToIntervals());
            CarsMetaRows = new List<string[]>();
            TemplatesRows = new List<string[]>();
            RemindersRows = new List<string[]>();
            NotesRows = new List<string[]>();
            TripsRows = new List<string[]>();
            Deleted = new List<Tombstone>();
            ImportWarnings = new List<string>();
        }

        public void CreateNew(string directory)
        {
            Directory.CreateDirectory(directory);
            Cars = new List<string[]> { new string[] { L10n.Get("label.default_car_name") } };
            Fuel = new List<string[]>();
            Repairs = new List<string[]>();
            Utilities = new List<string[]>();
            Categories = new List<string[]>();
            for (int i = 0; i < KiloLedgerCodec.DefaultRepairCategories.Length; i++)
                Categories.Add(new string[] { KiloLedgerCodec.DefaultRepairCategories[i] });
            Expenses = new List<string[]>();
            ExpenseCategories = new List<string[]>();
            for (int i = 0; i < KiloLedgerCodec.DefaultExpenseCategories.Length; i++)
                ExpenseCategories.Add(new string[] { KiloLedgerCodec.DefaultExpenseCategories[i] });
            Settings = ToSettings.ToRows(new ToIntervals());
            CarsMetaRows = new List<string[]>();
            TemplatesRows = new List<string[]>();
            RemindersRows = new List<string[]>();
            NotesRows = new List<string[]>();
            TripsRows = new List<string[]>();
            Deleted = new List<Tombstone>();
            ImportWarnings = new List<string>();
            DirectoryPath = directory;
            Save();
        }

        public void BindDirectory(string directory)
        {
            if (String.IsNullOrWhiteSpace(directory))
                throw new ArgumentException(L10n.Get("error.no_folder_selected"), "directory");
            DirectoryPath = directory;
        }

        public void LoadDirectory(string directory)
        {
            ImportWarnings = new List<string>();
            KiloLedgerCodec.ValidateDirectory(directory);
            Cars = KiloLedgerCodec.ReadRows(Path.Combine(directory, "cars.dat"));
            Fuel = KiloLedgerCodec.ReadRows(Path.Combine(directory, "fuel.dat"));
            Repairs = KiloLedgerCodec.ReadRows(Path.Combine(directory, "repairs.dat"));
            Utilities = KiloLedgerCodec.ReadRows(Path.Combine(directory, "utilities.dat"));
            Categories = ReadOptionalRows(directory, KiloLedgerCodec.RepairCategoriesFile);
            Expenses = ReadOptionalRows(directory, KiloLedgerCodec.ExpensesFile);
            ExpenseCategories = ReadOptionalRows(directory, KiloLedgerCodec.ExpenseCategoriesFile);
            string settingsPath = Path.Combine(directory, KiloLedgerCodec.SettingsFile);
            Settings = File.Exists(settingsPath)
                ? KiloLedgerCodec.ReadRows(settingsPath)
                : ToSettings.ToRows(new ToIntervals());
            CarsMetaRows = ReadOptionalRows(directory, KiloLedgerCodec.CarsMetaFile);
            TemplatesRows = ReadOptionalRows(directory, KiloLedgerCodec.TemplatesFile);
            RemindersRows = ReadOptionalRows(directory, KiloLedgerCodec.RemindersFile);
            NotesRows = ReadOptionalRows(directory, KiloLedgerCodec.NotesFile);
            TripsRows = ReadOptionalRows(directory, KiloLedgerCodec.TripsFile);
            Deleted = RecordIds.ReadTombstones(directory);
            EnsureCategoriesFromRepairs();
            EnsureExpenseCategoriesFromExpenses();
            DirectoryPath = directory;
        }

        private static List<string[]> ReadOptionalRows(string directory, string fileName)
        {
            string path = Path.Combine(directory, fileName);
            return File.Exists(path) ? KiloLedgerCodec.ReadRows(path) : new List<string[]>();
        }

        public void LoadZip(string zipPath, string extractDirectory)
        {
            if (Directory.Exists(extractDirectory))
                Directory.Delete(extractDirectory, true);
            Directory.CreateDirectory(extractDirectory);
            ZipFile.ExtractToDirectory(zipPath, extractDirectory);
            LoadDirectory(extractDirectory);
        }

        public void Save()
        {
            if (String.IsNullOrEmpty(DirectoryPath))
                throw new InvalidOperationException(L10n.Get("error.open_or_create_folder_first"));
            NormalizeBeforeSave();
            Directory.CreateDirectory(DirectoryPath);
            KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, "cars.dat"), Cars);
            KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, "fuel.dat"), Fuel);
            KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, "repairs.dat"), Repairs);
            KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, "utilities.dat"), Utilities);
            KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, KiloLedgerCodec.RepairCategoriesFile), Categories);
            KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, KiloLedgerCodec.ExpensesFile), Expenses);
            KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, KiloLedgerCodec.ExpenseCategoriesFile), ExpenseCategories);
            KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, KiloLedgerCodec.SettingsFile), Settings);
            SaveOptionalRows(KiloLedgerCodec.CarsMetaFile, CarsMetaRows);
            SaveOptionalRows(KiloLedgerCodec.TemplatesFile, TemplatesRows);
            SaveOptionalRows(KiloLedgerCodec.RemindersFile, RemindersRows);
            SaveOptionalRows(KiloLedgerCodec.NotesFile, NotesRows);
            SaveOptionalRows(KiloLedgerCodec.TripsFile, TripsRows);
            RecordIds.WriteTombstones(DirectoryPath, Deleted ?? new List<Tombstone>());
            KiloLedgerCodec.ValidateDirectory(DirectoryPath);
        }

        private void SaveOptionalRows(string fileName, List<string[]> rows)
        {
            KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, fileName), rows ?? new List<string[]>());
        }

        private string BuildSnapshotJson()
        {
            string token = ToSettings.GetOrCreateSnapshotDeviceToken(DirectoryPath);
            string created = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",
                CultureInfo.InvariantCulture);
            return "{\"schema\":\"kiloledger.snapshot\",\"schemaVersion\":1,\"appVersion\":" +
                QuoteSnapshotJson(AppVersion) + ",\"createdUtc\":" + QuoteSnapshotJson(created) +
                ",\"deviceToken\":" + QuoteSnapshotJson(token) + "}";
        }

        private static string QuoteSnapshotJson(string value)
        {
            if (value == null)
                value = "";
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"")
                .Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
        }

        /// <summary>
        /// Allocates Safety_yyyyMMdd_HHmmss next to the data folder (does not create it).
        /// </summary>
        public string AllocateSafetyBackupPath()
        {
            string parent = String.IsNullOrEmpty(DirectoryPath)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KiloLedger")
                : Path.GetDirectoryName(DirectoryPath);
            if (String.IsNullOrEmpty(parent))
                parent = DirectoryPath;
            string baseName = "Safety_" +
                DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(parent, baseName);
            int suffix = 1;
            while (Directory.Exists(path))
            {
                path = Path.Combine(parent, baseName + "_" +
                    suffix.ToString(CultureInfo.InvariantCulture));
                suffix++;
            }
            return path;
        }

        /// <summary>
        /// Copies current .dat (+ Receipts) into Safety_yyyyMMdd_HHmmss. Returns path.
        /// </summary>
        public string CreateSafetyBackup(string allocatedPath)
        {
            if (String.IsNullOrEmpty(DirectoryPath))
                throw new InvalidOperationException(L10n.Get("error.no_open_folder_for_backup"));
            if (!File.Exists(Path.Combine(DirectoryPath, "cars.dat")))
                return null;

            string path = allocatedPath;
            if (String.IsNullOrEmpty(path))
                path = AllocateSafetyBackupPath();
            Directory.CreateDirectory(path);
            for (int i = 0; i < KiloLedgerCodec.DataFiles.Length; i++)
            {
                string name = KiloLedgerCodec.DataFiles[i];
                string source = Path.Combine(DirectoryPath, name);
                if (File.Exists(source))
                    File.Copy(source, Path.Combine(path, name), true);
            }
            string receipts = Path.Combine(DirectoryPath, "Receipts");
            if (Directory.Exists(receipts))
            {
                string destReceipts = Path.Combine(path, "Receipts");
                Directory.CreateDirectory(destReceipts);
                string[] files = Directory.GetFiles(receipts);
                for (int i = 0; i < files.Length; i++)
                    File.Copy(files[i], Path.Combine(destReceipts, Path.GetFileName(files[i])), true);
            }
            NoteSuccessfulBackup();
            return path;
        }

        public void SaveZip(string zipPath)
        {
            Save();
            if (File.Exists(zipPath))
                File.Delete(zipPath);
            using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                for (int i = 0; i < KiloLedgerCodec.DataFiles.Length; i++)
                {
                    string fileName = KiloLedgerCodec.DataFiles[i];
                    string path = Path.Combine(DirectoryPath, fileName);
                    if (File.Exists(path))
                        archive.CreateEntryFromFile(path, fileName, CompressionLevel.Optimal);
                }
                ReceiptStore.AddFolderToZip(archive, DirectoryPath);
                string snapshot = BuildSnapshotJson();
                ZipArchiveEntry entry = archive.CreateEntry("snapshot.json", CompressionLevel.Optimal);
                using (StreamWriter writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
                    writer.Write(snapshot);
            }
            NoteSuccessfulBackup();
        }

        /// <summary>Updates last_backup_utc after local backup / ZIP / safety copy.</summary>
        public void NoteSuccessfulBackup()
        {
            if (String.IsNullOrEmpty(DirectoryPath))
                return;
            try
            {
                Settings = ToSettings.MarkBackupDone(Settings);
                KiloLedgerCodec.SaveRows(Path.Combine(DirectoryPath, KiloLedgerCodec.SettingsFile), Settings);
            }
            catch
            {
                // reminder stamp must not fail export
            }
        }

        public void ReplaceAll(
            List<string[]> cars,
            List<string[]> fuel,
            List<string[]> repairs,
            List<string[]> utilities,
            List<string[]> categories)
        {
            ReplaceAll(cars, fuel, repairs, utilities, categories, Expenses, ExpenseCategories, Settings);
        }

        public void ReplaceAll(
            List<string[]> cars,
            List<string[]> fuel,
            List<string[]> repairs,
            List<string[]> utilities,
            List<string[]> categories,
            List<string[]> expenses,
            List<string[]> expenseCategories,
            List<string[]> settings)
        {
            Cars = cars ?? new List<string[]>();
            Fuel = fuel ?? new List<string[]>();
            Repairs = repairs ?? new List<string[]>();
            Utilities = utilities ?? new List<string[]>();
            Categories = categories ?? new List<string[]>();
            Expenses = expenses ?? new List<string[]>();
            ExpenseCategories = expenseCategories ?? new List<string[]>();
            Settings = settings ?? ToSettings.ToRows(new ToIntervals());
            EnsureCategoriesFromRepairs();
            EnsureExpenseCategoriesFromExpenses();
        }

        public void NoteDeleted(string fileName, string id)
        {
            if (Deleted == null)
                Deleted = new List<Tombstone>();
            RecordIds.AddTombstone(Deleted, fileName, id);
        }

        private void EnsureCategoriesFromRepairs()
        {
            EnsureCategoriesFromRecords(Categories, Repairs, 3, KiloLedgerCodec.DefaultRepairCategories);
        }

        private void EnsureExpenseCategoriesFromExpenses()
        {
            EnsureCategoriesFromRecords(ExpenseCategories, Expenses, 2, KiloLedgerCodec.DefaultExpenseCategories);
        }

        private static void EnsureCategoriesFromRecords(
            List<string[]> categories,
            List<string[]> records,
            int recordCategoryColumn,
            string[] defaults)
        {
            Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < categories.Count; i++)
            {
                if (categories[i].Length == 0)
                    continue;
                string name = categories[i][0].Trim();
                if (name.Length > 0 && !known.ContainsKey(name))
                    known[name] = name;
            }

            for (int i = 0; i < records.Count; i++)
            {
                string[] content = RecordIds.StripId(records[i]);
                if (content.Length <= recordCategoryColumn)
                    continue;
                string category = (content[recordCategoryColumn] ?? "").Trim();
                if (category.Length == 0 || known.ContainsKey(category))
                    continue;
                known[category] = category;
                categories.Add(new string[] { category });
            }

            if (categories.Count == 0)
            {
                for (int i = 0; i < defaults.Length; i++)
                    categories.Add(new string[] { defaults[i] });
            }
        }

        private void NormalizeBeforeSave()
        {
            for (int i = 0; i < Cars.Count; i++)
            {
                string id = RecordIds.GetId(Cars[i]);
                string[] content = RecordIds.StripId(Cars[i]);
                content = Resize(content, 1);
                content[0] = (content[0] ?? "").Trim();
                Cars[i] = id != null ? RecordIds.WithId(content, id) : content;
            }
            Cars.RemoveAll(delegate(string[] row)
            {
                string[] content = RecordIds.StripId(row);
                return content.Length == 0 || String.IsNullOrEmpty(content[0]);
            });
            if (Cars.Count == 0)
                throw new InvalidDataException(L10n.Get("error.need_one_car"));
            RecordIds.EnsureIds(Cars, "cars.dat");

            for (int i = 0; i < Fuel.Count; i++)
                Fuel[i] = NormalizeFuelRow(Fuel[i]);
            RecordIds.EnsureIds(Fuel, "fuel.dat");

            for (int i = 0; i < Repairs.Count; i++)
            {
                string id = RecordIds.GetId(Repairs[i]);
                string[] content = Resize(RecordIds.StripId(Repairs[i]), 9);
                content[0] = KiloLedgerCodec.NormalizeDate(content[0]);
                content[1] = (content[1] ?? "").Trim();
                if (!String.IsNullOrEmpty((content[2] ?? "").Trim()))
                    content[2] = KiloLedgerCodec.FormatNumber(content[2]);
                else
                    content[2] = "";
                content[3] = (content[3] ?? "").Trim();
                content[4] = (content[4] ?? "").Trim();
                content[5] = content[5] ?? "";
                if (!String.IsNullOrEmpty((content[6] ?? "").Trim()))
                    content[6] = KiloLedgerCodec.FormatNumber(content[6]);
                else
                    content[6] = "1";
                content[7] = KiloLedgerCodec.FormatNumber(content[7]);
                content[8] = content[8] ?? "";
                Repairs[i] = id != null ? RecordIds.WithId(content, id) : content;
            }
            RecordIds.EnsureIds(Repairs, "repairs.dat");

            for (int i = 0; i < Utilities.Count; i++)
            {
                string id = RecordIds.GetId(Utilities[i]);
                string[] content = Resize(RecordIds.StripId(Utilities[i]), 8);
                content[0] = KiloLedgerCodec.NormalizeMonth(content[0]);
                for (int c = 1; c < 8; c++)
                {
                    string amount = (content[c] ?? "").Trim();
                    content[c] = amount.Length == 0 ? "" : KiloLedgerCodec.FormatNumber(amount);
                }
                Utilities[i] = id != null ? RecordIds.WithId(content, id) : content;
            }
            RecordIds.EnsureIds(Utilities, "utilities.dat");

            for (int i = 0; i < Categories.Count; i++)
            {
                string id = RecordIds.GetId(Categories[i]);
                string[] content = Resize(RecordIds.StripId(Categories[i]), 1);
                content[0] = (content[0] ?? "").Trim();
                Categories[i] = id != null ? RecordIds.WithId(content, id) : content;
            }
            Categories.RemoveAll(delegate(string[] row)
            {
                string[] content = RecordIds.StripId(row);
                return content.Length == 0 || String.IsNullOrEmpty(content[0]);
            });
            EnsureCategoriesFromRepairs();
            RecordIds.EnsureIds(Categories, KiloLedgerCodec.RepairCategoriesFile);

            for (int i = 0; i < Expenses.Count; i++)
            {
                string id = RecordIds.GetId(Expenses[i]);
                string[] content = Resize(RecordIds.StripId(Expenses[i]), 6);
                content[0] = KiloLedgerCodec.NormalizeDate(content[0]);
                content[1] = (content[1] ?? "").Trim();
                content[2] = (content[2] ?? "").Trim();
                content[3] = (content[3] ?? "").Trim();
                content[4] = KiloLedgerCodec.FormatNumber(content[4]);
                content[5] = content[5] ?? "";
                Expenses[i] = id != null ? RecordIds.WithId(content, id) : content;
            }
            RecordIds.EnsureIds(Expenses, KiloLedgerCodec.ExpensesFile);

            for (int i = 0; i < ExpenseCategories.Count; i++)
            {
                string id = RecordIds.GetId(ExpenseCategories[i]);
                string[] content = Resize(RecordIds.StripId(ExpenseCategories[i]), 1);
                content[0] = (content[0] ?? "").Trim();
                ExpenseCategories[i] = id != null ? RecordIds.WithId(content, id) : content;
            }
            ExpenseCategories.RemoveAll(delegate(string[] row)
            {
                string[] content = RecordIds.StripId(row);
                return content.Length == 0 || String.IsNullOrEmpty(content[0]);
            });
            EnsureExpenseCategoriesFromExpenses();
            RecordIds.EnsureIds(ExpenseCategories, KiloLedgerCodec.ExpenseCategoriesFile);

            if (Settings == null || Settings.Count == 0)
                Settings = ToSettings.ToRows(new ToIntervals());
            else
                Settings = ToSettings.Normalize(Settings);

            if (CarsMetaRows == null)
                CarsMetaRows = new List<string[]>();
            Dictionary<string, string[]> metaByCar =
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < CarsMetaRows.Count; i++)
            {
                CarPassport meta = CarsMeta.FromRow(CarsMetaRows[i]);
                if (meta.CarName.Length == 0)
                    continue;
                metaByCar[meta.CarName] = CarsMeta.ToRow(meta);
            }
            List<string[]> syncedMeta = new List<string[]>();
            for (int i = 0; i < Cars.Count; i++)
            {
                string[] carContent = RecordIds.StripId(Cars[i]);
                string name = carContent.Length > 0 ? (carContent[0] ?? "").Trim() : "";
                if (name.Length == 0)
                    continue;
                string[] row;
                if (metaByCar.TryGetValue(name, out row))
                    syncedMeta.Add(row);
            }
            CarsMetaRows = syncedMeta;
            RecordIds.EnsureIds(CarsMetaRows, KiloLedgerCodec.CarsMetaFile);

            if (TemplatesRows == null)
                TemplatesRows = new List<string[]>();
            List<string[]> validTemplates = new List<string[]>();
            for (int i = 0; i < TemplatesRows.Count; i++)
            {
                if (!RecordTemplates.IsValidRow(TemplatesRows[i]))
                    continue;
                validTemplates.Add(RecordTemplates.ToRow(RecordTemplates.FromRow(TemplatesRows[i])));
            }
            TemplatesRows = validTemplates;
            RecordIds.EnsureIds(TemplatesRows, KiloLedgerCodec.TemplatesFile);

            if (RemindersRows == null)
                RemindersRows = new List<string[]>();
            List<string[]> validReminders = new List<string[]>();
            for (int i = 0; i < RemindersRows.Count; i++)
            {
                if (!DateReminders.IsValidRow(RemindersRows[i]))
                    continue;
                validReminders.Add(DateReminders.ToRow(DateReminders.FromRow(RemindersRows[i])));
            }
            RemindersRows = validReminders;
            RecordIds.EnsureIds(RemindersRows, KiloLedgerCodec.RemindersFile);

            if (NotesRows == null)
                NotesRows = new List<string[]>();
            List<string[]> validNotes = new List<string[]>();
            for (int i = 0; i < NotesRows.Count; i++)
            {
                if (!CarNotes.IsValidRow(NotesRows[i]))
                    continue;
                validNotes.Add(CarNotes.ToRow(CarNotes.FromRow(NotesRows[i])));
            }
            NotesRows = validNotes;
            RecordIds.EnsureIds(NotesRows, KiloLedgerCodec.NotesFile);

            if (TripsRows == null)
                TripsRows = new List<string[]>();
            RecordIds.EnsureIds(TripsRows, KiloLedgerCodec.TripsFile);

            if (Deleted == null)
                Deleted = new List<Tombstone>();
            Deleted = RecordIds.CapTombstones(Deleted);
        }

        private static string[] NormalizeFuelRow(string[] source)
        {
            string id = RecordIds.GetId(source);
            string[] content = RecordIds.StripId(source ?? new string[0]);
            int length = content.Length;
            if (length < 5)
                length = 5;
            // date|car|km|liters|cost|price|comment|fullTank|purpose|station
            if (length > 10)
                length = 10;
            string[] row = Resize(content, length);
            row[0] = KiloLedgerCodec.NormalizeDate(row[0]);
            row[1] = (row[1] ?? "").Trim();
            row[2] = KiloLedgerCodec.FormatNumber(row[2]);
            row[3] = KiloLedgerCodec.FormatNumber(row[3]);
            row[4] = KiloLedgerCodec.FormatNumber(row[4]);
            if (row.Length > 5)
            {
                string price = (row[5] ?? "").Trim();
                if (price.Length == 0)
                {
                    decimal liters;
                    decimal cost;
                    if (KiloLedgerCodec.TryNumber(row[3], out liters) && liters > 0 &&
                        KiloLedgerCodec.TryNumber(row[4], out cost) && cost > 0)
                        row[5] = KiloLedgerCodec.FormatNumber((cost / liters).ToString(
                            System.Globalization.CultureInfo.InvariantCulture));
                    else
                        row[5] = "";
                }
                else
                    row[5] = KiloLedgerCodec.FormatNumber(price);
            }
            if (row.Length > 6)
                row[6] = (row[6] ?? "").Trim();
            if (row.Length > 7)
                row[7] = KiloLedgerCodec.NormalizeFullTankFlag(row[7]);
            if (row.Length > 8)
                row[8] = KiloLedgerCodec.NormalizePurpose(row[8]);
            if (row.Length > 9)
                row[9] = KiloLedgerCodec.NormalizeStation(row[9]);

            while (row.Length > 5)
            {
                string last = row[row.Length - 1] ?? "";
                if (last.Trim().Length > 0)
                    break;
                row = Resize(row, row.Length - 1);
            }
            return id != null ? RecordIds.WithId(row, id) : row;
        }

        private static string[] Resize(string[] source, int length)
        {
            string[] result = new string[length];
            for (int i = 0; i < length; i++)
                result[i] = i < source.Length ? (source[i] ?? "") : "";
            return result;
        }

        private static string ValidateCategoryName(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0)
                throw new InvalidOperationException(L10n.Get("error.enter_category_name"));
            if (String.Equals(name, "Все категории", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(L10n.Get("error.reserved_for_filter"));
            if (name.IndexOf('\r') >= 0 || name.IndexOf('\n') >= 0)
                throw new InvalidOperationException(L10n.Get("error.category_name_newline"));
            return name;
        }

        public void AddExpenseCategory(string name)
        {
            AddCategoryCore(ExpenseCategories, KiloLedgerCodec.ExpenseCategoriesFile, name);
        }

        public void RenameExpenseCategory(string oldName, string newName)
        {
            RenameCategoryCore(ExpenseCategories, oldName, newName, Expenses, 2);
        }

        public void DeleteExpenseCategory(string name)
        {
            DeleteCategoryCore(ExpenseCategories, KiloLedgerCodec.ExpenseCategoriesFile, name, Expenses, 2);
        }

        public void AddRepairCategory(string name)
        {
            AddCategoryCore(Categories, KiloLedgerCodec.RepairCategoriesFile, name);
        }

        public void RenameRepairCategory(string oldName, string newName)
        {
            RenameCategoryCore(Categories, oldName, newName, Repairs, 3);
        }

        public void DeleteRepairCategory(string name)
        {
            DeleteCategoryCore(Categories, KiloLedgerCodec.RepairCategoriesFile, name, Repairs, 3);
        }

        private static int FindCategoryIndex(List<string[]> categories, string name)
        {
            for (int i = 0; i < categories.Count; i++)
            {
                string[] c = RecordIds.StripId(categories[i]);
                if (c.Length > 0 && String.Equals(c[0].Trim(), name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private static void AddCategoryCore(List<string[]> categories, string fileName, string name)
        {
            name = ValidateCategoryName(name);
            if (FindCategoryIndex(categories, name) >= 0)
                throw new InvalidOperationException(L10n.Get("error.category_duplicate"));
            string[] row = RecordIds.EnsureId(new string[] { name }, RecordIds.PrefixForFile(fileName));
            categories.Add(row);
        }

        private static void RenameCategoryCore(
            List<string[]> categories,
            string oldName,
            string newName,
            List<string[]> records,
            int recordCategoryColumn)
        {
            newName = ValidateCategoryName(newName);
            int foundIndex = FindCategoryIndex(categories, oldName);
            if (foundIndex < 0)
                throw new InvalidOperationException(L10n.Get("error.category_missing"));
            if (String.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(L10n.Get("error.same_name"));
            if (FindCategoryIndex(categories, newName) >= 0)
                throw new InvalidOperationException(L10n.Get("error.category_exists"));

            string id = RecordIds.GetId(categories[foundIndex]);
            string[] newRow = new string[] { newName };
            categories[foundIndex] = id != null ? RecordIds.WithId(newRow, id) : newRow;

            for (int i = 0; i < records.Count; i++)
            {
                string rowId = RecordIds.GetId(records[i]);
                string[] content = RecordIds.StripId(records[i]);
                if (content.Length > recordCategoryColumn &&
                    String.Equals((content[recordCategoryColumn] ?? "").Trim(), oldName, StringComparison.OrdinalIgnoreCase))
                {
                    content[recordCategoryColumn] = newName;
                    records[i] = rowId != null ? RecordIds.WithId(content, rowId) : content;
                }
            }
        }

        private void DeleteCategoryCore(
            List<string[]> categories,
            string fileName,
            string name,
            List<string[]> records,
            int recordCategoryColumn)
        {
            int foundIndex = FindCategoryIndex(categories, name);
            if (foundIndex < 0)
                throw new InvalidOperationException(L10n.Get("error.category_missing"));

            for (int i = 0; i < records.Count; i++)
            {
                string[] content = RecordIds.StripId(records[i]);
                if (content.Length > recordCategoryColumn &&
                    String.Equals((content[recordCategoryColumn] ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(L10n.Get("error.move_records_from_category"));
            }

            string deletedId = RecordIds.GetId(categories[foundIndex]);
            categories.RemoveAt(foundIndex);
            if (deletedId != null)
            {
                if (Deleted == null)
                    Deleted = new List<Tombstone>();
                RecordIds.AddTombstone(Deleted, fileName, deletedId);
            }
        }
    }
}
