using Forth.Embedding;

namespace Alerts;

public record Problem(string Station, ForthError Error);
