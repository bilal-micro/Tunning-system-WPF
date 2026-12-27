using System;
using System.Globalization;
using System.IO;

namespace Client.DTC.Services
{
    /// <summary>Crash-safe file output helpers: sibling temp file + atomic move/replace and non-clobbering backups.</summary>
    internal static class AtomicFileWriter
    {
        internal static string CreateBackup(string inputPath)
        {
            var candidate = inputPath + ".bak";
            if (File.Exists(candidate))
            {
                candidate = inputPath + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture) + ".bak";
            }

            File.Copy(inputPath, candidate, false);
            return candidate;
        }

        internal static void WriteAllBytes(string outputPath, byte[] bytes)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            var fullOutput = Path.GetFullPath(outputPath);
            var directory = Path.GetDirectoryName(fullOutput);
            if (string.IsNullOrEmpty(directory))
            {
                directory = ".";
            }

            if (!Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException("Output directory does not exist: " + directory);
            }

            var tempPath = Path.Combine(
                directory,
                "." + Path.GetFileName(fullOutput) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush();
                }

                var written = new FileInfo(tempPath).Length;
                if (written != bytes.Length)
                {
                    throw new IOException("Temporary output file length mismatch.");
                }

                if (File.Exists(fullOutput))
                {
                    File.Replace(tempPath, fullOutput, null);
                }
                else
                {
                    File.Move(tempPath, fullOutput);
                }
            }
            catch
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }

                throw;
            }
        }
    }
}
