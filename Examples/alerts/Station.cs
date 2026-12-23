namespace Alerts;

public class Station(string name) {
    public string Name { get; } = name;
    public Reading Latest { get; set; } = new(15, 50, 10);
    public bool Offline { get; set; }
    public Func<CancellationToken, Task<int>> Forecast { get; set; } = _ => Task.FromResult(10);
}
