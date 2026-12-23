namespace Forth;

internal record Completion(int Start, IReadOnlyList<Candidate> Candidates);
