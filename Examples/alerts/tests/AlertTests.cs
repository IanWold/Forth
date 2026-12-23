using Forth.Embedding;

namespace Alerts.Tests;

public class AlertTests {
    private readonly StringWriter output = new();
    private readonly StringWriter errors = new();

    [Fact]
    public void RulesRaiseAlerts() {
        using var host = Host();

        host.Add(new Station("roof") { Latest = new(-3, 50, 70) });
        host.Add(new Station("garden") { Latest = new(28, 90, 5), Forecast = _ => Task.FromResult(-1) });

        Assert.Equal([
            new Alert("roof", "Frost is likely.", AlertLevel.Warning),
            new Alert("roof", "Gale-force wind.", AlertLevel.Danger),
            new Alert("garden", "Hot and humid.", AlertLevel.Notice),
            new Alert("garden", "Frost is forecast for tomorrow.", AlertLevel.Notice),
        ], host.Check(Stop));
        Assert.Empty(host.Problems);
    }

    [Fact]
    public void OfflineStationReachesTheHost() {
        using var host = Host();

        host.Add(new Station("garden") { Offline = true });

        Assert.Empty(host.Check(Stop));
        Assert.Equal(3, host.Problems.Count);

        var problem = host.Problems[0];

        Assert.Equal("garden", problem.Station);
        Assert.Equal(host.Offline, problem.Error.Code);
        Assert.Equal("FROST: TEMPERATURE: SENSOR-TEMPERATURE: The garden station isn't answering.", problem.Error.Message);
        Assert.Null(problem.Error.Exception);
    }

    [Fact]
    public void RuleCatchesOffline() {
        using var host = Host(rules: false);

        Assert.Null(host.Interpreter.Evaluate("""
            \ A frost rule that says so when the station is offline.

            : CAREFUL-FROST ( station -- )
                ['] TEMPERATURE CATCH  DUP OFFLINE = IF
                    2DROP  S" The station is offline." NOTICE ALERT  EXIT
                THEN
                THROW  1 < IF  S" Frost is likely." WARNING ALERT  THEN ;

            ' CAREFUL-FROST RULE
            """, Stop));

        host.Add(new Station("garden") { Offline = true });
        host.Add(new Station("roof") { Latest = new(-2, 50, 10) });

        Assert.Equal([
            new Alert("garden", "The station is offline.", AlertLevel.Notice),
            new Alert("roof", "Frost is likely.", AlertLevel.Warning),
        ], host.Check(Stop));
        Assert.Empty(host.Problems);
    }

    [Fact]
    public void ExceptionFromTheHostKeepsItsCause() {
        using var host = Host();

        host.Add(new Station("roof") { Forecast = _ => throw new HttpRequestException("The forecast service is down.") });
        host.Add(new Station("garden") { Forecast = Unreachable });

        Assert.Empty(host.Check(Stop));
        Assert.Equal(2, host.Problems.Count);

        foreach (var problem in host.Problems) {
            Assert.Equal(ErrorCodes.Unsupported, problem.Error.Code);
            Assert.Equal("FROST-TOMORROW: FORECAST: SENSOR-FORECAST: The forecast service is down.", problem.Error.Message);
            Assert.IsType<HttpRequestException>(problem.Error.Exception);
        }

        static async Task<int> Unreachable(CancellationToken cancellation) {
            await Task.Yield();
            throw new HttpRequestException("The forecast service is down.");
        }
    }

    [Fact]
    public void RuleCatchesAnExceptionFromTheHost() {
        using var host = Host(rules: false);

        Assert.Null(host.Interpreter.Evaluate("""
            \ A rule that carries on when the forecast service fails.

            : GUARDED-FORECAST ( station -- )
                ['] FORECAST CATCH  -21 = IF  DROP  S" No forecast." NOTICE ALERT  ELSE  DROP  THEN ;

            ' GUARDED-FORECAST RULE
            """, Stop));

        host.Add(new Station("roof") { Forecast = _ => throw new HttpRequestException("The forecast service is down.") });

        Assert.Equal([new Alert("roof", "No forecast.", AlertLevel.Notice)], host.Check(Stop));
        Assert.Empty(host.Problems);
    }

    [Fact]
    public void HelpShowsTheHostsWords() {
        using var host = Host();

        Assert.Null(host.Interpreter.Evaluate("HELP SENSOR-NAME  HELP SENSOR-FORECAST", Stop));
        Assert.Contains("SENSOR-NAME ( sensor -- addr u )\n\nLeaves the name of the station that the sensor reads.\nThe string is short-lived", output.ToString());
        Assert.Contains("SENSOR-FORECAST ( sensor -- celsius )\n\nAsks the forecast service", output.ToString());
        Assert.Contains("Other tasks take turns while it waits", output.ToString());
    }

    [Fact]
    public void CheckerKnowsTheHostsWords() {
        using var host = Host();

        Assert.Null(host.Interpreter.Evaluate(": LABEL ( station -- )  SENSOR-NAME ;", Stop));
        Assert.Contains("LABEL says ( station -- ) but leaves 2 items.", errors.ToString());
    }

    [Fact]
    public void StationWrittenInForthMeetsTheSameRules() {
        using var host = Host();

        Assert.Null(host.Interpreter.Evaluate("""
            \ A station written in Forth, which always reads the same.

            BEGIN-STRUCTURE FIXED
                FIELD: FIXED.CELSIUS
                FIELD: FIXED.HUMIDITY
                FIELD: FIXED.WIND
                FIELD: FIXED.LOW
            END-STRUCTURE

            BEGIN-IMPLEMENTATION FIXED-STATION
                STATION IMPLEMENTATION
                : NAME ( fixed -- addr u )  DROP S" fixed" ;
                : TEMPERATURE ( fixed -- celsius )  FIXED.CELSIUS @ ;
                : HUMIDITY ( fixed -- percent )  FIXED.HUMIDITY @ ;
                : WIND ( fixed -- kph )  FIXED.WIND @ ;
                : FORECAST ( fixed -- celsius )  FIXED.LOW @ ;
            END-IMPLEMENTATION

            : STORMY ( -- station )
                FIXED ALLOCATE THROW
                -3 OVER FIXED.CELSIUS !  50 OVER FIXED.HUMIDITY !  70 OVER FIXED.WIND !  -1 OVER FIXED.LOW !
                FIXED-STATION ;
            """, Stop));

        Assert.Null(host.Add("forth", host.Interpreter.Find("STORMY")!.Value));
        host.Add(new Station("csharp") { Latest = new(-3, 50, 70), Forecast = _ => Task.FromResult(-1) });

        var alerts = host.Check(Stop);
        var forth = alerts.Where(alert => alert.Station == "forth").Select(alert => alert.Text);
        var csharp = alerts.Where(alert => alert.Station == "csharp").Select(alert => alert.Text);

        Assert.Equal(["Frost is likely.", "Gale-force wind.", "Frost is forecast for tomorrow."], forth);
        Assert.Equal(forth, csharp);
    }

    [Fact]
    public void RulesFileWithAnErrorSaysWhere() {
        var rules = Path.Combine(Path.GetTempPath(), $"alerts-{Guid.NewGuid():N}.fth");

        File.WriteAllText(rules, "\\ Rules with a mistake.\n\n: WINDY ( station -- )\n    WIND 40 > IF  S\" Windy.\" NOTICE ALRET  THEN ;\n");

        try {
            using var host = Host(rules: false);
            var error = host.Load(rules);

            Assert.Equal(ErrorCodes.Undefined, error?.Code);
            Assert.Equal($"{rules}:4:37", error?.Place);
        }
        finally {
            File.Delete(rules);
        }
    }

    private static CancellationToken Stop =>
        TestContext.Current.CancellationToken;

    private AlertHost Host(bool rules = true) {
        var host = new AlertHost(new InterpreterOptions { Output = output, Errors = errors });

        if (rules) {
            Assert.Null(host.Load(Path.Combine(AppContext.BaseDirectory, "rules.fth")));
        }

        return host;
    }
}
