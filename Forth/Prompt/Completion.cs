namespace Forth;

public record Completion(int Start, IReadOnlyList<Candidate> Candidates);
