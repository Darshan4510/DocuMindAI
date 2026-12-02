
using System.IO.Compression;
using System.Text;
using DocuMindAI.Web.Models.Configuration;
using Microsoft.Extensions.Options;

namespace DocuMindAI.Web.Services;

public sealed class DocumentStorageService(
    IWebHostEnvironment environment,
    IOptions<RagOptions> options,
    ILogger<DocumentStorageService> logger)
{
    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".docx", ".txt" };

    private const long MaxExpandedDocxBytes = 100L * 1024 * 1024;
    private const long MaxSingleEntryBytes = 50L * 1024 * 1024;
    private const int MaxDocxEntries = 10_000;
    private const double MaxCompressionRatio = 200;

    private readonly string _documentsDirectory =
        Path.Combine(environment.ContentRootPath, "Storage", "Documents");

    public long UploadLimitBytes => options.Value.UploadLimitBytes;

    public async Task<StoredUpload> SaveAsync(
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        ValidateUpload(file);
        await ValidateFileContentAsync(file!, cancellationToken);

        Directory.CreateDirectory(_documentsDirectory);

        var extension = Path.GetExtension(file!.FileName).ToLowerInvariant();
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = GetPhysicalPath(storedFileName);

        try
        {
            await using var source = file.OpenReadStream();
            await using var destination = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                useAsync: true);

            await source.CopyToAsync(destination, cancellationToken);
        }
        catch
        {
            if (File.Exists(fullPath))
                File.Delete(fullPath);

            throw;
        }

        logger.LogInformation(
            "Stored upload {StoredFileName} ({Bytes} bytes).",
            storedFileName,
            file.Length);

        return new StoredUpload(
            Path.GetFileName(file.FileName),
            storedFileName,
            extension,
            file.ContentType ?? string.Empty,
            file.Length);
    }

    public string GetPhysicalPath(string storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName) ||
            !string.Equals(
                storedFileName,
                Path.GetFileName(storedFileName),
                StringComparison.Ordinal) ||
            Path.IsPathRooted(storedFileName))
        {
            throw new InvalidOperationException("Invalid stored file name.");
        }

        return Path.Combine(_documentsDirectory, storedFileName);
    }

    public Task DeleteAsync(string storedFileName)
    {
        var path = GetPhysicalPath(storedFileName);

        if (File.Exists(path))
            File.Delete(path);

        return Task.CompletedTask;
    }

    private void ValidateUpload(IFormFile? file)
    {
        if (file is null || file.Length <= 0)
            throw new FileValidationException(
                "Choose a non-empty PDF, DOCX, or TXT file.");

        if (options.Value.UploadLimitBytes <= 0)
            throw new InvalidOperationException(
                "The configured upload limit is invalid.");

        if (file.Length > options.Value.UploadLimitBytes)
            throw new FileValidationException(
                $"Files must be {options.Value.UploadLimitBytes / (1024 * 1024)} MB or smaller.");

        var extension = Path.GetExtension(file.FileName);

        if (string.IsNullOrWhiteSpace(extension) ||
            !AllowedExtensions.Contains(extension))
        {
            throw new FileValidationException(
                "Only PDF, DOCX, and TXT files are supported.");
        }
    }

    private static async Task ValidateFileContentAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        await using var stream = file.OpenReadStream();

        if (extension == ".pdf")
        {
            var signature = new byte[5];
            var read = await stream.ReadAsync(signature, cancellationToken);

            if (read != signature.Length ||
                Encoding.ASCII.GetString(signature) != "%PDF-")
            {
                throw new FileValidationException(
                    "The uploaded PDF does not have a valid PDF signature.");
            }

            return;
        }

        if (extension == ".docx")
        {
            ValidateDocxArchive(stream);
            return;
        }

        var buffer = new byte[Math.Min(4096, (int)file.Length)];
        var bytesRead = await stream.ReadAsync(buffer, cancellationToken);

        var isUtf16 = bytesRead >= 2 &&
            ((buffer[0] == 0xFF && buffer[1] == 0xFE) ||
             (buffer[0] == 0xFE && buffer[1] == 0xFF));

        if (!isUtf16 &&
            buffer.AsSpan(0, bytesRead).IndexOf((byte)0) >= 0)
        {
            throw new FileValidationException(
                "The uploaded TXT file appears to be binary data.");
        }
    }

    private static void ValidateDocxArchive(Stream stream)
    {
        try
        {
            using var archive = new ZipArchive(
                stream,
                ZipArchiveMode.Read,
                leaveOpen: true);

            if (archive.Entries.Count == 0 ||
                archive.Entries.Count > MaxDocxEntries)
            {
                throw new FileValidationException(
                    "The Word document contains an invalid number of archive entries.");
            }

            long totalExpandedBytes = 0;

            foreach (var entry in archive.Entries)
            {
                if (entry.Length < 0 ||
                    entry.Length > MaxSingleEntryBytes)
                {
                    throw new FileValidationException(
                        "The Word document contains an oversized archive entry.");
                }

                totalExpandedBytes = checked(
                    totalExpandedBytes + entry.Length);

                if (totalExpandedBytes > MaxExpandedDocxBytes)
                {
                    throw new FileValidationException(
                        "The expanded Word document exceeds the allowed size.");
                }

                if (entry.Length > 0 &&
                    (entry.CompressedLength <= 0 ||
                     entry.Length / (double)entry.CompressedLength >
                     MaxCompressionRatio))
                {
                    throw new FileValidationException(
                        "The Word document has a suspicious compression ratio.");
                }
            }

            if (archive.GetEntry("[Content_Types].xml") is null ||
                archive.GetEntry("word/document.xml") is null)
            {
                throw new FileValidationException(
                    "The uploaded DOCX file is not a valid Word document.");
            }
        }
        catch (InvalidDataException)
        {
            throw new FileValidationException(
                "The uploaded DOCX file is corrupted or invalid.");
        }
        catch (OverflowException)
        {
            throw new FileValidationException(
                "The expanded Word document exceeds the allowed size.");
        }
    }
}

public sealed record StoredUpload(
    string OriginalFileName,
    string StoredFileName,
    string FileExtension,
    string ContentType,
    long FileSize);

public sealed class FileValidationException(string message)
    : Exception(message);
