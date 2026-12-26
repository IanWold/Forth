REQUIRE dashboard.fth
LOAD-TEMPLATES

S" The stations to read, separated by commas: a name for a simulated station, or name=port for one on a serial port" S" garden" S" -s --stations" TEXT-OPTION STATIONS
S" The serial ports' speed in baud" 9600 S" -b --baud" NUMBER-OPTION BAUD
S" How long to wait between readings" 60000 S" --every" DURATION-OPTION EVERY
S" How long a station has to answer before its reading is missed" 5000 S" --timeout" DURATION-OPTION WAITING
S" How many readings to take from each station, or 0 to keep going" 0 S" -n --count" NUMBER-OPTION TAKE
S" The folder to keep the readings in" S" readings" S" -d --data" TEXT-OPTION DATA
S" How often to save the readings in the folder" 300000 S" --save" DURATION-OPTION SAVING
S" The port to serve the dashboard on, or 0 for any port that's free" 8080 S" -p --port" NUMBER-OPTION PORT
CONFIG-DIR S" weather/settings.json" PATH-JOIN  S" WEATHER" PARSE-SETTINGS

NEXT-ARG DUP [IF] S" Unexpected argument %s." FORMAT USAGE-ERROR [ELSE] 2DROP [THEN]
TAKE 0< [IF] TAKE S" --count needs a number of 0 or more, not %d." FORMAT USAGE-ERROR [THEN]
EVERY 1 < [IF] EVERY DURATION>S S" --every needs a time above 0s, not %s." FORMAT USAGE-ERROR [THEN]
WAITING 1 < [IF] WAITING DURATION>S S" --timeout needs a time above 0s, not %s." FORMAT USAGE-ERROR [THEN]
SAVING 1 < [IF] SAVING DURATION>S S" --save needs a time above 0s, not %s." FORMAT USAGE-ERROR [THEN]
PORT 0 65536 WITHIN 0= [IF] PORT S" --port needs a number from 0 to 65535, not %d." FORMAT USAGE-ERROR [THEN]
STATIONS ' CHECK-STATIONS CATCH ?DUP [IF] NIP NIP ERROR$ S" --stations: %s" FORMAT USAGE-ERROR [THEN]

EVERY TO INTERVAL  WAITING TO PATIENCE  TAKE TO QUOTA  DATA TO FOLDER  SAVING TO SAVE-EVERY
STATIONS BAUD PORT ' SERVE-STATIONS SIGNALS-EXECUTE
