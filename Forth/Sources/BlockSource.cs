namespace Forth;

internal class BlockSource : Source {
    private readonly Func<long, string?> read;

    public BlockSource(long block, string text, Func<long, string?> read) {
        this.read = read;
        Block = block;
        Load(text);
    }

    public override long Id => 0;
    public override int Line => (int)Block;

    public override bool Refill() =>
        TrySeek(Block + 1);

    public override bool TrySeek(long target) {
        if (target == Block) {
            return true;
        }

        if (read(target) is not string text) {
            return false;
        }

        Block = target;
        Load(text);
        
        return true;
    }
}
