namespace Forth;

public class ChannelStream(Channel channel) : ReadOnlyStream(channel.Close) {
    public override int Read(Span<byte> output) =>
        channel.ReadBytes(output);
}
