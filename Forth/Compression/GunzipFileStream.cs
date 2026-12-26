namespace Forth;

internal class GunzipFileStream(GunzipStream gunzip) : ReadOnlyStream(gunzip.Dispose) {
    public override int Read(Span<byte> output) {
        try {
            return gunzip.Read(output);
        }
        catch (CutOff cut) {
            throw new Refusal(new Error(Errors.EndOfFile, cut.Message));
        }
    }
}
