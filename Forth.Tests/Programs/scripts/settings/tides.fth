S" The tide station's id, such as 9414290" S" " S" -s --station" TEXT-OPTION STATION  MANDATORY
S" How many days to show, from 1 to 14" 3 S" -d --days" NUMBER-OPTION DAYS
S" How far apart the rows are" 3600000 S" --every" DURATION-OPTION EVERY
S" Show heights in feet" S" --feet" SWITCH FEET?
S" tides.json" S" TIDES" PARSE-SETTINGS

DAYS 1 15 WITHIN 0= [IF] DAYS S" --days needs a number from 1 to 14, not %d." FORMAT USAGE-ERROR [THEN]

STATION DAYS EVERY DURATION>S FEET? ARGC @ 1- S" station=%s days=%d every=%s feet=%d left=%d" FORMAT TYPE CR
