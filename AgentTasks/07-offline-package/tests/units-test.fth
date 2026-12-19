REQUIRE ../station/packages/units/units.fth

ALSO UNITS

TESTING the package's words
T{ 215 C>F -> 707 }T
T{ 0 C>F -> 320 }T
T{ 100 KMH>MPH -> 62 }T
T{ 12 KMH>MPH -> 7 }T

PREVIOUS
