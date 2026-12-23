REQUIRE station.fth
REQUIRE sampler.fth

S" The station's serial port, such as /dev/ttyACM0, or none for a simulated station" S" " S" -p --port" TEXT-OPTION PORT
S" The serial port's speed in baud" 9600 S" -b --baud" NUMBER-OPTION BAUD
S" How long to wait between readings" 1000 S" --every" DURATION-OPTION EVERY
S" How many readings to take, or 0 to keep going" 0 S" -n --count" NUMBER-OPTION TAKE
PARSE-OPTIONS

: USAGE-ERROR ( addr u -- )
  STDERR WRITE-LINE THROW  [: CR .USAGE ;] STDERR OUTFILE-EXECUTE  2 (BYE) ;
NEXT-ARG DUP [IF] S" Unexpected argument %s." FORMAT USAGE-ERROR [ELSE] 2DROP [THEN]
TAKE 0< [IF] TAKE S" --count needs a number of 0 or more, not %d." FORMAT USAGE-ERROR [THEN]
EVERY 1 < [IF] EVERY DURATION>S S" --every needs a time above 0s, not %s." FORMAT USAGE-ERROR [THEN]

PORT BAUD CONNECT  DUP EVERY TAKE WATCH  DISCONNECT
