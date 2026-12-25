namespace Forth;

internal record FirstPartyWord(string Package, string Name, string Contract, string Help, int File, int Line) {
    public string Description => $"{Contract}\n\n{Help}";
}
