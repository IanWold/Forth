namespace Forth;

public record Body(Word[] Code, int[] Positions, int End, Word Owner) {
    public Result Run(State state) =>
        Words.Run(Code, 0, state);
}
