namespace Forth;

internal class TarEntryStream(TarReader reader) : ReadOnlyStream(() => { }) {
    public override int Read(Span<byte> output) {
        try {
            return reader.Read(output);
        }
        catch (Corrupt corrupt) {
            throw new Refusal(new Error(Errors.InvalidArchive, corrupt.Message));
        }
    }
}
