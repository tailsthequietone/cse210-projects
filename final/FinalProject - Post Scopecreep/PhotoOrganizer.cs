using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

public class PhotoOrganizer
{
    private int _photosMovedCount;
    private int _foldersCreatedCount;

    public PhotoOrganizer()
    {
        _photosMovedCount = 0;
        _foldersCreatedCount = 0;
    }

    public int GetPhotosMovedCount() => _photosMovedCount;

    public int GetFoldersCreatedCount() => _foldersCreatedCount;

    public int CountImages(List<FileItem> scannedFiles)
    {
        int count = 0;
        foreach (FileItem item in scannedFiles)
        {
            if (item is ImageFile && File.Exists(item.GetFilePath()))
            {
                count++;
            }
        }
        return count;
    }

    public string GetMonthFolderName(DateTime dateTaken)
    {
        // Format like "2026-03 - March" sorts chronologically and is always Windows-safe
        return dateTaken.ToString("yyyy-MM - MMMM", CultureInfo.InvariantCulture);
    }

    public SortedDictionary<string, List<ImageFile>> BuildPhotoPlan(
        List<FileItem> scannedFiles,
        string rootFolder,
        bool useFileDateFallback,
        out int exifCount,
        out int fallbackCount,
        out int noDateSkippedCount,
        out int alreadySortedCount)
    {
        SortedDictionary<string, List<ImageFile>> plan =
            new SortedDictionary<string, List<ImageFile>>(StringComparer.OrdinalIgnoreCase);

        exifCount = 0;
        fallbackCount = 0;
        noDateSkippedCount = 0;
        alreadySortedCount = 0;

        string normalizedRoot = Path.GetFullPath(rootFolder);

        foreach (FileItem item in scannedFiles)
        {
            if (!(item is ImageFile imageFile))
            {
                continue;
            }

            string filePath = imageFile.GetFilePath();
            if (!File.Exists(filePath))
            {
                continue;
            }

            if (!imageFile.TryGetEffectiveDate(useFileDateFallback, out DateTime photoDate, out bool fromExif))
            {
                noDateSkippedCount++;
                continue;
            }

            string folderName = GetMonthFolderName(photoDate);
            string targetDir = Path.GetFullPath(Path.Combine(normalizedRoot, folderName));
            string currentDirRaw = Path.GetDirectoryName(filePath);
            string currentDir = string.IsNullOrEmpty(currentDirRaw) ? "" : Path.GetFullPath(currentDirRaw);

            if (string.Equals(currentDir, targetDir, StringComparison.OrdinalIgnoreCase))
            {
                alreadySortedCount++;
                continue;
            }

            if (fromExif)
            {
                exifCount++;
            }
            else
            {
                fallbackCount++;
            }

            if (!plan.ContainsKey(folderName))
            {
                plan[folderName] = new List<ImageFile>();
            }

            plan[folderName].Add(imageFile);
        }

        return plan;
    }

    public List<string> ExecutePhotoPlan(SortedDictionary<string, List<ImageFile>> plan, string rootFolder)
    {
        List<string> results = new List<string>();
        string normalizedRoot = Path.GetFullPath(rootFolder);

        foreach (KeyValuePair<string, List<ImageFile>> entry in plan)
        {
            string folderName = entry.Key;
            string targetDir = Path.Combine(normalizedRoot, folderName);

            try
            {
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                    _foldersCreatedCount++;
                    results.Add($"Created folder: {folderName}");
                }

                foreach (ImageFile photo in entry.Value)
                {
                    if (!File.Exists(photo.GetFilePath()))
                    {
                        continue;
                    }

                    string destinationPath = Path.Combine(targetDir, photo.GetFileName());

                    if (File.Exists(destinationPath))
                    {
                        results.Add($"Skipped \"{photo.GetFileName()}\" (a file with that name already exists in \"{folderName}\").");
                        continue;
                    }

                    photo.MoveTo(destinationPath);
                    _photosMovedCount++;
                    results.Add($"Moved \"{photo.GetFileName()}\" -> {folderName}\\");
                }
            }
            catch (Exception ex)
            {
                results.Add($"Error organizing photos for \"{folderName}\": {ex.Message}");
            }
        }

        return results;
    }
}