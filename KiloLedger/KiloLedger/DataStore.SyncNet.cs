using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

using KiloLedger.Localization;

namespace CarExpenses
{
    internal static partial class DataStore
    {
        private delegate bool SyncRowValidator(string[] row);

        private static bool IsValidTripRow(string[] row)
        {
            if (row == null)
                return false;
            string[] content = RecordIds.StripId(row);
            if (content.Length != 7)
                return false;
            if ((content[0] ?? "").Trim().Length != 10 ||
                (content[1] ?? "").Trim().Length == 0)
                return false;
            decimal startKm;
            decimal endKm;
            if (!TryNumber(content[2], out startKm) ||
                !TryNumber(content[3], out endKm))
                return false;
            if (startKm < 0 || endKm < startKm)
                return false;
            if (RecordIds.HasId(row) && !RecordIds.LooksLikeId(RecordIds.GetId(row)))
                return false;
            return true;
        }

        private static void ValidateSyncDirectory(string directory)
        {
            for (int i = 0; i < CoreDataFiles.Length; i++)
            {
                string path = Path.Combine(directory, CoreDataFiles[i]);
                if (!File.Exists(path))
                    throw new InvalidDataException((L10n.Get("error.file_not_received") + " ") + CoreDataFiles[i] + ".");
                List<string[]> rows = ReadRowsFromPath(path);
                for (int j = 0; j < rows.Count; j++)
                    if (!IsValidSyncColumnCount(CoreDataFiles[i], rows[j].Length))
                        throw new InvalidDataException((L10n.Get("error.invalid_record_format_in") + " ") +
                            CoreDataFiles[i] + ".");
                if (i == 0 && rows.Count == 0)
                    throw new InvalidDataException(L10n.Get("error.car_list_empty"));
            }

            ValidateSyncCategoryTable(directory, RepairCategoriesFile,
                "error.invalid_repair_cats_fmt", "error.invalid_id_repair_cats");
            ValidateSyncTable(directory, ExpensesFile,
                delegate(string[] row) { return IsValidSyncColumnCount(ExpensesFile, row.Length); },
                "error.invalid_expenses_dat");
            ValidateSyncCategoryTable(directory, ExpenseCategoriesFile,
                "error.invalid_expense_cats_fmt", "error.invalid_id_expense_cats");
            ValidateSyncTable(directory, CarsMetaFile,
                new SyncRowValidator(CarsMeta.IsValidRow), "error.invalid_cars_meta_dat");
            ValidateSyncTable(directory, TemplatesFile,
                new SyncRowValidator(RecordTemplates.IsValidRow), "error.invalid_templates_dat");
            ValidateSyncTable(directory, RemindersFile,
                new SyncRowValidator(DateReminders.IsValidRow), "error.invalid_reminders_dat");
            ValidateSyncTable(directory, NotesFile,
                new SyncRowValidator(CarNotes.IsValidRow), "error.invalid_notes_dat");
            ValidateSyncTable(directory, TripsFile,
                new SyncRowValidator(IsValidTripRow), "error.invalid_trips_dat");
        }

        private static void ValidateSyncTable(string directory, string fileName,
            SyncRowValidator validator, string errorKey)
        {
            string path = Path.Combine(directory, fileName);
            if (!File.Exists(path))
                return;
            List<string[]> rows = ReadRowsFromPath(path);
            for (int i = 0; i < rows.Count; i++)
                if (!validator(rows[i]))
                    throw new InvalidDataException(L10n.Get(errorKey));
        }

        private static void ValidateSyncCategoryTable(string directory, string fileName,
            string formatErrorKey, string idErrorKey)
        {
            string path = Path.Combine(directory, fileName);
            if (!File.Exists(path))
                return;
            List<string[]> categories = ReadRowsFromPath(path);
            for (int i = 0; i < categories.Count; i++)
            {
                if (categories[i].Length < 1 || categories[i].Length > 2 ||
                    categories[i][0].Trim().Length == 0)
                    throw new InvalidDataException(L10n.Get(formatErrorKey));
                if (categories[i].Length == 2 && !RecordIds.LooksLikeId(categories[i][1]))
                    throw new InvalidDataException(L10n.Get(idErrorKey));
            }
        }

        private static void EnsureDeletedFile()
        {
            string path = GetPath(DeletedFile);
            if (!File.Exists(path))
            {
                using (StreamWriter writer = new StreamWriter(path, false))
                {
                }
            }
        }

        private static void EnsureRecordIdsOnDisk()
        {
            string[] trackedFiles = new string[]
            {
                CarsFile, FuelFile, RepairsFile, UtilitiesFile,
                RepairCategoriesFile, ExpensesFile, ExpenseCategoriesFile,
                CarsMetaFile, TemplatesFile, RemindersFile, NotesFile, TripsFile
            };
            for (int i = 0; i < trackedFiles.Length; i++)
                EnsureIdsInFile(trackedFiles[i]);
        }

        private static void EnsureIdsInFile(string fileName)
        {
            string path = GetPath(fileName);
            if (!File.Exists(path))
                return;
            List<string[]> rows = ReadRows(fileName);
            bool changed = false;
            string prefix = RecordIds.PrefixForFile(fileName);
            for (int i = 0; i < rows.Count; i++)
            {
                if (RecordIds.HasId(rows[i]))
                    continue;
                rows[i] = RecordIds.EnsureId(rows[i], prefix);
                changed = true;
            }
            if (changed)
                SaveRows(fileName, rows);
        }

        private static byte[] ReadFileBytes(string path)
        {
            using (FileStream input = File.OpenRead(path))
            {
                if (input.Length > Int32.MaxValue)
                    throw new InvalidDataException(L10n.Get("error.sync_file_too_big"));
                byte[] content = new byte[(int)input.Length];
                int offset = 0;
                while (offset < content.Length)
                {
                    int count = input.Read(content, offset, content.Length - offset);
                    if (count == 0)
                        throw new EndOfStreamException(L10n.Get("error.read_sync_file_failed"));
                    offset += count;
                }
                return content;
            }
        }

        private static byte[] ReadSyncBytes(NetworkStream stream, int length)
        {
            byte[] bytes = new byte[length];
            int offset = 0;
            while (offset < length)
            {
                WaitForSyncBytes();
                int count = stream.Read(bytes, offset, length - offset);
                if (count == 0)
                    throw new EndOfStreamException(L10n.Get("error.sync_connection_interrupted"));
                offset += count;
            }
            return bytes;
        }

        private static Socket activeSyncSocket;
        private static int syncReadTimeoutMicroseconds;
        private static readonly Guid InternetDestination =
            new Guid("436EF144-B4FB-4863-A041-8F905A62C572");
        private static readonly Guid WorkDestination =
            new Guid("A1182988-0D73-439e-87AD-2A5B369F808B");

        internal static void BindSyncSocket(Socket socket, int readTimeoutMicroseconds)
        {
            activeSyncSocket = socket;
            syncReadTimeoutMicroseconds = readTimeoutMicroseconds;
        }

        internal static IntPtr OpenRoute(string address)
        {
            try
            {
                Guid mapped = Guid.Empty;
                int mappedOk = ConnMgrMapURL("http://" + address + "/", ref mapped, 0);
                Guid first = mappedOk == 0 && !mapped.Equals(Guid.Empty)
                    ? mapped
                    : InternetDestination;
                Guid second = first.Equals(WorkDestination)
                    ? InternetDestination
                    : WorkDestination;

                IntPtr handle;
                int status;
                if (TryOpenRoute(first, out handle, out status))
                    return handle;
                ReleaseRouteHandle(handle);
                if (!second.Equals(first) && TryOpenRoute(second, out handle, out status))
                    return handle;
                ReleaseRouteHandle(handle);
            }
            catch (Exception)
            {
            }
            return IntPtr.Zero;
        }

        internal static void CloseRoute(IntPtr handle)
        {
            ReleaseRouteHandle(handle);
        }

        private static bool TryOpenRoute(Guid destination, out IntPtr handle, out int status)
        {
            handle = IntPtr.Zero;
            status = 0;
            ConnMgrConnectionInfo info = new ConnMgrConnectionInfo();
            info.cbSize = Marshal.SizeOf(typeof(ConnMgrConnectionInfo));
            info.dwParams = 0x1;
            info.dwFlags = 0;
            info.dwPriority = 0x8000;
            info.guidDestNet = destination;
            int result = ConnMgrEstablishConnectionSync(ref info, ref handle, 20000, ref status);
            return result == 0 && status == 0x10;
        }

        private static void ReleaseRouteHandle(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
                return;
            try
            {
                ConnMgrReleaseConnection(handle, 1);
            }
            catch (Exception)
            {
            }
        }

        private static void WaitForSyncBytes()
        {
            Socket socket = activeSyncSocket;
            if (socket == null || syncReadTimeoutMicroseconds <= 0)
                return;
            try
            {
                if (socket.Poll(syncReadTimeoutMicroseconds, SelectMode.SelectRead))
                    return;
            }
            catch (NotSupportedException)
            {
                return;
            }

            int seconds = syncReadTimeoutMicroseconds / 1000000;
            throw new IOException((L10n.Get("error.phone_no_response_in") + " ") +
                seconds.ToString(CultureInfo.InvariantCulture) +
                (" " + L10n.Get("sync.wait_hint_android")));
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ConnMgrConnectionInfo
        {
            public int cbSize;
            public int dwParams;
            public int dwFlags;
            public int dwPriority;
            public int bExclusive;
            public int bDisabled;
            public Guid guidDestNet;
            public IntPtr hWnd;
            public int uMsg;
            public int lParam;
            public int ulMaxCost;
            public int ulMinRcvBw;
            public int ulMaxConnLatency;
        }

        [DllImport("cellcore.dll", CharSet = CharSet.Unicode)]
        private static extern int ConnMgrMapURL(string url, ref Guid networkGuid, int reserved);

        [DllImport("cellcore.dll")]
        private static extern int ConnMgrEstablishConnectionSync(
            ref ConnMgrConnectionInfo info, ref IntPtr connection, uint timeoutMs, ref int status);

        [DllImport("cellcore.dll")]
        private static extern int ConnMgrReleaseConnection(IntPtr connection, int cache);

        private static string GetBackupRoot()
        {
            string[] cardRoots = new string[]
            {
                @"\Storage Card", @"\SD Card", @"\SDMMC"
            };
            for (int i = 0; i < cardRoots.Length; i++)
                if (Directory.Exists(cardRoots[i]))
                    return Path.Combine(cardRoots[i], "KiloLedger_Backups");
            throw new DirectoryNotFoundException(
                L10n.Get("error.sd_card_not_found"));
        }

        private static string GetLocalBackupRoot()
        {
            return Path.Combine(Path.GetDirectoryName(DataDirectory), "KiloLedger_LocalBackups");
        }

        private static bool HasCompleteBackup(string backupPath)
        {
            if (!Directory.Exists(backupPath))
                return false;
            for (int i = 0; i < CoreDataFiles.Length; i++)
                if (!File.Exists(Path.Combine(backupPath, CoreDataFiles[i])))
                    return false;
            return true;
        }

        internal static void CreateStartMenuShortcut()
        {
            string executablePath = GetExecutablePath();

            // «Пуск → Программы»: основной ярлык, который виден в меню на КПК.
            string programsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            if (programsDirectory == null || programsDirectory.Length == 0)
                throw new IOException(L10n.Get("error.wm_start_menu_path"));
            EnsureStartMenuShortcut(programsDirectory, executablePath);

            // Если старый ярлык лежит в корне «Пуск», перенацелим и его на текущий exe.
            string startMenuDirectory = Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
            if (startMenuDirectory != null && startMenuDirectory.Length > 0)
            {
                string rootShortcut = Path.Combine(startMenuDirectory, StartMenuShortcut);
                if (File.Exists(rootShortcut))
                    WriteStartMenuShortcut(rootShortcut, executablePath);
            }
        }

        private static void EnsureStartMenuShortcut(string directory, string executablePath)
        {
            Directory.CreateDirectory(directory);
            WriteStartMenuShortcut(Path.Combine(directory, StartMenuShortcut), executablePath);
        }

        private static void WriteStartMenuShortcut(string shortcutPath, string executablePath)
        {
            string target = "\"" + executablePath + "\"";
            string content = target.Length.ToString(CultureInfo.InvariantCulture) + "#" + target;

            if (File.Exists(shortcutPath))
            {
                string existing;
                using (StreamReader reader = new StreamReader(shortcutPath, Encoding.ASCII))
                    existing = reader.ReadToEnd();
                if (string.Equals(existing, content, StringComparison.Ordinal))
                    return;
            }

            using (StreamWriter writer = new StreamWriter(shortcutPath, false, Encoding.ASCII))
                writer.Write(content);
        }

        private static string GetExecutablePath()
        {
            StringBuilder path = new StringBuilder(260);
            int length = GetModuleFileName(IntPtr.Zero, path, path.Capacity);
            if (length <= 0 || length >= path.Capacity)
                throw new IOException(L10n.Get("error.cannot_find_exe_path"));
            return path.ToString();
        }

        [DllImport("coredll.dll", CharSet = CharSet.Unicode)]
        private static extern int GetModuleFileName(IntPtr module, StringBuilder fileName, int size);

        internal static string LoadLastSyncAddress()
        {
            string path = GetPath(SyncAddressFile);
            if (!File.Exists(path))
                return "";
            using (StreamReader reader = new StreamReader(path))
            {
                string line = reader.ReadLine();
                return line == null ? "" : line.Trim();
            }
        }

        internal static void SaveLastSyncAddress(string address)
        {
            if (address == null)
                address = "";
            address = address.Trim();
            Directory.CreateDirectory(DataDirectory);
            using (StreamWriter writer = new StreamWriter(GetPath(SyncAddressFile), false))
                writer.WriteLine(address);
        }
    }
}
