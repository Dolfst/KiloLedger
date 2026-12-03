using System;
using System.Collections.Generic;
using System.IO;

using KiloLedger.Localization;

namespace CarExpenses
{
    internal static partial class DataStore
    {
        private delegate List<string[]> RowListLoader();

        private sealed class CategoryConfig
        {
            public readonly string FileName;
            public readonly string[] Defaults;
            public readonly string InvalidDatErrorKey;
            public readonly RowListLoader LoadRecords;
            public readonly string RecordCategoryFileName;
            public readonly int RecordCategoryColumn;

            public CategoryConfig(
                string fileName,
                string[] defaults,
                string invalidDatErrorKey,
                RowListLoader loadRecords,
                string recordCategoryFileName,
                int recordCategoryColumn)
            {
                FileName = fileName;
                Defaults = defaults;
                InvalidDatErrorKey = invalidDatErrorKey;
                LoadRecords = loadRecords;
                RecordCategoryFileName = recordCategoryFileName;
                RecordCategoryColumn = recordCategoryColumn;
            }
        }

        private static CategoryConfig RepairCategoryConfig
        {
            get
            {
                return new CategoryConfig(
                    RepairCategoriesFile,
                    DefaultRepairCategories,
                    "error.invalid_repair_categories_dat",
                    new RowListLoader(LoadRepairs),
                    RepairsFile,
                    3);
            }
        }

        private static CategoryConfig ExpenseCategoryConfig
        {
            get
            {
                return new CategoryConfig(
                    ExpenseCategoriesFile,
                    DefaultExpenseCategories,
                    "error.invalid_expense_categories_dat",
                    new RowListLoader(LoadExpenses),
                    ExpensesFile,
                    2);
            }
        }

        internal static string[] LoadRepairCategories()
        {
            return LoadCategories(RepairCategoryConfig);
        }

        internal static void AddRepairCategory(string name)
        {
            AddCategory(RepairCategoryConfig, name);
        }

        internal static void RenameRepairCategory(string oldName, string newName)
        {
            RenameCategory(RepairCategoryConfig, oldName, newName);
        }

        internal static void DeleteRepairCategory(string name)
        {
            DeleteCategory(RepairCategoryConfig, name);
        }

        internal static string[] LoadExpenseCategories()
        {
            return LoadCategories(ExpenseCategoryConfig);
        }

        internal static void AddExpenseCategory(string name)
        {
            AddCategory(ExpenseCategoryConfig, name);
        }

        internal static void RenameExpenseCategory(string oldName, string newName)
        {
            RenameCategory(ExpenseCategoryConfig, oldName, newName);
        }

        internal static void DeleteExpenseCategory(string name)
        {
            DeleteCategory(ExpenseCategoryConfig, name);
        }

        private static void EnsureRepairCategoriesFile()
        {
            EnsureCategoryFile(RepairCategoryConfig);
        }

        private static void EnsureRepairCategories()
        {
            EnsureCategories(RepairCategoryConfig);
        }

        private static void EnsureExpenseCategoriesFile()
        {
            EnsureCategoryFile(ExpenseCategoryConfig);
        }

        private static void EnsureExpenseCategories()
        {
            EnsureCategories(ExpenseCategoryConfig);
        }

        private static void WriteRepairCategories(List<string[]> rows)
        {
            WriteCategoryRows(RepairCategoriesFile, rows);
        }

        private static void WriteExpenseCategories(List<string[]> rows)
        {
            WriteCategoryRows(ExpenseCategoriesFile, rows);
        }

        private static List<string[]> CreateRepairCategoryRows(IList<string> categories)
        {
            List<string[]> rows = new List<string[]>();
            for (int i = 0; i < categories.Count; i++)
                rows.Add(new string[] { categories[i] });
            return rows;
        }

        private static void EnsureCategoryFile(CategoryConfig config)
        {
            string path = GetPath(config.FileName);
            if (File.Exists(path))
                return;
            WriteCategoryRows(config.FileName, CreateRepairCategoryRows(config.Defaults));
        }

        private static void EnsureCategories(CategoryConfig config)
        {
            EnsureCategoryFile(config);
            if (config.RecordCategoryFileName == ExpensesFile)
                EnsureExpenseFile();

            List<string[]> categoryRows = ReadRows(config.FileName);
            List<string> categories = new List<string>();
            bool changed = false;
            for (int i = 0; i < categoryRows.Count; i++)
            {
                if (categoryRows[i].Length < 1 || categoryRows[i].Length > 2 ||
                    categoryRows[i][0].Trim().Length == 0)
                    throw new InvalidDataException(L10n.Get(config.InvalidDatErrorKey));
                if (categoryRows[i].Length == 2 && !RecordIds.LooksLikeId(categoryRows[i][1]))
                    throw new InvalidDataException(L10n.Get(config.InvalidDatErrorKey));
                if (!RecordIds.HasId(categoryRows[i]))
                    changed = true;
                string name = categoryRows[i][0].Trim();
                if (ContainsCategory(categories, name))
                    changed = true;
                else
                    categories.Add(name);
            }

            List<string[]> records = config.LoadRecords();
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].Length <= config.RecordCategoryColumn)
                    continue;
                string category = records[i][config.RecordCategoryColumn];
                if (category == null || category.Length == 0 || ContainsCategory(categories, category))
                    continue;
                categories.Add(category);
                changed = true;
            }

            if (categories.Count == 0 && config.Defaults.Length > 0)
            {
                for (int i = 0; i < config.Defaults.Length; i++)
                    categories.Add(config.Defaults[i]);
                changed = true;
            }

            if (changed)
                SaveCategories(config.FileName, categories);
        }

        private static string[] LoadCategories(CategoryConfig config)
        {
            EnsureCategories(config);
            List<string[]> rows = ReadRows(config.FileName);
            string[] categories = new string[rows.Count];
            for (int i = 0; i < rows.Count; i++)
                categories[i] = rows[i][0];
            return categories;
        }

        private static void AddCategory(CategoryConfig config, string name)
        {
            name = ValidateRepairCategoryName(name);
            List<string> categories = new List<string>(LoadCategories(config));
            if (ContainsCategory(categories, name))
                throw new InvalidOperationException(L10n.Get("error.category_duplicate"));
            categories.Add(name);
            SaveCategories(config.FileName, categories);
        }

        private static void RenameCategory(CategoryConfig config, string oldName, string newName)
        {
            newName = ValidateRepairCategoryName(newName);
            List<string> categories = new List<string>(LoadCategories(config));
            int categoryIndex = FindCategory(categories, oldName);
            if (categoryIndex < 0)
                throw new InvalidOperationException(L10n.Get("error.category_missing"));
            if (String.Equals(categories[categoryIndex], newName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(L10n.Get("error.same_name"));
            if (ContainsCategory(categories, newName))
                throw new InvalidOperationException(L10n.Get("error.category_exists"));

            string previousName = categories[categoryIndex];
            List<string> previousCategories = new List<string>(categories);
            List<string[]> records = config.LoadRecords();
            for (int i = 0; i < records.Count; i++)
                if (records[i].Length > config.RecordCategoryColumn &&
                    String.Equals(records[i][config.RecordCategoryColumn], previousName, StringComparison.OrdinalIgnoreCase))
                    records[i][config.RecordCategoryColumn] = newName;

            categories[categoryIndex] = newName;
            SaveCategories(config.FileName, categories);
            try
            {
                SaveRows(config.RecordCategoryFileName, records);
            }
            catch (Exception renameError)
            {
                try
                {
                    SaveCategories(config.FileName, previousCategories);
                }
                catch (Exception rollbackError)
                {
                    throw new IOException((L10n.Get("error.rename_category_failed") + " ") +
                        renameError.Message + (L10n.Get("error.rollback_categories_failed") + " ") +
                        rollbackError.Message);
                }
                throw;
            }
        }

        private static void DeleteCategory(CategoryConfig config, string name)
        {
            List<string> categories = new List<string>(LoadCategories(config));
            int categoryIndex = FindCategory(categories, name);
            if (categoryIndex < 0)
                throw new InvalidOperationException(L10n.Get("error.category_missing"));

            List<string[]> records = config.LoadRecords();
            for (int i = 0; i < records.Count; i++)
                if (records[i].Length > config.RecordCategoryColumn &&
                    String.Equals(records[i][config.RecordCategoryColumn], categories[categoryIndex], StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        L10n.Get("error.move_records_from_category"));

            List<string[]> categoryRows = ReadRows(config.FileName);
            string deletedId = null;
            for (int i = 0; i < categoryRows.Count; i++)
                if (String.Equals(categoryRows[i][0], categories[categoryIndex], StringComparison.OrdinalIgnoreCase))
                {
                    deletedId = RecordIds.GetId(categoryRows[i]);
                    break;
                }

            categories.RemoveAt(categoryIndex);
            SaveCategories(config.FileName, categories);
            if (deletedId != null)
                RecordIds.AddTombstone(DataDirectory, config.FileName, deletedId);
        }

        private static void SaveCategories(string fileName, List<string> categories)
        {
            Dictionary<string, string> existingIds = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            if (File.Exists(GetPath(fileName)))
            {
                List<string[]> previous = ReadRows(fileName);
                for (int i = 0; i < previous.Count; i++)
                {
                    string id = RecordIds.GetId(previous[i]);
                    if (id != null && previous[i].Length > 0 && !existingIds.ContainsKey(previous[i][0]))
                        existingIds.Add(previous[i][0], id);
                }
            }
            List<string[]> rows = new List<string[]>();
            string prefix = RecordIds.PrefixForFile(fileName);
            for (int i = 0; i < categories.Count; i++)
            {
                string[] row = new string[] { categories[i] };
                string id;
                if (existingIds.TryGetValue(categories[i], out id))
                    row = RecordIds.WithId(row, id);
                else
                    row = RecordIds.EnsureId(row, prefix);
                rows.Add(row);
            }
            SaveRows(fileName, rows);
        }

        private static void WriteCategoryRows(string fileName, List<string[]> rows)
        {
            using (StreamWriter writer = new StreamWriter(GetPath(fileName), false))
                for (int i = 0; i < rows.Count; i++)
                    writer.WriteLine(EncodeRow(rows[i]));
        }

        private static string ValidateRepairCategoryName(string name)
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

        private static bool ContainsCategory(List<string> categories, string name)
        {
            return FindCategory(categories, name) >= 0;
        }

        private static int FindCategory(List<string> categories, string name)
        {
            for (int i = 0; i < categories.Count; i++)
                if (String.Equals(categories[i], name, StringComparison.OrdinalIgnoreCase))
                    return i;
            return -1;
        }
    }
}
