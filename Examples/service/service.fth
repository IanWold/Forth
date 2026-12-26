REQUIRE server.fth
LOAD-TEMPLATES

S" The port to listen on" 7070 S" -p --port" NUMBER-OPTION PORT
S" The folder of readings that the weather station keeps" S" readings" S" -d --data" TEXT-OPTION DATA
S" How many connections to answer at once" 16 S" -c --connections" NUMBER-OPTION MOST
S" How long a connection can wait between requests" 30000 S" --idle" DURATION-OPTION WAITING
CONFIG-DIR S" weather-service/settings.json" PATH-JOIN  S" WEATHER_SERVICE" PARSE-SETTINGS

NEXT-ARG DUP [IF] S" Unexpected argument %s." FORMAT USAGE-ERROR [ELSE] 2DROP [THEN]
PORT 1 65536 WITHIN 0= [IF] PORT S" --port needs a number from 1 to 65535, not %d." FORMAT USAGE-ERROR [THEN]
MOST 1 < [IF] MOST S" --connections needs a number above 0, not %d." FORMAT USAGE-ERROR [THEN]
WAITING 1 < [IF] WAITING DURATION>S S" --idle needs a time above 0s, not %s." FORMAT USAGE-ERROR [THEN]

DATA TO FOLDER  WAITING TO IDLE
PORT MOST ' SERVE-READINGS SIGNALS-EXECUTE
