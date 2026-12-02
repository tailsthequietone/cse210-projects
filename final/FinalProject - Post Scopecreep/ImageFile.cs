using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;

public class ImageFile : FileItem
{
    private int _width;
    private int _height;
    private DateTime _dateTaken;
    private bool _hasExifDate;

    public ImageFile(string filePath) : base(filePath)
    {
        _width = 0;
        _height = 0;
        _dateTaken = DateTime.MinValue;
        _hasExifDate = false;

        LoadImageMetadata(filePath);
    }

    private void LoadImageMetadata(string filePath)
    {
        try
        {
            IEnumerable<MetadataExtractor.Directory> directories =
                MetadataExtractor.ImageMetadataReader.ReadMetadata(filePath);

            // 1. Check Exif SubIFD for original capture date (preferred over edited file date)
            ExifSubIfdDirectory subIfd = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
            if (subIfd != null)
            {
                if (subIfd.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out DateTime originalDate) && originalDate.Year > 1900)
                {
                    _dateTaken = originalDate;
                    _hasExifDate = true;
                }
                else if (subIfd.TryGetDateTime(ExifDirectoryBase.TagDateTimeDigitized, out DateTime digitizedDate) && digitizedDate.Year > 1900)
                {
                    _dateTaken = digitizedDate;
                    _hasExifDate = true;
                }
            }

            // 2. Fallback to main IFD0 DateTime tag if SubIFD date wasn't present
            if (!_hasExifDate)
            {
                ExifIfd0Directory ifd0 = directories.OfType<ExifIfd0Directory>().FirstOrDefault();
                if (ifd0 != null && ifd0.TryGetDateTime(ExifDirectoryBase.TagDateTime, out DateTime ifdDate) && ifdDate.Year > 1900)
                {
                    _dateTaken = ifdDate;
                    _hasExifDate = true;
                }
            }

            // 3. Extract width and height across JPEG, PNG, WebP, HEIC, etc.
            foreach (MetadataExtractor.Directory dir in directories)
            {
                foreach (MetadataExtractor.Tag tag in dir.Tags)
                {
                    if (_width == 0 && (tag.Name == "Image Width" || tag.Name == "Exif Image Width"))
                    {
                        _width = ParseLeadingInt(tag.Description);
                    }
                    else if (_height == 0 && (tag.Name == "Image Height" || tag.Name == "Exif Image Height"))
                    {
                        _height = ParseLeadingInt(tag.Description);
                    }
                }

                if (_width > 0 && _height > 0)
                {
                    break;
                }
            }
        }
        catch (Exception)
        {
            // Leave metadata empty if the image is corrupt or unsupported
        }
    }

    private int ParseLeadingInt(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        string firstToken = text.Split(' ')[0];
        return int.TryParse(firstToken, out int value) ? value : 0;
    }

    public int GetWidth() => _width;

    public int GetHeight() => _height;

    public bool HasResolution() => _width > 0 && _height > 0;

    public bool HasExifDate() => _hasExifDate;

    public DateTime GetDateTaken() => _dateTaken;

    public bool TryGetEffectiveDate(bool useFileDateFallback, out DateTime photoDate, out bool fromExif)
    {
        if (_hasExifDate)
        {
            photoDate = _dateTaken;
            fromExif = true;
            return true;
        }

        fromExif = false;

        if (useFileDateFallback && File.Exists(GetFilePath()))
        {
            photoDate = File.GetLastWriteTime(GetFilePath());
            return true;
        }

        photoDate = DateTime.MinValue;
        return false;
    }

    public override string GetDisplayDetails()
    {
        List<string> tags = new List<string> { "Image" };

        if (HasResolution())
        {
            tags.Add($"{_width}x{_height}");
        }

        if (_hasExifDate)
        {
            tags.Add($"Taken: {_dateTaken:yyyy-MM-dd HH:mm}");
        }

        string badge = $"[{string.Join(" | ", tags)}]";
        return $"{badge} {base.GetDisplayDetails()}";
    }
}