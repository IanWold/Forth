namespace Forth;

public class Interruption(Error error) : IOException(error.Message) {
    public Error Error => error;
}
