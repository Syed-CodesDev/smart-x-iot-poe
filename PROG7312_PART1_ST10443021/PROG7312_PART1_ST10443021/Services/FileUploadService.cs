using PROG7312_PART1_ST10443021.Models;
using System.Security.Cryptography;

namespace PROG7312_PART1_ST10443021.Services
{
    /// <summary>
    /// Handles multipart file uploads for sensor deployment photos and device
    /// configuration/log files, using the IFormFile buffered-upload model
    /// (Microsoft, 2026d). Files are AES-encrypted at rest under a per-file
    /// random key/IV pair using the .NET Aes class (Microsoft, 2026e), persisted
    /// outside the static web root alongside the ciphertext for this demo/PoE scope only - a production
    /// deployment would keep keys in a vault, not on disk.
    /// </summary>
    public sealed class FileUploadService
    {
        private readonly string _uploadsRoot;
        private static readonly string[] AllowedExtensions = { ".json", ".log", ".txt", ".jpg", ".jpeg", ".png" };
        private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10MB

        public FileUploadService(IWebHostEnvironment env)
        {
            _uploadsRoot = Path.Combine(env.ContentRootPath, "Data", "uploads");
            Directory.CreateDirectory(_uploadsRoot);
        }

        public async Task<AttachedFile> SaveEncryptedAsync(IFormFile file, CancellationToken ct = default)
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension))
                throw new InvalidOperationException($"File type '{extension}' is not permitted for sensor attachments.");

            if (file.Length is <= 0 or > MaxFileSizeBytes)
                throw new InvalidOperationException("File is empty or exceeds the 10MB attachment limit.");

            using var aes = Aes.Create();
            aes.GenerateKey();
            aes.GenerateIV();

            var storedFileName = $"{Guid.NewGuid():N}{extension}.enc";
            var storedPath = Path.Combine(_uploadsRoot, storedFileName);
            var keyPath = Path.Combine(_uploadsRoot, $"{storedFileName}.key");

            await using (var input = file.OpenReadStream())
            await using (var output = File.Create(storedPath))
            await using (var cryptoStream = new CryptoStream(output, aes.CreateEncryptor(), CryptoStreamMode.Write))
            {
                await input.CopyToAsync(cryptoStream, ct);
            }

            // Demo-scope key storage; production should use a KMS / secrets manager.
            await File.WriteAllBytesAsync(keyPath, [.. aes.Key, .. aes.IV], ct);

            return new AttachedFile
            {
                OriginalFileName = file.FileName,
                StoredFileName = storedFileName,
                ContentType = file.ContentType,
                SizeBytes = file.Length
            };
        }
    }
}