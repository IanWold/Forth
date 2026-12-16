namespace Forth;

public abstract record Control(string Opener);

public record Orig(string Opener, Branch Branch) : Control(Opener);

public record Dest(string Opener, int Target) : Control(Opener);

public record DoSys(int Body, List<Branch> Exits) : Control("DO");

public record CaseSys(List<Branch> Exits) : Control("CASE");

public record OfSys(Branch Branch) : Control("OF");

public record ColonSys(Definition Definition) : Control(":");

public record QuotationSys(Definition Definition, int Position) : Control("[:");

public record AssertSys(string Opener, string Message) : Control(Opener);
