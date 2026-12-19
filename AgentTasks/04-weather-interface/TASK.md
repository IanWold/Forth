# A weather station for trying things out

This task is for Ian's Forth 0.11.0.

`weather.fth` prints a report from the weather station in a community garden, but its readings are written into the program.
We're about to add more stations, and we want to try the report out without any of them plugged in.

Put the station behind an interface called `STATION`, with two selectors:
- `TEMPERATURE ( station -- tenths )` leaves the temperature in tenths of a degree, so 215 is 21.5 degrees;
- `WIND-SPEED ( station -- kmh )` leaves the wind speed in kilometres an hour.

Change `REPORT` to `REPORT ( station -- )`, so it reports on any station, and keep what it prints the same.

Then add a simulated station, `SIMULATED-STATION ( seed -- station )`, whose readings come from a number it's given.
Its temperature is the seed times 7, modulo 400, minus 100, and its wind speed is the seed times 3, modulo 50.
The program's last line reports on a simulated station with the seed 42, and prints:

```
Temperature 19.4 C, wind 26 km/h
```
