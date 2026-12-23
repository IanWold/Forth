namespace Forth;

internal abstract record Control(string Opener);

internal record Orig(string Opener, Branch Branch) : Control(Opener);

internal record Dest(string Opener, int Target) : Control(Opener);

internal record DoSys(int Body, List<Branch> Exits) : Control("DO");

internal record CaseSys(List<Branch> Exits) : Control("CASE");

internal record OfSys(Branch Branch) : Control("OF");

internal record ColonSys(Definition Definition) : Control(":");

internal record QuotationSys(Definition Definition, int Position) : Control("[:");

internal record AssertSys(string Opener, string Message) : Control(Opener);
