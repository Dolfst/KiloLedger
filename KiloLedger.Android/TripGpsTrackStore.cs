using System;
using System.IO;
using System.IO.Compression;
using KiloLedger.Localization;

namespace KiloLedger.Android;

/// <summary>Optional GPX beside .dat: Data/GpsTracks/{g_id}.gpx (Android-first; included in full ZIP export).</summary>
internal static class TripGpsTrackStore
{
    internal const string FolderName = "GpsTracks";

    internal static string GetFolder(string dataDirectory)
    {
        return Path.Combine(dataDirectory, FolderName);
    }

    internal static string PathForId(string dataDirectory, string tripId)
    {
        if (String.IsNullOrEmpty(tripId) || !RecordIds.LooksLikeId(tripId))
            throw new ArgumentException(L10n.Get("error.invalid_trip_track_id"), "tripId");
        return Path.Combine(GetFolder(dataDirectory), tripId + ".gpx");
    }

    internal static bool Exists(string dataDirectory, string tripId)
    {
        if (String.IsNullOrEmpty(tripId) || !RecordIds.LooksLikeId(tripId))
            return false;
        return File.Exists(PathForId(dataDirectory, tripId));
    }

    internal static void EnsureFolder(string dataDirectory)
    {
        Directory.CreateDirectory(GetFolder(dataDirectory));
    }

    internal static void Save(string dataDirectory, string tripId, System.Collections.Generic.IReadOnlyList<GpxPoint> points, string trackName)
    {
        EnsureFolder(dataDirectory);
        string path = PathForId(dataDirectory, tripId);
        string temp = path + ".tmp";
        using (FileStream output = File.Create(temp))
            GpxCodec.Write(output, points, trackName);
        if (File.Exists(path))
            File.Delete(path);
        File.Move(temp, path);
    }

    internal static void CopyFolder(string sourceDataDir, string destDataDir)
    {
        string source = GetFolder(sourceDataDir);
        string dest = GetFolder(destDataDir);
        if (!Directory.Exists(source))
            return;
        Directory.CreateDirectory(dest);
        string[] files = Directory.GetFiles(source, "*.gpx");
        for (int i = 0; i < files.Length; i++)
        {
            string name = Path.GetFileName(files[i]);
            if (!IsSafeTrackFileName(name))
                continue;
            File.Copy(files[i], Path.Combine(dest, name), true);
        }
    }

    internal static void AddFolderToZip(ZipArchive archive, string dataDirectory)
    {
        string folder = GetFolder(dataDirectory);
        if (!Directory.Exists(folder))
            return;
        string[] files = Directory.GetFiles(folder, "*.gpx");
        for (int i = 0; i < files.Length; i++)
        {
            string name = Path.GetFileName(files[i]);
            if (!IsSafeTrackFileName(name))
                continue;
            ZipArchiveEntry entry = archive.CreateEntry(FolderName + "/" + name, CompressionLevel.Optimal);
            using (Stream entryStream = entry.Open())
            using (FileStream input = File.OpenRead(files[i]))
                input.CopyTo(entryStream);
        }
    }

    internal static void ExtractFromZipEntry(ZipArchiveEntry entry, string dataDirectory)
    {
        if (entry == null || String.IsNullOrEmpty(entry.FullName))
            return;
        string normalized = entry.FullName.Replace('\\', '/');
        string fileName = Path.GetFileName(normalized);
        if (!IsSafeTrackFileName(fileName))
            return;
        bool underFolder = normalized.StartsWith(FolderName + "/", StringComparison.OrdinalIgnoreCase) ||
            (normalized.IndexOf('/') < 0 && IsSafeTrackFileName(normalized));
        if (!underFolder && normalized.IndexOf('/') >= 0)
            return;
        EnsureFolder(dataDirectory);
        string dest = Path.Combine(GetFolder(dataDirectory), fileName);
        using (Stream entryStream = entry.Open())
        using (FileStream output = File.Create(dest))
            entryStream.CopyTo(output);
    }

    internal static bool IsSafeTrackFileName(string name)
    {
        if (String.IsNullOrEmpty(name) || name.IndexOf("..") >= 0)
            return false;
        if (!name.EndsWith(".gpx", StringComparison.OrdinalIgnoreCase))
            return false;
        string id = Path.GetFileNameWithoutExtension(name);
        return RecordIds.LooksLikeId(id) && id.StartsWith("g_", StringComparison.OrdinalIgnoreCase);
    }
}