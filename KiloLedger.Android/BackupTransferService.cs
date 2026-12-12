using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Android.Content;
using KiloLedger.Localization;
using Uri = global::Android.Net.Uri;

namespace KiloLedger.Android;

internal static class BackupTransferService
{
    internal static void ImportZipStream(Stream input, string destination, Action<string> validateSnapshot)
    {
        if (input == null)
            throw new IOException(L10n.Get("error.open_zip_failed"));
        using (input)
        using (ZipArchive archive = new ZipArchive(input, ZipArchiveMode.Read))
        {
            for (int i = 0; i < archive.Entries.Count; i++)
            {
                ZipArchiveEntry snapshotEntry = archive.Entries[i];
                if (!String.Equals(Path.GetFileName(snapshotEntry.FullName), "snapshot.json",
                    StringComparison.OrdinalIgnoreCase))
                    continue;
                using (Stream snapshotStream = snapshotEntry.Open())
                using (StreamReader snapshotReader = new StreamReader(snapshotStream, Encoding.UTF8))
                    validateSnapshot(snapshotReader.ReadToEnd());
            }
            for (int i = 0; i < archive.Entries.Count; i++)
            {
                ZipArchiveEntry entry = archive.Entries[i];
                if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
                    continue;
                string name = Path.GetFileName(entry.FullName);
                string normalized = (entry.FullName ?? "").Replace('\\', '/');
                if (ExpenseDataCodec.IsDataFile(name) &&
                    normalized.IndexOf('/') < 0)
                {
                    using (Stream entryStream = entry.Open())
                    using (FileStream output = File.Create(Path.Combine(destination, name)))
                        entryStream.CopyTo(output);
                }
                else if (ReceiptStore.IsSafeReceiptFileName(name))
                {
                    ReceiptStore.ExtractFromZipEntry(entry, destination);
                }
                else if (TripGpsTrackStore.IsSafeTrackFileName(name))
                {
                    TripGpsTrackStore.ExtractFromZipEntry(entry, destination);
                }
            }
        }
    }

    internal static void ImportXlsx(ContentResolver resolver, Uri uri, string cacheDir, string destination)
    {
        string tempPath = Path.Combine(cacheDir, "import_" + Guid.NewGuid().ToString("N") + ".xlsx");
        try
        {
            CopyUriToFile(resolver, uri, tempPath);
            XlsxExchange.Import(destination, tempPath);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    internal static void CopyUriToFile(ContentResolver resolver, Uri uri, string destination)
    {
        Stream input = resolver.OpenInputStream(uri);
        if (input == null)
            throw new IOException(L10n.Get("error.open_file_failed"));
        using (input)
        using (FileStream output = File.Create(destination))
            input.CopyTo(output);
    }

    internal static string GetDisplayName(ContentResolver resolver, Uri uri)
    {
        using (var cursor = resolver.Query(uri, new string[] { "_display_name" },
            null, null, null))
        {
            if (cursor != null && cursor.MoveToFirst())
            {
                int column = cursor.GetColumnIndex("_display_name");
                if (column >= 0)
                    return cursor.GetString(column);
            }
        }
        return uri.LastPathSegment ?? "";
    }

    internal static void InstallImportedData(string dataDirectory, string source, string[] dataFiles)
    {
        string safetyBackup = null;
        if (ExpenseDataStore.HasCompleteCoreFiles(dataDirectory))
            safetyBackup = ExpenseDataStore.CreateSafetyBackup(dataDirectory, null);

        try
        {
            ExpenseDataStore.CopyDataFiles(source, dataDirectory);
            ExpenseDataCodec.ValidateDirectory(dataDirectory);
        }
        catch (Exception importError)
        {
            if (safetyBackup != null)
            {
                try
                {
                    ExpenseDataStore.CopyDataFiles(safetyBackup, dataDirectory);
                }
                catch (Exception rollbackError)
                {
                    throw new IOException((L10n.Get("error.import_incomplete_colon") + " ") + importError.Message +
                        (L10n.Get("error.rollback_prev_data_failed") + " ") + rollbackError.Message +
                        (L10n.Get("msg.dot_backup_colon") + " ") + safetyBackup);
                }
            }
            else
            {
                for (int i = 0; i < dataFiles.Length; i++)
                {
                    string partialFile = Path.Combine(dataDirectory, dataFiles[i]);
                    if (File.Exists(partialFile))
                        File.Delete(partialFile);
                }
            }
            throw;
        }
    }

    internal static void DeleteStaging(string directory)
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, true);
    }
}
