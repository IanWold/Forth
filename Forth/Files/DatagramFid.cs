namespace Forth;

internal class DatagramFid(DatagramStream datagrams) : StreamFid(datagrams) {
    public DatagramStream Datagrams => datagrams;

    public override bool CanWait => true;

    public override int Read(Span<long> output) =>
        Held.IsEmpty && !Returned && !datagrams.Holding
        ? datagrams.Receive(output)
        : base.Read(output);
}
