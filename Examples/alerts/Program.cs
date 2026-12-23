using Alerts;

var rules = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "rules.fth");

using var host = new AlertHost();

if (host.Load(rules) is { } error) {
    Console.Error.WriteLine(error);
    return 1;
}

var roof = new Station("roof");
var garden = new Station("garden");
var low = 4;

foreach (var station in (Station[])[roof, garden]) {
    station.Forecast = async cancellation => {
        await Task.Delay(20, cancellation);
        return low;
    };
    host.Add(station);
}

(int Hour, Reading Roof, Reading? Garden)[] day = [
    (0, new(3, 70, 15), new(2, 80, 5)),
    (3, new(1, 75, 20), new(-1, 85, 5)),
    (6, new(2, 72, 25), new(0, 88, 5)),
    (9, new(9, 60, 30), null),
    (12, new(18, 55, 45), new(21, 70, 10)),
    (15, new(24, 60, 68), new(27, 90, 12)),
    (18, new(15, 62, 40), new(14, 80, 8)),
    (21, new(7, 68, 20), new(5, 82, 5)),
];

foreach (var (hour, onRoof, inGarden) in day) {
    roof.Latest = onRoof;
    garden.Offline = inGarden is null;
    garden.Latest = inGarden ?? garden.Latest;
    low = hour >= 18 ? -2 : 4;

    foreach (var alert in host.Check()) {
        Console.WriteLine($"{hour:00}:00  {alert.Level,-7}  {alert.Station}: {alert.Text}");
    }

    foreach (var problem in host.Problems) {
        Console.WriteLine($"{hour:00}:00  Problem  {problem.Station}: {problem.Error.Message}");
    }
}

return 0;
