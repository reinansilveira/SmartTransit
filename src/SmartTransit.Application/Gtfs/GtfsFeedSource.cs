using System.IO.Compression;

namespace SmartTransit.Application.Gtfs;

/// <summary>Origem dos arquivos de um feed GTFS: um .zip (como as agências publicam) ou uma pasta.</summary>
public abstract class GtfsFeedSource : IDisposable
{
    public abstract TextReader? Open(string fileName);

    public static GtfsFeedSource FromZip(Stream zip) => new ZipSource(new ZipArchive(zip, ZipArchiveMode.Read));

    public static GtfsFeedSource FromDirectory(string path) => new DirectorySource(path);

    public virtual void Dispose() => GC.SuppressFinalize(this);

    private sealed class ZipSource(ZipArchive archive) : GtfsFeedSource
    {
        public override TextReader? Open(string fileName)
        {
            // Alguns feeds vêm com os arquivos dentro de uma subpasta.
            var entry = archive.Entries.FirstOrDefault(e =>
                string.Equals(Path.GetFileName(e.FullName), fileName, StringComparison.OrdinalIgnoreCase));
            return entry is null ? null : new StreamReader(entry.Open());
        }

        public override void Dispose()
        {
            archive.Dispose();
            base.Dispose();
        }
    }

    private sealed class DirectorySource(string path) : GtfsFeedSource
    {
        public override TextReader? Open(string fileName)
        {
            var file = Path.Combine(path, fileName);
            return File.Exists(file) ? new StreamReader(file) : null;
        }
    }
}
