: RAINFALL ( mm -- in )  10 * 254 / ;
: SNOWFALL ( mm -- in )  RAINFALL 10 * ;
: LOGBOOK ( -- addr )  64 ALLOCATE THROW ;
