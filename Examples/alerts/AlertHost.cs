using Forth.Embedding;

namespace Alerts;

public class AlertHost : IDisposable {
    private readonly Interpreter forth;
    private readonly List<Station> stations = [];
    private readonly List<(string Name, long Value)> checks = [];
    private readonly List<Xt> rules = [];
    private readonly List<Alert> raised = [];
    private readonly long offline;
    private readonly Xt sensor;
    private string? checking;

    public AlertHost(InterpreterOptions? options = null) {
        forth = new Interpreter(options);
        offline = forth.Exception("The station isn't answering.");

        forth.Define("SENSOR-NAME", """
            ( sensor -- addr u )

            Leaves the name of the station that the sensor reads.
            """,
            stacks => stacks.Push(Sensor(stacks).Name)
        );

        forth.Define("SENSOR-TEMPERATURE", """
            ( sensor -- celsius )

            Leaves the temperature that the station read last, in whole degrees Celsius.
            It throws OFFLINE if the station isn't answering.
            """,
            stacks => stacks.Push(Answering(stacks).Latest.Celsius)
        );

        forth.Define("SENSOR-HUMIDITY", """
            ( sensor -- percent )

            Leaves the relative humidity that the station read last, in percent.
            It throws OFFLINE if the station isn't answering.
            """,
            stacks => stacks.Push(Answering(stacks).Latest.Humidity)
        );

        forth.Define("SENSOR-WIND", """
            ( sensor -- kph )

            Leaves the wind speed that the station read last, in kilometres an hour.
            It throws OFFLINE if the station isn't answering.
            """,
            stacks => stacks.Push(Answering(stacks).Latest.Wind)
        );

        forth.Define("SENSOR-FORECAST", """
            ( sensor -- celsius )

            Asks the forecast service for tomorrow's lowest temperature where the station is, in whole degrees Celsius, and waits for the answer.
            """,
            stacks => stacks.Push(stacks.Wait(Sensor(stacks).Forecast)),
            waits: true
        );

        forth.Define("ALERT", """
            ( addr u level -- )

            Raises an alert about the station that the rules are checking, with the text and a level, which is NOTICE, WARNING or DANGER.
            """,
            stacks => {
                var level = stacks.Pop();
                var text = stacks.PopString();

                if (level is < (long)AlertLevel.Notice or > (long)AlertLevel.Danger) {
                    throw new ForthException(ErrorCodes.InvalidArgument, "Requires NOTICE, WARNING or DANGER.");
                }

                if (checking is null) {
                    throw new ForthException(ErrorCodes.InvalidArgument, "ALERT works only in a rule, while the host checks a station.");
                }

                raised.Add(new Alert(checking, text, (AlertLevel)level));
            });

        forth.Define("RULE", """
            ( xt -- )

            Adds a rule, a word that takes a station and raises alerts when its readings call for them.
            The host runs every rule for each station after each reading, in the order they were added.
            """,
            stacks => rules.Add(stacks.PopXt())
        );

        Require(forth.Evaluate($"{offline} CONSTANT OFFLINE"));
        Require(forth.Include(Path.Combine(AppContext.BaseDirectory, "prelude.fth")));

        sensor = forth.Find("SENSOR") ?? throw new InvalidOperationException("prelude.fth has no SENSOR.");
    }

    public Interpreter Interpreter => forth;

    public long Offline => offline;

    public List<Problem> Problems { get; } = [];

    public ForthError? Load(string path) =>
        forth.Include(path);

    public void Add(Station station) {
        stations.Add(station);
        forth.Stacks.Push(stations.Count);
        Require(Add(station.Name, sensor));
    }

    public ForthError? Add(string name, Xt maker) {
        if (forth.Execute(maker) is { } error) {
            return error;
        }

        checks.Add((name, forth.Stacks.Pop()));

        return null;
    }

    public List<Alert> Check(CancellationToken cancellation = default) {
        raised.Clear();
        Problems.Clear();

        foreach (var (name, station) in checks) {
            checking = name;

            foreach (var rule in rules) {
                forth.Stacks.Push(station);

                if (forth.Execute(rule, cancellation) is { } error) {
                    Problems.Add(new Problem(name, error));
                }
            }
        }

        checking = null;

        return [.. raised];
    }

    public void Dispose() {
        GC.SuppressFinalize(this);
        forth.Dispose();
    }

    private Station Sensor(Stacks stacks) {
        var number = stacks.Pop();

        if (number < 1 || number > stations.Count) {
            throw new ForthException(ErrorCodes.InvalidArgument, "Requires a sensor that the host made.");
        }

        return stations[(int)number - 1];
    }

    private Station Answering(Stacks stacks) {
        var station = Sensor(stacks);

        return station.Offline ? throw new ForthException(offline, $"The {station.Name} station isn't answering.") : station;
    }

    private static void Require(ForthError? error) {
        if (error is not null) {
            throw new InvalidOperationException(error.ToString());
        }
    }
}
