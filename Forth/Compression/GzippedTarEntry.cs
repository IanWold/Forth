namespace Forth;

internal class GzippedTarEntry(Stream archive, long start, long size, Action check, string cut) : EntryStream(size, check) {
    private readonly long whole = archive.Length;
    private GunzipStream? gunzip;

    protected override int Next(Span<byte> output) {
        if (gunzip is null) {
            gunzip = new GunzipStream(new Window(archive, 0, whole, cut), Check);

            var scratch = new byte[1 << 16];

            for (var skipped = 0L; skipped < start;) {
                Check();

                var read = gunzip.Read(scratch.AsSpan(0, (int)Math.Min(start - skipped, scratch.Length)));

                if (read == 0) {
                    throw new CutOff(cut);
                }

                skipped += read;
            }
        }

        return gunzip.Read(output) is > 0 and var got ? got : throw new CutOff(cut);
    }

    protected override void Restart() {
        gunzip?.Dispose();
        gunzip = null;
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            gunzip?.Dispose();
        }

        base.Dispose(disposing);
    }
}
