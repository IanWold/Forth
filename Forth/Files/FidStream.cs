namespace Forth;

public class FidStream(Fid file) : ReadOnlyStream(() => {
    if (file.CanClose) {
        file.Close();
    }
}) {
    public override int Read(Span<byte> output) =>
        file.ReadBytes(output);
}
